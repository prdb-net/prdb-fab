using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.Sync;

namespace Prdb.Fab.Infrastructure.ReleaseDiscovery;

/// <summary>Screening in the backwards direction, when the Catalogue learns a new needle.</summary>
public sealed class BackwardsScreeningRoutine(
    FabDbContext context,
    CataloguePins pins,
    TimeProvider time,
    ILogger<BackwardsScreeningRoutine> logger) : IRoutine
{
    private static readonly IdentificationState[] Reconsidered =
        [IdentificationState.Unremarkable, IdentificationState.SiteOnly, IdentificationState.Unknown];

    /// <summary>How many arrived Videos one pass takes. The rest come next.</summary>
    public const int VideosPerPass = 1000;

    /// <summary>
    /// How much later than the Video an answer may be and still be asked for
    /// again. The Video's stamp is prdb's clock and the answer's is this
    /// machine's, and one question too many is the cheap way to be wrong.
    /// </summary>
    private static readonly TimeSpan BetweenClocks = TimeSpan.FromHours(1);

    /// <summary>
    /// How long before a Video's release date a Release of it may be posted:
    /// a day either way for the time zone, and a day for a group that is early.
    /// </summary>
    private const int EarlyDays = 2;

    public string Name => DiscoveryRoutineNames.BackwardsSearch;
    public Lane Lane => Lane.Bulk;
    public TimeSpan Cadence => TimeSpan.FromSeconds(30);

    public async Task<RunResult> RunAsync(string? target, CancellationToken cancellationToken)
    {
        var (arrived, more) = await ReconsiderSitesAsync(cancellationToken);
        var next = more ? TimeSpan.Zero : Cadence;

        var pinnedIds = await pins.Pinned(context.CatalogueVideos)
            .Select(video => video.Id)
            .ToListAsync(cancellationToken);

        var titles = await context.CatalogueVideos
            .AsTracking()
            .Where(video => pinnedIds.Contains(video.Id) && !video.TitleSearchedBackwards)
            .ToListAsync(cancellationToken);
        var preNames = await context.CatalogueVideoPreNames
            .AsTracking()
            .Where(preName => pinnedIds.Contains(preName.VideoId) && !preName.SearchedBackwards)
            .ToListAsync(cancellationToken);

        if (titles.Count == 0 && preNames.Count == 0)
        {
            return arrived == 0 ? RunResult.NothingToDo : RunResult.Handled(arrived, next);
        }

        var needles = titles
            .Select(video => video.NormalisedTitle)
            .Concat(preNames.Select(preName => preName.NormalisedPreName))
            .Where(needle => needle.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        // One indexless pass over the bounded cache for the whole accumulated
        // needle batch. Never one LIKE query per needle, and no FTS table.
        var releases = await context.Releases
            .AsTracking()
            .Where(release => Reconsidered.Contains(release.IdentificationState))
            .ToListAsync(cancellationToken);
        var hits = 0;

        foreach (var release in releases)
        {
            if (!Screening.Hits(release.NormalisedTitle, needles))
            {
                continue;
            }

            Reconsider(release);
            hits++;
        }

        foreach (var title in titles)
        {
            title.TitleSearchedBackwards = true;
        }

        foreach (var preName in preNames)
        {
            preName.SearchedBackwards = true;
        }

        // The needle flags and every hit commit together. A crash before this
        // commit repeats the idempotent pass; it cannot strand a new needle.
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "Backwards Screening searched {Needles} Catalogue needle(s) and reconsidered {Hits} Release(s).",
            titles.Count + preNames.Count,
            hits);

        return RunResult.Handled(arrived + titles.Count + preNames.Count, next);
    }

    /// <summary>
    /// Asks again about the Releases prdb could only place at a Site, once a
    /// Video has arrived there that prdb did not have when it answered
    /// (ADR 0074).
    /// </summary>
    /// <remarks>
    /// Any Video, pinned or not: the Site is already prdb's answer, so this
    /// compares no names and needs no needle. What bounds it is that an answer
    /// younger than the Video already took the Video into account, which makes
    /// filling a Catalogue free, and that a Release is not older than what it
    /// is a Release of.
    /// </remarks>
    private async Task<(int Videos, bool More)> ReconsiderSitesAsync(CancellationToken cancellationToken)
    {
        var videos = await context.CatalogueVideos
            .AsTracking()
            .Where(video => video.SiteReleasesDueSince != null)
            .OrderBy(video => video.SiteReleasesDueSince)
            .ThenBy(video => video.Id)
            .Take(VideosPerPass)
            .ToListAsync(cancellationToken);

        if (videos.Count == 0)
        {
            return (0, false);
        }

        // ADR 0070: a Release of an Ignored Site is not asked about again.
        var ignored = await IgnoredSites.LocalIds(context).ToHashSetAsync(cancellationToken);
        var bySite = videos
            .Where(video => video.Available && video.SiteId is { } site && !ignored.Contains(site))
            .ToLookup(video => video.SiteId!.Value);
        var sites = bySite.Select(site => site.Key).ToArray();
        var since = time.GetUtcNow().AddDays(-IndexerWindowPolicy.InitialDays);

        var placed = await context.Releases
            .Where(release => release.IdentificationState == IdentificationState.SiteOnly
                && release.SiteId != null && sites.Contains(release.SiteId.Value))
            .Select(release => new
            {
                release.Id,
                release.Title,
                SiteId = release.SiteId!.Value,
                release.PostDate,
                AnsweredAt = release.IdentificationValidatedAt ?? release.LastIdentifiedAt,
            })
            .ToListAsync(cancellationToken);

        bool Before(DateTimeOffset? answered, CatalogueVideoRow video) =>
            answered is not { } at || at <= video.UpdatedAtUtc + BetweenClocks;

        var titles = placed
            .Where(release => release.PostDate >= since && bySite[release.SiteId].Any(video =>
                Before(release.AnsweredAt, video)
                && (video.ReleaseDate is not { } day
                    || DateOnly.FromDateTime(release.PostDate.UtcDateTime).AddDays(EarlyDays) >= day)))
            .Select(release => release.Title)
            .ToHashSet(StringComparer.Ordinal);

        // Every copy of a title, whenever it was posted: one left behind would
        // hand its old answer to the others, because Identification asks about
        // a name once and not once per copy.
        var due = placed
            .Where(release => titles.Contains(release.Title)
                && bySite[release.SiteId].Any(video => Before(release.AnsweredAt, video)))
            .Select(release => release.Id)
            .ToArray();

        foreach (var batch in due.Chunk(1000))
        {
            foreach (var release in await context.Releases
                         .AsTracking()
                         .Where(release => batch.Contains(release.Id))
                         .ToListAsync(cancellationToken))
            {
                Reconsider(release);
            }
        }

        foreach (var video in videos)
        {
            video.SiteReleasesDueSince = null;
        }

        await context.SaveChangesAsync(cancellationToken);

        if (due.Length > 0)
        {
            logger.LogInformation(
                "{Videos} new or changed Video(s) had {Releases} Release(s) of their Sites reconsidered.",
                videos.Count,
                due.Length);
        }

        return (videos.Count, videos.Count == VideosPerPass);
    }

    /// <summary>
    /// Puts one Release back in front of Identification.
    /// </summary>
    /// <remarks>
    /// The original tuple-bound answer and proof are retained for server
    /// validation. Awaiting rows cannot satisfy the local exact-answer cache.
    /// </remarks>
    private static void Reconsider(ReleaseRow release)
    {
        release.IdentificationValidatedAt = null;
        release.IdentificationDetailsPending = false;
        release.DetailRetryAt = null;
        release.IdentificationState = IdentificationState.Awaiting;
        release.VideoId = null;
        release.Confidence = null;
        release.MatchedBy = null;
        release.SiteId = null;
        release.SearchWasReason = false;
    }
}
