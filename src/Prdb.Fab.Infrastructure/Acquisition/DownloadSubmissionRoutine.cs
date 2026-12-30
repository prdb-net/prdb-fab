using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Infrastructure.Persistence;

namespace Prdb.Fab.Infrastructure.Acquisition;

/// <summary>Converges crash-safe manual Download reservations into SABnzbd.</summary>
public sealed class DownloadSubmissionRoutine(
    FabDbContext context,
    PersonDownloads downloads) : IRoutine
{
    public const string RoutineName = "downloads.submit-pending";
    private const int BatchSize = 25;

    public string Name => RoutineName;
    public Lane Lane => Lane.Live;
    public TimeSpan Cadence => TimeSpan.FromSeconds(5);

    public async Task<RunResult> RunAsync(string? target, CancellationToken cancellationToken)
    {
        var pending = await context.Downloads
            .Where(row => row.SubmissionState == DownloadSubmissionState.Pending
                && row.State == DownloadState.Outstanding)
            .OrderBy(row => row.CreatedAt)
            .Select(row => row.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);
        if (pending.Count == 0) return RunResult.NothingToDo;

        // One reservation that cannot be submitted yet says nothing about the
        // ones behind it, so the turn moves on until one of them is sent.
        string? waiting = null;
        string? problem = null;
        foreach (var id in pending)
        {
            var verdict = await downloads.SubmitPendingAsync(id, cancellationToken);
            switch (verdict?.Outcome)
            {
                case DownloadOutcome.Submitted or DownloadOutcome.Rejected:
                    return RunResult.Handled(1);
                case DownloadOutcome.ReleaseNotEligible:
                    waiting ??= verdict.Detail;
                    break;
                case DownloadOutcome.IndexerProblem:
                    problem ??= verdict.Detail;
                    break;
                default:
                    return RunResult.Failed(verdict?.Detail ?? "The pending Download disappeared.");
            }
        }

        return problem is null
            ? RunResult.Deferred(TimeSpan.FromSeconds(30), waiting)
            : RunResult.Failed(problem);
    }
}
