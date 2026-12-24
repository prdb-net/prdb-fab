using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core.Filing;
using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Core.Sync;
using Prdb.Fab.Infrastructure.Persistence;

namespace Prdb.Fab.Infrastructure.Filing;

/// <summary>
/// ADR 0069: asks prdb again about the files it named nothing for, so that one
/// it has learnt since leaves <em>No match</em> without anybody looking there.
/// </summary>
/// <remarks>
/// A routine of its own beside <see cref="ArrivalIdentificationRoutine"/>
/// because its request is background work: the governor may put it off for as
/// long as it likes, and a file that has just arrived must not wait with it.
/// </remarks>
public sealed class UnmatchedFilesRoutine(
    FabDbContext context,
    ArrivalIdentifier identifier,
    TimeProvider time) : IRoutine
{
    public const string RoutineName = "Files without a match";

    public string Name => RoutineName;
    public Lane Lane => Lane.Sync;

    /// <summary>How often to look. What is due is on each file's own row.</summary>
    public TimeSpan Cadence => TimeSpan.FromMinutes(15);

    public async Task<RunResult> RunAsync(string? target, CancellationToken cancellationToken)
    {
        var asked = await identifier.IdentifyAsync(
            Due(context, time.GetUtcNow()),
            PrdbWork.UnmatchedFiles,
            cancellationToken);

        return asked == 0
            ? RunResult.NothingToDo
            : RunResult.Handled(asked, asked == ArrivalIdentifier.BatchSize ? TimeSpan.Zero : Cadence);
    }

    /// <summary>
    /// A file with no row yet has never been asked about again, which is every
    /// one that was already waiting when this arrived.
    /// </summary>
    public static IQueryable<ArrivingFileRow> Due(FabDbContext context, DateTimeOffset now) =>
        context.ReviewGroup(ReviewQueueGroup.NoMatch).Where(row =>
            row.Reason == ArrivingFileReason.Unidentified
            && row.IsOnDisk
            && !context.UnmatchedFiles.Any(asked => asked.ArrivingFileId == row.Id && asked.DueAt > now));
}
