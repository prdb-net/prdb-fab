using Prdb.Fab.Core.Filing;
using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Core.Sync;
using Prdb.Fab.Infrastructure.Persistence;

namespace Prdb.Fab.Infrastructure.Filing;

/// <summary>Asks prdb to identify already-probed files without reopening them.</summary>
public sealed class ArrivalIdentificationRoutine(
    ArrivalIdentifier identifier,
    FabDbContext context,
    PreviewHashEvidence evidence) : IRoutine
{
    public const string RoutineName = "Arrival identification";

    public string Name => RoutineName;
    public Lane Lane => Lane.Sync;
    public TimeSpan Cadence => TimeSpan.FromSeconds(10);

    public async Task<RunResult> RunAsync(string? target, CancellationToken cancellationToken)
    {
        var identified = await identifier.IdentifyAsync(
            context.ArrivingFiles.Where(row =>
                row.State == ArrivingFileState.AwaitingIdentification && row.Reason == null),
            PrdbWork.Identification,
            cancellationToken);

        // ADR 0062's pass runs whether or not anything was asked, and that is
        // the whole of why it does not need a routine of its own: it spends no
        // prdb request, so nothing about it depends on there being an answer to
        // ask for. A file that has sat in the Review Queue for a week is
        // identified on the tick after somebody opens its Video's Preview.
        // Where something was asked it comes after prdb's answer and never
        // instead of it: what it reaches is exactly the files the ladder named
        // nothing for.
        var followed = await evidence.SweepAsync(cancellationToken);

        return identified + followed == 0
            ? RunResult.NothingToDo
            : RunResult.Handled(identified + followed);
    }
}
