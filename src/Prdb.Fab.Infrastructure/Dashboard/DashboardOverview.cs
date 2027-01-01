using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Filing;
using Prdb.Fab.Infrastructure.Acquisition;
using Prdb.Fab.Infrastructure.Filing;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.Sync;

namespace Prdb.Fab.Infrastructure.Dashboard;

/// <summary>A local read of work in progress and recent arrivals. Opening it schedules no work.</summary>
public sealed class DashboardOverview(FabDbContext context, TimeProvider time, DownloadProgress progress)
{
    // The navigation only needs the two counts, even on pages that stay open for hours.
    public async Task<NavigationCounts> CountsAsync(CancellationToken cancellationToken) => new(
        await context.Downloads.CountAsync(row => row.State == DownloadState.Outstanding, cancellationToken),
        await context.ReviewWaiting().CountAsync(cancellationToken));

    public async Task<DashboardState> ReadAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var counts = await context.Downloads
            .Where(row => row.State == DownloadState.Outstanding || row.State == DownloadState.Completed)
            .GroupBy(row => row.State)
            .Select(group => new { State = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.State, row => row.Count, cancellationToken);

        var active = await context.Downloads
            .Where(row => row.State == DownloadState.Outstanding)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Take(5)
            .Select(row => new
            {
                row.Id,
                Title = context.CatalogueVideos.Where(video => video.PrdbId == row.VideoId)
                    .Select(video => video.Title).SingleOrDefault() ?? "Unknown Video",
                row.SubmissionState,
                row.LastSabnzbdStatus,
                row.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        // A Wanted membership is unique per Video. Several held Qualities
        // still satisfy just one membership, including files awaiting a recheck.
        var wanted = await context.WantedVideos
            .GroupBy(row => 1)
            .Select(group => new
            {
                Total = group.Count(),
                Held = group.Count(row => context.VideoFiles.Any(file => file.LibraryEntryVideoId == row.Video!.PrdbId)),
            })
            .SingleOrDefaultAsync(cancellationToken);

        return new DashboardState(
            counts.GetValueOrDefault(DownloadState.Outstanding),
            counts.GetValueOrDefault(DownloadState.Completed),
            [.. active.Select(row => new DashboardDownload(
                row.Id, row.Title, row.SubmissionState, row.LastSabnzbdStatus, row.CreatedAt, progress.Percent(row.Id)))],
            await context.ReviewWaiting().CountAsync(cancellationToken),
            wanted?.Total ?? 0,
            wanted?.Held ?? 0,
            await RecentAsync(cancellationToken),
            await DaysAsync(now, cancellationToken));
    }

    private async Task<IReadOnlyList<DashboardArrival>> RecentAsync(CancellationToken cancellationToken)
    {
        // Match Library's most recently filed order and retain the distinction
        // between a local artwork id and the prdb id used to open the entry.
        var entries = await context.LibraryEntries
            .Join(context.CatalogueVideos, entry => entry.VideoId, video => video.PrdbId,
                (entry, video) => new { Entry = entry, Video = video })
            .OrderByDescending(row => row.Entry.FiledAt)
            .ThenByDescending(row => row.Entry.VideoId)
            .Take(6)
            .Select(row => new
            {
                row.Video.PrdbId,
                row.Video.Id,
                row.Video.Title,
                Site = row.Video.Site == null ? null : row.Video.Site.Title,
                SitePrdbId = row.Video.Site == null ? (Guid?)null : row.Video.Site.PrdbId,
                row.Video.Available,
                row.Video.MergedIntoId,
                row.Entry.FiledAt,
                Qualities = context.VideoFiles.Where(file => file.LibraryEntryVideoId == row.Entry.VideoId)
                    .Select(file => file.QualityLabel).ToList(),
            })
            .ToListAsync(cancellationToken);

        var credits = await CatalogueBrowse.CardCreditsAsync(context, [.. entries.Select(row => row.Id)], cancellationToken);
        return [.. entries.Select(row => new DashboardArrival(
            row.PrdbId, row.Id, row.Title, row.Site, row.FiledAt,
            [.. row.Qualities.Distinct().Order(VideoQuality.BestFirst)],
            CatalogueAvailability.Notice(row.Available, row.MergedIntoId), row.SitePrdbId, credits[row.Id].ToArray()))];
    }

    private async Task<IReadOnlyList<DownloadDay>> DaysAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var first = now.UtcDateTime.Date.AddDays(-6);
        var since = new DateTimeOffset(first, TimeSpan.Zero);
        // SQLite stores these timestamps in UTC. The provider cannot group
        // a converted DateTimeOffset by Date, but can compare it to midnight.
        // Group in one scan and return at most seven counts.
        var totals = await context.Downloads
            .Where(row => row.CreatedAt >= since && row.CreatedAt <= now)
            .GroupBy(row => row.CreatedAt < since.AddDays(1) ? 0
                : row.CreatedAt < since.AddDays(2) ? 1
                : row.CreatedAt < since.AddDays(3) ? 2
                : row.CreatedAt < since.AddDays(4) ? 3
                : row.CreatedAt < since.AddDays(5) ? 4
                : row.CreatedAt < since.AddDays(6) ? 5 : 6)
            .Select(group => new { Offset = group.Key, Count = group.Count() })
            .ToDictionaryAsync(day => day.Offset, day => day.Count, cancellationToken);

        return [.. Enumerable.Range(0, 7).Select(offset =>
            new DownloadDay(DateOnly.FromDateTime(first.AddDays(offset)), totals.GetValueOrDefault(offset)))];
    }
}

public sealed record NavigationCounts(int Outstanding, int WaitingForReview);

public sealed record DashboardState(
    int Outstanding,
    int AwaitingCollection,
    IReadOnlyList<DashboardDownload> ActiveDownloads,
    int WaitingForReview,
    int Wanted,
    int HeldWanted,
    IReadOnlyList<DashboardArrival> Recent,
    IReadOnlyList<DownloadDay> DownloadsByDay);

public sealed record DashboardDownload(
    Guid Id, string Title, DownloadSubmissionState SubmissionState, string? LastSabnzbdStatus, DateTimeOffset CreatedAt,
    int? DownloadPercent);

public sealed record DashboardArrival(
    Guid VideoId, long ArtworkId, string Title, string? Site, DateTimeOffset FiledAt,
    IReadOnlyList<string> Qualities, string? CatalogueNotice, Guid? SitePrdbId, IReadOnlyList<PreviewActor> Actors);

public sealed record DownloadDay(DateOnly Date, int Count);
