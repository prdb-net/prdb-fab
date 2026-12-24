using Prdb.Fab.Core.Filing;
using Prdb.Fab.Infrastructure.Persistence;

namespace Prdb.Fab.Infrastructure.Filing;

/// <summary>
/// ADR 0069's groups as queries, so that the header, the status page, the
/// webhook and the queue itself cannot each count something else.
/// </summary>
/// <remarks>
/// The same rule as <see cref="ReviewQueueGroups.Of"/>, which SQLite cannot
/// run. A test holds the two together.
/// </remarks>
public static class ReviewQueueRows
{
    /// <summary>Every open entry a person can decide, and the only thing that is counted.</summary>
    public static IQueryable<ArrivingFileRow> ReviewWaiting(this FabDbContext context) =>
        context.ArrivingFiles.Where(row => row.Reason != null
            && row.Reason != ArrivingFileReason.UnreadableQuality
            && (row.Reason != ArrivingFileReason.Unidentified
                || row.VideoId != null
                || context.ArrivingFileCandidates.Any(candidate => candidate.ArrivingFileId == row.Id)));

    public static IQueryable<ArrivingFileRow> ReviewGroup(this FabDbContext context, ReviewQueueGroup group) =>
        group switch
        {
            ReviewQueueGroup.Proposed => context.ArrivingFiles.Where(row =>
                row.Reason == ArrivingFileReason.Unidentified && row.VideoId != null),
            ReviewQueueGroup.Candidates => context.ArrivingFiles.Where(row =>
                row.Reason == ArrivingFileReason.Unidentified && row.VideoId == null
                && context.ArrivingFileCandidates.Any(candidate => candidate.ArrivingFileId == row.Id)),
            ReviewQueueGroup.Library => context.ArrivingFiles.Where(row =>
                row.Reason != null
                && row.Reason != ArrivingFileReason.Unidentified
                && row.Reason != ArrivingFileReason.UnreadableQuality),
            ReviewQueueGroup.NoMatch => context.ArrivingFiles.Where(row =>
                row.Reason == ArrivingFileReason.UnreadableQuality
                || (row.Reason == ArrivingFileReason.Unidentified && row.VideoId == null
                    && !context.ArrivingFileCandidates.Any(candidate => candidate.ArrivingFileId == row.Id))),
            _ => throw new ArgumentOutOfRangeException(nameof(group), group, null),
        };
}
