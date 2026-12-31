using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core;
using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Infrastructure.Persistence;

namespace Prdb.Fab.Infrastructure.Acquisition;

/// <summary>The local Download record and its two local-only actions.</summary>
public sealed class DownloadBrowse(FabDbContext context, DownloadOrigins origins, DownloadProgress progress)
{
    public const int APage = 50;

    public Task<DownloadPage> ReadAsync(
        DownloadState? state,
        Guid? indexerId,
        int page,
        CancellationToken cancellationToken = default) =>
        ReadAsync(state, indexerId, downloadId: null, page, cancellationToken);

    public async Task<DownloadPage> ReadAsync(
        DownloadState? state,
        Guid? indexerId,
        Guid? downloadId,
        int page,
        CancellationToken cancellationToken = default)
    {
        var wanted = Paging.Wanted(page);
        var indexers = await context.Downloads
            .AsNoTracking()
            .Join(context.Indexers, download => download.IndexerId, indexer => indexer.Id, (_, indexer) => indexer)
            .Distinct()
            .OrderBy(indexer => indexer.Name)
            .ThenBy(indexer => indexer.Id)
            .Select(indexer => new DownloadIndexer(indexer.Id, indexer.Name))
            .ToListAsync(cancellationToken);

        // Every filter but the state one. The counts are read from this set and
        // the page from the same set narrowed by the state, so choosing an
        // Indexer narrows both while choosing a state narrows only the page —
        // the counts are what a person reads to decide whether to choose one.
        var counted = context.Downloads.AsNoTracking();
        if (indexerId is not null) counted = counted.Where(row => row.IndexerId == indexerId);
        if (downloadId is not null) counted = counted.Where(row => row.Id == downloadId);

        var relevant = state is null ? counted : counted.Where(row => row.State == state);

        var counts = await counted
            .GroupBy(row => row.State)
            .Select(group => new { State = group.Key, Count = group.Count() })
            .ToDictionaryAsync(entry => entry.State, entry => entry.Count, cancellationToken);
        var total = await relevant.CountAsync(cancellationToken);
        var rows = await relevant
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Skip(Paging.Skip(wanted, APage))
            .Take(APage)
            .Select(row => new
            {
                row.Id,
                row.VideoId,
                ArtworkId = context.CatalogueVideos.Where(v => v.PrdbId == row.VideoId).Select(v => (long?)v.Id).SingleOrDefault(),
                Available = context.CatalogueVideos.Where(v => v.PrdbId == row.VideoId).Select(v => (bool?)v.Available).SingleOrDefault(),
                MergedIntoId = context.CatalogueVideos.Where(v => v.PrdbId == row.VideoId).Select(v => v.MergedIntoId).SingleOrDefault(),
                VideoTitle = context.CatalogueVideos
                    .Where(video => video.PrdbId == row.VideoId)
                    .Select(video => video.Title)
                    .SingleOrDefault(),
                Site = context.CatalogueVideos
                    .Where(video => video.PrdbId == row.VideoId)
                    .Select(video => video.Site == null ? null : video.Site.Title)
                    .SingleOrDefault(),
                row.IndexerId,
                IndexerName = context.Indexers
                    .Where(indexer => indexer.Id == row.IndexerId)
                    .Select(indexer => indexer.Name)
                    .SingleOrDefault(),
                row.DerivedReleaseId,
                row.SubmittedName,
                Size = context.Releases
                    .Where(release => release.IndexerId == row.IndexerId
                        && release.DerivedReleaseId == row.DerivedReleaseId)
                    .Select(release => release.Size)
                    .SingleOrDefault(),
                row.NzoId,
                row.SubmissionState,
                row.State,
                row.Cause,
                row.LastSabnzbdStatus,
                row.FailMessage,
                row.StageLog,
                row.OutstandingSince,
                row.OriginIsPerson,
                row.CreatedAt,
            })
            .ToListAsync(cancellationToken);
        var resolvedOrigins = await origins.ForAsync(rows.Select(row => row.Id).ToArray(), cancellationToken);

        return new(
            [.. rows.Select(row => new DownloadViewRow(
                row.Id,
                row.VideoId,
                row.VideoTitle ?? "Unknown Video",
                row.Site,
                new DownloadIndexer(row.IndexerId, row.IndexerName ?? "Unknown Indexer"),
                row.DerivedReleaseId,
                row.SubmittedName,
                row.Size,
                row.NzoId,
                row.SubmissionState,
                row.State,
                row.Cause,
                row.LastSabnzbdStatus,
                row.FailMessage,
                row.StageLog,
                row.OutstandingSince,
                resolvedOrigins[row.Id],
                row.CreatedAt,
                Sync.CatalogueAvailability.Notice(row.Available ?? true, row.MergedIntoId),
                row.State == DownloadState.Outstanding ? progress.Percent(row.Id) : null,
                row.ArtworkId))],
            indexers,
            wanted,
            APage,
            total,
            new DownloadStateCounts(
                counts.GetValueOrDefault(DownloadState.Outstanding),
                counts.GetValueOrDefault(DownloadState.Completed),
                counts.GetValueOrDefault(DownloadState.Collected),
                counts.GetValueOrDefault(DownloadState.Failed),
                counts.GetValueOrDefault(DownloadState.Abandoned)));
    }

