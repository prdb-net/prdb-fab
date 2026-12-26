using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Filing;
using Prdb.Fab.Infrastructure.Persistence;

namespace Prdb.Fab.Infrastructure.Acquisition;

/// <summary>What is still on its way to the Library, as seen by a card and its Download action.</summary>
internal static class ActiveDownloads
{
    public static IQueryable<DownloadRow> ForCards(FabDbContext context) =>
        context.Downloads.Where(download => download.State == DownloadState.Outstanding
            || download.State == DownloadState.Completed
            // Collecting finishes before Identification and Filing. Keep the
            // card in Processing while the file is still moving through them.
            || (download.State == DownloadState.Collected && context.ArrivingFiles.Any(file =>
                file.DownloadId == download.Id && file.State != ArrivingFileState.Filed
                && file.Reason == null && (file.VideoId == null || file.VideoId == download.VideoId))));

    public static async Task<Dictionary<Guid, CardDownload>> ForVideosAsync(
        FabDbContext context, DownloadProgress progress, Guid[] videoIds, CancellationToken cancellationToken)
    {
        if (videoIds.Length == 0)
        {
            return [];
        }

        var active = ForCards(context);
        var attempts = await context.Downloads
            .Where(row => videoIds.Contains(row.VideoId))
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Select(row => new
            {
                row.VideoId, row.Id, row.State, row.SubmissionState, row.Cause,
                Active = active.Any(current => current.Id == row.Id),
            })
            .ToListAsync(cancellationToken);
        var cards = new Dictionary<Guid, CardDownload>();
        foreach (var group in attempts.GroupBy(row => row.VideoId))
        {
            // A retry supersedes a failure. A different Release of the same
            // Video can still be active while another attempt has ended.
            if (group.FirstOrDefault(row => row.Active) is { } current)
            {
                cards[group.Key] = new(current.Id, current.State, current.SubmissionState,
                    current.State == DownloadState.Outstanding ? progress.Percent(current.Id) : null);
            }
            else if (group.First() is { State: DownloadState.Failed } failed)
            {
                cards[group.Key] = new(Problem: new(failed.Id, failed.Cause, null, null));
            }
        }

        // A file can arrive without a Download. Prefer its identified Video
        // and only fall back to the Download's Video while it is unnamed.
        var open = context.ArrivingFiles.Where(file => file.Reason != null);
        var identified = open.Where(file => file.VideoId != null && videoIds.Contains(file.VideoId.Value))
            .Select(file => new { VideoId = file.VideoId!.Value, file.DownloadId, file.Id, file.Reason });
        var unnamed = from file in open
                      join download in context.Downloads on file.DownloadId equals download.Id
                      where file.VideoId == null && videoIds.Contains(download.VideoId)
                      select new { download.VideoId, file.DownloadId, file.Id, file.Reason };
        var reviews = await identified.Concat(unnamed).OrderByDescending(file => file.Id).ToListAsync(cancellationToken);
        foreach (var file in reviews.DistinctBy(row => row.VideoId))
        {
            var card = cards.GetValueOrDefault(file.VideoId) ?? new CardDownload();
            cards[file.VideoId] = card with { Problem = new(file.DownloadId, null, file.Id, file.Reason) };
        }
        return cards;
    }
}

internal sealed record CardDownload(
    Guid? Id = null,
    DownloadState? State = null,
    DownloadSubmissionState? SubmissionState = null,
    int? Percent = null,
    DownloadProblem? Problem = null);

public sealed record DownloadProblem(
    Guid? DownloadId,
    DownloadCause? Cause,
    Guid? ReviewEntryId,
    ArrivingFileReason? Reason);
