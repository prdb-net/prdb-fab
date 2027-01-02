using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Catalogue;
using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Infrastructure.Persistence;

namespace Prdb.Fab.Infrastructure.Acquisition;

/// <summary>Submits the next ranked Release after a person's Download failed.</summary>
/// <remarks>
/// Apart from <see cref="DownloadFollowingRoutine"/> so that an Indexer which
/// refuses an NZB backs off here, and not the five-second poll every
/// Outstanding Download depends on.
/// </remarks>
public sealed class DownloadRetryRoutine(
    FabDbContext context,
    ReleaseRankings rankings,
    PersonDownloads personDownloads) : IRoutine
{
    public const string RoutineName = "Download retries";
    private const int BatchSize = 100;

    public string Name => RoutineName;
    public Lane Lane => Lane.Live;
    public TimeSpan Cadence => TimeSpan.FromSeconds(5);

    /// <summary>
    /// The failed Downloads still owed another Release: the latest attempt was
    /// a person's, the Video is still wanted, and a matched Release is unused.
    /// </summary>
    /// <remarks>
    /// A Wanted write prdb has not accepted still counts as intent (ADR 0048),
    /// except on an ignored Site, whose refused write is only kept to say so.
    /// </remarks>
    public static IQueryable<DownloadRow> Retryable(FabDbContext context, int retryBudget) =>
        context.Downloads.Where(last => last.OriginIsPerson
            && last.State == DownloadState.Failed
            && !context.Downloads.Any(other => other.VideoId == last.VideoId
                && (other.State != DownloadState.Failed || other.CreatedAt > last.CreatedAt))
            && context.Downloads.Count(other => other.VideoId == last.VideoId) < retryBudget
            && (context.WantedVideos.Any(wanted => wanted.Video!.PrdbId == last.VideoId)
                || context.AccountPreferenceWrites.Any(write =>
                    write.Kind == AccountPreferenceKind.WantedVideo
                    && write.EntityId == last.VideoId
                    && write.Desired))
            && !context.CatalogueVideos.Any(video => video.PrdbId == last.VideoId
                && context.IgnoredSites.Any(site => site.Ignored && site.SitePrdbId == video.Site!.PrdbId))
            && context.Releases.Any(release => release.Video!.PrdbId == last.VideoId
                && release.IdentificationState == IdentificationState.Matched
                && !context.Downloads.Any(used => used.VideoId == last.VideoId
                    && used.IndexerId == release.IndexerId
                    && used.DerivedReleaseId == release.DerivedReleaseId)));

    public async Task<RunResult> RunAsync(string? target, CancellationToken cancellationToken)
    {
        var retryBudget = await context.Installation
            .Select(row => row.RetryBudget)
            .SingleAsync(cancellationToken);
        var candidates = (await Retryable(context, retryBudget)
                .AsNoTracking()
                .OrderBy(row => row.CreatedAt)
                .Select(row => row.VideoId)
                .ToListAsync(cancellationToken))
            .Distinct()
            .ToArray();
        if (candidates.Length == 0) return RunResult.NothingToDo;

        var handled = 0;
        var attempts = 0;
        string? indexerProblem = null;
        foreach (var chunk in candidates.Chunk(BatchSize))
        {
            // Asked a page at a time, so Videos whose Releases may not be used
            // cannot fill the batch and hold up a newer one.
            var ready = await rankings.ReadyVideosAsync(chunk, cancellationToken);
            foreach (var videoId in chunk.Where(ready.ContainsKey))
            {
                var verdict = await personDownloads.RetryNextAsync(videoId, cancellationToken);
                if (verdict?.Outcome == DownloadOutcome.ConnectionProblem) return RunResult.Failed(verdict.Detail);

                if (verdict?.Outcome == DownloadOutcome.IndexerProblem)
                {
                    indexerProblem = verdict.Detail;
                    attempts++;
                }
                else if (verdict?.Outcome is DownloadOutcome.Submitted
                    or DownloadOutcome.SubmissionUnknown
                    or DownloadOutcome.Rejected)
                {
                    handled++;
                    attempts++;
                }

                if (attempts >= BatchSize) return Result();
            }
        }

        return Result();

        // A longer wait beside progress, so a dead link is not fetched again
        // every five seconds.
        RunResult Result() => (handled, indexerProblem) switch
        {
            (0, null) => RunResult.NothingToDo,
            (0, { } problem) => RunResult.Failed(problem),
            (_, null) => RunResult.Handled(handled),
            (_, { } problem) => RunResult.Handled(handled, TimeSpan.FromMinutes(1), problem),
        };
    }
}