    public async Task<DownloadSelectionPreview> PreviewStopFollowingAsync(
        IReadOnlyCollection<Guid> downloadIds,
        CancellationToken cancellationToken = default)
    {
        var ids = downloadIds.Distinct().ToArray();
        var downloads = await SelectionAsync(ids, cancellationToken);
        var outcome = ids.Length > 0
            && downloads.Count == ids.Length
            && downloads.All(row => row.State == DownloadState.Outstanding)
                ? DownloadSelectionOutcome.Ready
                : DownloadSelectionOutcome.SelectionChanged;
        return new(outcome, downloads, DetailOf(outcome));
    }

    public async Task<DownloadSelectionVerdict> StopFollowingAsync(
        IReadOnlyCollection<Guid> downloadIds,
        CancellationToken cancellationToken = default)
    {
        var preview = await PreviewStopFollowingAsync(downloadIds, cancellationToken);
        if (preview.Outcome != DownloadSelectionOutcome.Ready)
        {
            return new(preview.Outcome, 0, preview.Detail);
        }

        var ids = preview.Downloads.Select(row => row.Id).ToArray();
        var changed = await context.Downloads
            .Where(row => ids.Contains(row.Id)
                && row.State == DownloadState.Outstanding
                && context.Downloads.Count(candidate => ids.Contains(candidate.Id)
                    && candidate.State == DownloadState.Outstanding) == ids.Length)
            .ExecuteUpdateAsync(update => update
                .SetProperty(row => row.State, DownloadState.Failed)
                .SetProperty(row => row.Cause, DownloadCause.Abandoned), cancellationToken);

        if (changed == ids.Length)
        {
            var automaticVideoIds = preview.Downloads
                .Where(row => row.Origin.Kind == DownloadOrigin.Automation)
                .Select(row => row.VideoId)
                .Distinct()
                .ToArray();
            if (automaticVideoIds.Length > 0)
            {
                var localVideoIds = await context.CatalogueVideos
                    .Where(row => automaticVideoIds.Contains(row.PrdbId)
                        && context.WantedVideos.Any(wanted => wanted.VideoId == row.Id))
                    .Select(row => row.Id)
                    .ToArrayAsync(cancellationToken);
                await context.Releases
                    .Where(row => row.VideoId != null
                        && localVideoIds.Contains(row.VideoId.Value)
                        && row.IdentificationState == Prdb.Fab.Core.ReleaseDiscovery.IdentificationState.Matched)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(row => row.AutomationPending, true)
                        .SetProperty(row => row.AutomationDecisionReason, (Prdb.Fab.Core.Automation.AutomationDecisionReason?)null),
                        cancellationToken);
            }
        }

        return changed == ids.Length
            ? new(DownloadSelectionOutcome.Stopped, changed,
                "Following stopped locally. SABnzbd was not changed.")
            : new(DownloadSelectionOutcome.SelectionChanged, 0,
                "The selection changed before the action; nothing was stopped.");
    }

    public async Task<DownloadResetPreview> PreviewResetAsync(
        Guid videoId,
        CancellationToken cancellationToken = default)
    {
        var downloads = await ForVideoAsync(videoId, cancellationToken);
        return new(
            downloads.Count == 0 ? DownloadResetOutcome.NothingToReset : DownloadResetOutcome.Ready,
            videoId,
            downloads,
            downloads.Count == 0
                ? "This Video has no Download history to reset."
                : "This exact Video's local Download history will be deleted. SABnzbd will not be changed.");
    }

    public async Task<DownloadResetVerdict> ResetAsync(
        Guid videoId,
        IReadOnlyCollection<Guid> downloadIds,
        CancellationToken cancellationToken = default)
    {
        var preview = await PreviewResetAsync(videoId, cancellationToken);
        if (preview.Outcome != DownloadResetOutcome.Ready)
        {
            return new(preview.Outcome, 0, preview.Detail);
        }

        var expected = preview.Downloads.Select(row => row.Id).Order().ToArray();
        var supplied = downloadIds.Distinct().Order().ToArray();
        if (!expected.SequenceEqual(supplied))
        {
            return new(
                DownloadResetOutcome.SelectionChanged,
                0,
                "The Download history changed after the preview; nothing was reset.");
        }

        var removed = await context.Downloads
            .Where(row => row.VideoId == videoId
                && supplied.Contains(row.Id)
                && context.Downloads.Count(candidate => candidate.VideoId == videoId) == supplied.Length)
            .ExecuteDeleteAsync(cancellationToken);
        if (removed == supplied.Length)
        {
            var localVideoId = await context.CatalogueVideos
                .Where(row => row.PrdbId == videoId)
                .Select(row => (long?)row.Id)
                .SingleOrDefaultAsync(cancellationToken);
            if (localVideoId is not null)
            {
                await context.Releases
                    .Where(row => row.VideoId == localVideoId)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(row => row.AutomationPending, true)
                        .SetProperty(row => row.AutomationDecisionReason, (Prdb.Fab.Core.Automation.AutomationDecisionReason?)null),
                        cancellationToken);
            }
        }
        return removed == supplied.Length
            ? new(DownloadResetOutcome.Reset, removed,
                "The local Download history for this Video was reset. SABnzbd was not changed.")
            : new(DownloadResetOutcome.SelectionChanged, 0,
                "The Download history changed during the action; nothing was reset.");
    }

    public async Task<IReadOnlyList<DownloadSelectionRow>> ForVideoAsync(
        Guid videoId,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.Downloads
            .AsNoTracking()
            .Where(row => row.VideoId == videoId)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken);
        var resolvedOrigins = await origins.ForAsync(rows.Select(row => row.Id).ToArray(), cancellationToken);
        return [.. rows.Select(row => new DownloadSelectionRow(
            row.Id,
            row.VideoId,
            row.SubmittedName,
            row.State,
            row.Cause,
            row.NzoId,
            resolvedOrigins[row.Id]))];
    }

    private async Task<IReadOnlyList<DownloadSelectionRow>> SelectionAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken)
    {
        var rows = await context.Downloads
            .AsNoTracking()
            .Where(row => ids.Contains(row.Id))
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken);
        var resolvedOrigins = await origins.ForAsync(rows.Select(row => row.Id).ToArray(), cancellationToken);
        return [.. rows.Select(row => new DownloadSelectionRow(
            row.Id,
            row.VideoId,
            row.SubmittedName,
            row.State,
            row.Cause,
            row.NzoId,
            resolvedOrigins[row.Id]))];
    }

    private static string DetailOf(DownloadSelectionOutcome outcome) => outcome switch
    {
        DownloadSelectionOutcome.Ready => "Following will stop locally for these Downloads. SABnzbd will not be changed.",
        _ => "Every selected Download must still be Outstanding; nothing was changed.",
    };
}

public enum DownloadSelectionOutcome { Ready, SelectionChanged, Stopped }
public enum DownloadResetOutcome { Ready, NothingToReset, SelectionChanged, Reset }

public sealed record DownloadIndexer(Guid Id, string Name);
public sealed record DownloadViewRow(
    Guid Id,
    Guid VideoId,
    string VideoTitle,
    /// <summary>
    /// The Site the Video was released under, because catalogue titles repeat
    /// across Sites and a title alone does not name a Video. Null for the
    /// reason the column is (ADR 0013): a Video whose Site row has not been
    /// fetched yet has no Site here, and a Download does not invent one.
    /// </summary>
    string? Site,
    DownloadIndexer Indexer,
    string DerivedReleaseId,
    string SubmittedName,
    long? Size,
    string? NzoId,
    DownloadSubmissionState SubmissionState,
    DownloadState State,
    DownloadCause? Cause,
    string? LastSabnzbdStatus,
    string? FailMessage,
    string? StageLog,
    DateTimeOffset OutstandingSince,
    DownloadOriginView Origin,
    DateTimeOffset CreatedAt,
    string? CatalogueNotice = null,
    int? DownloadPercent = null,
    long? ArtworkId = null);
public sealed record DownloadPage(
    IReadOnlyList<DownloadViewRow> Downloads,
    IReadOnlyList<DownloadIndexer> Indexers,
    int Page,
    int PageSize,
    int Total,
    DownloadStateCounts Counts);

/// <summary>
/// How many Downloads sit in each state under every filter but the state one,
/// so the strip of state filters is legible before one of them is chosen.
/// </summary>
/// <remarks>
/// A record rather than a dictionary keyed by <see cref="DownloadState"/>: a
/// dictionary reaches <c>schema.d.ts</c> as a partial map and every reader then
/// writes <c>?? 0</c> for a state that is simply empty. This makes zero a value
/// the API states.
/// </remarks>
public sealed record DownloadStateCounts(
    int Outstanding,
    int Completed,
    int Collected,
    int Failed,
    int Abandoned);
public sealed record DownloadSelectionRow(
    Guid Id,
    Guid VideoId,
    string SubmittedName,
    DownloadState State,
    DownloadCause? Cause,
    string? NzoId,
    DownloadOriginView Origin);
public sealed record DownloadSelectionPreview(
    DownloadSelectionOutcome Outcome,
    IReadOnlyList<DownloadSelectionRow> Downloads,
    string Detail);
public sealed record DownloadSelectionVerdict(DownloadSelectionOutcome Outcome, int Changed, string Detail);
public sealed record DownloadResetPreview(
    DownloadResetOutcome Outcome,
    Guid VideoId,
    IReadOnlyList<DownloadSelectionRow> Downloads,
    string Detail);
public sealed record DownloadResetVerdict(DownloadResetOutcome Outcome, int Removed, string Detail);
