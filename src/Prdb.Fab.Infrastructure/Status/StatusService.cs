using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Filing;
using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Core.Automation;
using Prdb.Fab.Core.Sync;
using Prdb.Fab.Infrastructure.Acquisition;
using Prdb.Fab.Infrastructure.Connections;
using Prdb.Fab.Infrastructure.Filing;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.ReleaseDiscovery;
using Prdb.Fab.Infrastructure.Reporting;
using Prdb.Fab.Infrastructure.Sync;
using Prdb.Fab.Infrastructure.Automation;

namespace Prdb.Fab.Infrastructure.Status;

/// <summary>ADR 0018's local, derived answer to “is anything broken?”.</summary>
public sealed class StatusService(
    FabDbContext context,
    PrdbGovernor governor,
    ReportingSettings reporting,
    CataloguePins cataloguePins,
    RecentWindowCoverage recentWindow,
    VideoChangeCoverage videoChanges,
    IRoutineStore routineStore,
    IndexerSearch indexerSearch,
    TimeProvider time,
    AutopilotSettings autopilotSettings)
{
    private static readonly string[] StageOrder = ["sync-prdb", "sync-indexers", "match", "decide", "download", "file"];

    /// <summary>
    /// Where every Gap and Brake about publishing points, and where the two
    /// preview routines answer for themselves.
    /// </summary>
    /// <remarks>
    /// Not <c>/settings/reporting</c>, which is where the switch is: a person
    /// following a Brake about an upload nobody can account for wants the row
    /// and the two things they may do about it, not the checkbox that decides
    /// whether more are made.
    /// </remarks>
    private const string PublicationsRoute = "/settings/reporting/publications";

    private sealed record ReviewCount(Guid? DownloadId, int Count);
    private sealed record OutstandingDownload(int Count, DateTimeOffset Since, string? Status);

    public async Task<StatusState> ReadAsync(CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        var sevenDaysAgo = now.AddDays(-7);
        var routines = await context.Routines.OrderBy(row => row.Name).ThenBy(row => row.Target).ToListAsync(cancellationToken);
        var routineIds = routines.Select(row => row.Id).ToArray();
        var runs = await context.RoutineRuns
            .Where(row => routineIds.Contains(row.RoutineId))
            .OrderBy(row => row.StartedAt)
            .ToListAsync(cancellationToken);
        var indexers = await context.Indexers.OrderBy(row => row.Rank).ThenBy(row => row.Name).ToListAsync(cancellationToken);
        var walkStates = await context.IndexerWalkStates.ToListAsync(cancellationToken);
        var installation = await context.Installation.SingleAsync(cancellationToken);
        var automationRules = await context.AutomationRules.OrderBy(row => row.Name).ToListAsync(cancellationToken);
        var rulesWithIndexers = await context.AutomationRuleIndexers
            .Where(row => row.Indexer != null && row.Indexer.Enabled)
            .Select(row => row.AutomationRuleId)
            .Distinct()
            .ToListAsync(cancellationToken);
        foreach (var rule in automationRules.Where(rule => !rule.SuppliedWanted && !rulesWithIndexers.Contains(rule.Id)))
        {
            // A deleted last Indexer leaves the rule visible and off. This is
            // the observable safety state even for databases changed by an
            // older build that did not persist the disabling write itself.
            rule.Enabled = false;
        }
        var reportingState = await reporting.ReadAsync(cancellationToken);
        var recentCoverage = await recentWindow.ReadAsync(cancellationToken);

        var indexerBudgets = new Dictionary<Guid, IndexerBudgetPlan>();
        foreach (var indexer in indexers.Where(row => row.Enabled && walkStates.Any(walk => walk.IndexerId == row.Id)))
            indexerBudgets[indexer.Id] = await indexerSearch.BudgetAsync(indexer.Id, cancellationToken);

        var workSets = await WorkSetsAsync(routines, reportingState, cancellationToken);
        var runsByRoutine = runs.ToLookup(run => run.RoutineId);
        var routineFacts = routines.Select(row => DescribeRoutine(
            row,
            indexers,
            runsByRoutine[row.Id].ToArray(),
            workSets.GetValueOrDefault(Key(row.Name, row.Target)))).ToArray();

        // ADR 0064's publishing side, read once: the Brakes below and the facts
        // on the prdb stage are two views of the same numbers, and asking twice
        // would let them disagree on a page whose whole job is to be believed.
        var publishing = await PublishingAsync(cancellationToken);

        var autopilot = await autopilotSettings.ReadAsync(cancellationToken);
        var preparation = await context.CollectionPreparations.SingleOrDefaultAsync(cancellationToken);
        var conditions = new List<StatusCondition>();
        if (preparation is { Phase: not "Ready" })
            conditions.Add(preparation.Error is { } error
                ? Gap("Collection preparation needs attention", error, "file", "/settings/library/collection")
                : Brake("Collection preparation holds automatic Downloads", autopilot.Detail, "decide", "/settings/library/collection"));
        if (autopilot.Present && autopilot.Phase is "Connections" or "WantedBaseline")
            conditions.Add(autopilot.Phase == "Connections"
                ? Gap("Wanted autopilot is waiting for a Connection", autopilot.Detail, "decide", autopilot.ActionRoute)
                : Brake("Wanted autopilot is waiting for its baseline", autopilot.Detail, "decide", autopilot.ActionRoute));
        var blockedReturns = await context.CollectionUndos.CountAsync(row => row.CompletedAt == null && row.Error != null, cancellationToken);
        if (blockedReturns > 0)
            conditions.Add(Gap($"{blockedReturns} collection return(s) need attention", "Check the return preview for conflicting or unavailable paths. Files remain held until safely returned.", "file", "/settings/library/collection/undo"));
        if (preparation?.Phase is "Undoing" or "UndoComplete")
            conditions.Add(Brake("Collection returns hold automatic acquisition", "Review return progress, then explicitly resume automatic acquisition when ready.", "decide", "/settings/library/collection/undo"));
        AddInstallationGaps(conditions, installation, governor);
        AddRecentWindowGaps(conditions, installation, recentCoverage);
        AddRoutineGaps(conditions, routines, runs, indexers, workSets);
        AddDeferralBrakes(conditions, routines, now);
        AddIndexerBudgetBrakes(conditions, indexers, walkStates, now);
        foreach (var indexer in indexers.Where(row => row.Enabled))
        {
            if (!indexerBudgets.TryGetValue(indexer.Id, out var budget)) continue;
            var headPages = walkStates.Single(row => row.IndexerId == indexer.Id).HeadPagesPerPoll;
            var dailyRequired = Math.Clamp(headPages, 1, 10) * IndexerQueryBudget.PollsPerDay + Math.Max(1, budget.MinimumDailyCost);
            if (dailyRequired > indexer.DailyQueryBudget)
                conditions.Add(Gap($"{indexer.Name}'s Daily Query Budget cannot sustain the minimum",
                    $"At least {dailyRequired} queries/day are needed for measured head polling and 14-day coverage; "
                    + $"the configured budget is {indexer.DailyQueryBudget} (short by at least {dailyRequired - indexer.DailyQueryBudget}).",
                    "sync-indexers", $"/settings/connections/indexers/{indexer.Id:D}"));
        }
        AddReportingBrakes(conditions, reportingState, publishing);

        var admissions = await context.GateAdmissions.ToListAsync(cancellationToken);
        var gateTallies = await GateTalliesAsync(sevenDaysAgo, admissions, cancellationToken);
        var notDownloadedCounts = await context.ReleasesNotDownloaded
            .Where(row => row.At >= sevenDaysAgo)
            .GroupBy(row => row.Reason)
            .Select(group => new StatusNamedCount(group.Key, group.Count()))
            .ToListAsync(cancellationToken);
        var notDownloaded = notDownloadedCounts
            .OrderBy(item => item.Name, StringComparer.Ordinal)
            .ToArray();
        AddGateBrakes(conditions, gateTallies, admissions);

        var automaticDecisions = await context.Releases
            .Where(row => row.AutomationDecisionReason != null)
            .GroupBy(row => row.AutomationDecisionReason!.Value)
            .Select(group => new StatusAutomaticDecision(group.Key, group.Count()))
            .ToListAsync(cancellationToken);
        AddAutomationBrakes(conditions, automaticDecisions);

        var outstanding = context.Downloads.Where(row => row.State == DownloadState.Outstanding);
        var oldestOutstanding = await outstanding.OrderBy(row => row.OutstandingSince)
            // Count and oldest status share one database snapshot, without
            // loading the potentially large SABnzbd stage logs.
            .Select(row => new OutstandingDownload(outstanding.Count(), row.OutstandingSince, row.LastSabnzbdStatus))
            .FirstOrDefaultAsync(cancellationToken);
        var review = await context.ReviewWaiting()
            .GroupBy(row => row.DownloadId)
            .Select(group => new ReviewCount(group.Key, group.Count()))
            .ToListAsync(cancellationToken);
        var withoutMatch = await context.ReviewGroup(ReviewQueueGroup.NoMatch).CountAsync(cancellationToken);
        var filing = await context.ArrivingFiles
            .Where(row => row.State == ArrivingFileState.Filing)
            .OrderBy(row => row.LastAttemptedAt)
            .FirstOrDefaultAsync(cancellationToken);
        await AddDownloadBrakesAsync(conditions, review, installation.RetryBudget, cancellationToken);
        await AddLibraryVerificationGapAsync(conditions, cancellationToken);
        AddPublicationBrakes(conditions, publishing);

        var stages = StageOrder.Select(id => BuildStage(
            id,
            routineFacts,
            conditions,
            indexers,
            walkStates,
            gateTallies,
            notDownloaded,
            oldestOutstanding,
            review,
            withoutMatch,
            filing,
            installation,
            automationRules,
            automaticDecisions,
            autopilot,
            recentCoverage,
            governor,
            publishing,
            indexerBudgets,
            now)).ToArray();

        return new StatusState(
            conditions.Count(condition => condition.Kind == StatusConditionKind.Gap && !condition.Cleared),
            await LastUsefulActAsync(cancellationToken),
            stages,
            [new StatusLink("Downloads", "/downloads"), new StatusLink("Review Queue", "/review-queue"), new StatusLink("Operation Log", "/operation-log")]);
    }

    public async Task<RunNowVerdict> RunNowAsync(
        StatusRunNowRequest request,
        CancellationToken cancellationToken = default)
    {
        var row = await context.Routines.AsTracking().SingleOrDefaultAsync(
            item => item.Name == request.Name && item.Target == request.Target,
            cancellationToken);
        if (row is null)
        {
            return new RunNowVerdict(RunNowOutcome.Refused, "There is no schedule row for that routine.");
        }

        var now = time.GetUtcNow();
        if (UsesPrdb(request.Name) && governor.RefusedWith is not null)
        {
            return await NoteAsync(row, RunNowOutcome.Refused,
                "prdb has permanently refused the configured key. Repair the connection first.", now, cancellationToken);
        }

        if (UsesIndexerQueryBudget(request.Name) && Guid.TryParse(request.Target, out var indexerId))
        {
            var budget = await (from indexer in context.Indexers
                                join state in context.IndexerWalkStates on indexer.Id equals state.IndexerId
                                where indexer.Id == indexerId
                                select new { indexer.DailyQueryBudget, state.QueryDay, state.QueriesSpentToday })
                .SingleOrDefaultAsync(cancellationToken);
            if (budget is not null
                && budget.QueryDay.UtcDateTime.Date == now.UtcDateTime.Date
                && budget.QueriesSpentToday >= budget.DailyQueryBudget)
            {
                return await NoteAsync(row, RunNowOutcome.Deferred,
                    "The Indexer's daily query budget is spent. Run now cannot override it.", now, cancellationToken);
            }
        }

        var reportingState = await reporting.ReadAsync(cancellationToken);
        if (request.Name == ReportingRoutine.RoutineName
            && !reportingState.ReportFulfilments
            && !reportingState.ReportConfirmedAssignments)
        {
            return await NoteAsync(row, RunNowOutcome.Refused,
                "Both Reporting channels are switched off. Run now cannot override that choice.", now, cancellationToken);
        }

        var workSets = await WorkSetsAsync([row], reportingState, cancellationToken);
        if (EmptyWorkSetRefusesRunNow(request.Name)
            && workSets.GetValueOrDefault(Key(row.Name, row.Target)) is 0)
        {
            return await NoteAsync(row, RunNowOutcome.Refused,
                "The routine's work set is empty. Refreshing would do no work.", now, cancellationToken);
        }

        return await routineStore.RunNowDetailedAsync(request.Name, request.Target, cancellationToken);
    }

    private async Task<RunNowVerdict> NoteAsync(
        RoutineRow row,
        RunNowOutcome outcome,
        string detail,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        row.LastRunNowAt = now;
        row.LastRunNowOutcome = outcome;
        row.LastRunNowDetail = detail;
        row.RunNowPending = false;
        await context.SaveChangesAsync(cancellationToken);
        return new RunNowVerdict(outcome, detail);
    }

    private async Task<Dictionary<string, int?>> WorkSetsAsync(
        IReadOnlyCollection<RoutineRow> routines,
        ReportingSettingsState reportingState,
        CancellationToken cancellationToken)
    {
        var answer = routines.ToDictionary(row => Key(row.Name, row.Target), _ => (int?)null);
        async Task SetAsync(string name, Func<Task<int>> count)
        {
            var keys = answer.Keys.Where(key => key.StartsWith(name + "\0", StringComparison.Ordinal)).ToArray();
            if (keys.Length == 0) return;
            var value = await count();
            foreach (var key in keys)
            {
                answer[key] = value;
            }
        }

        await SetAsync(DiscoveryRoutineNames.Screening,
            () => context.Releases.CountAsync(row => row.IdentificationState == IdentificationState.Unexamined, cancellationToken));
        await SetAsync(DiscoveryRoutineNames.BackwardsSearch, async () =>
            await context.CatalogueVideos.CountAsync(row => !row.TitleSearchedBackwards, cancellationToken)
            + await context.CatalogueVideoPreNames.CountAsync(row => !row.SearchedBackwards, cancellationToken)
            + await context.CatalogueVideos.CountAsync(row => row.SiteReleasesDueSince != null, cancellationToken));
        await SetAsync(DiscoveryRoutineNames.Identification,
            () =>
            {
                return ReleaseIdentificationWork.Current(context, time.GetUtcNow(), includeDelayed: true).CountAsync(cancellationToken);
            });

        await SetAsync(ArrivalIdentificationRoutine.RoutineName,
            () => context.ArrivingFiles.CountAsync(row => row.State == ArrivingFileState.AwaitingIdentification && row.Reason == null, cancellationToken));
        await SetAsync(UnmatchedFilesRoutine.RoutineName,
            () => UnmatchedFilesRoutine.Due(context, time.GetUtcNow()).CountAsync(cancellationToken));
        await SetAsync(FilingRoutine.RoutineName,
            () => context.ArrivingFiles.CountAsync(row => row.State == ArrivingFileState.AwaitingFiling, cancellationToken));
        await SetAsync(CollectingRoutine.RoutineName,
            () => context.Downloads.CountAsync(row => row.State == DownloadState.Completed, cancellationToken));
        await SetAsync(TidyUpRoutine.RoutineName,
            () => context.Downloads.CountAsync(row => row.State == DownloadState.Collected && row.TidiedAt == null, cancellationToken));
        await SetAsync(LibraryVerificationRoutine.RoutineName,
            () => context.VideoFiles.CountAsync(
                file => !context.LibraryVerifications.Any(answer => answer.VideoFileId == file.Id),
                cancellationToken));
        await SetAsync(DownloadFollowingRoutine.RoutineName,
            () => context.Downloads.CountAsync(
                row => row.State == DownloadState.Outstanding
                    || row.State == DownloadState.Completed
                        && (row.Storage == null || row.Storage.Trim() == ""),
                cancellationToken));
        await SetAsync(DownloadSubmissionRoutine.RoutineName,
            () => context.Downloads.CountAsync(
                row => row.State == DownloadState.Outstanding
                    && row.SubmissionState == DownloadSubmissionState.Pending,
                cancellationToken));
        await SetAsync(DownloadRetryRoutine.RoutineName, async () =>
        {
            var retryBudget = await context.Installation
                .Select(row => row.RetryBudget)
                .SingleAsync(cancellationToken);
            return await DownloadRetryRoutine.Retryable(context, retryBudget)
                .Select(row => row.VideoId)
                .Distinct()
                .CountAsync(cancellationToken);
        });
        await SetAsync(ReportingRoutine.RoutineName,
            () => Task.FromResult(reportingState.FulfilmentBacklog + reportingState.ConfirmedAssignmentBacklog));
        await SetAsync(AutomaticDecisionRoutine.RoutineName,
            () => context.Releases.CountAsync(row => row.AutomationPending, cancellationToken));
        await SetAsync(DiscoveryRoutineNames.WantedSweep, async () =>
            (await context.WantedVideos
                .Select(row => new { row.Video!.Title, Site = row.Video.Site!.Title })
                .ToListAsync(cancellationToken))
            .Count(row => WantedSearchTitle.QueryFor(row.Title, row.Site) is not null));
        await SetAsync(CatalogueRepairRoutine.RoutineName,
            async () =>
            {
                var now = time.GetUtcNow();
                var recentSince = RecentWindow.BeginsAt(now);
                var staleBefore = now - RecentWindow.RevalidateAfter;
                var pinnedIds = cataloguePins.Pinned(context.CatalogueVideos).Select(row => row.Id);
                var state = await context.VideoChangeState.SingleOrDefaultAsync(cancellationToken);
                var baselinePending = state is not null && state.BaselineCompletedAt is null;
                var fresh = await videoChanges.FreshAsync(cancellationToken);
                var lowerBound = state?.LowerBoundAt;
                return await context.CatalogueVideos.CountAsync(row =>
                    (row.CreatedAtUtc >= recentSince || pinnedIds.Contains(row.Id))
                    && (baselinePending || fresh ? row.ChangesBaselineAt != lowerBound || row.LastReadAt == default
                        : row.LastReadAt <= staleBefore), cancellationToken);
            });
        await SetAsync(ArtworkRoutine.RoutineName, () =>
        {
            var pendingImages = ChosenImages.In(
                context,
                context.CatalogueImages.Where(image => !image.Cached && !image.FoundDead));
            return cataloguePins.Pinned(context.CatalogueVideos)
                .CountAsync(video => pendingImages.Any(image => image.VideoId == video.Id), cancellationToken);
        });


        // ADR 0064: what is owed but not yet generated. A count rather than a
        // silence, because this routine is paced by its work set and a person
        // reading the page is owed the difference between nothing to do and
        // nothing being done.
        await SetAsync(PreviewGenerationRoutine.RoutineName,
            () => context.PreviewPublications.CountAsync(
                row => row.State == PreviewPublicationState.Intended,
                cancellationToken));

        // And what is generated and not yet sent. Not the same number and not
        // the same routine: a person reading the page can see whether the
        // decode is behind or the wire is.
        await SetAsync(PreviewUploadRoutine.RoutineName,
            () => context.PreviewPublications.CountAsync(
                row => row.State == PreviewPublicationState.Ready,
                cancellationToken));
        return answer;
    }

    private static StatusRoutine DescribeRoutine(
        RoutineRow row,
        IReadOnlyList<IndexerRow> indexers,
        IReadOnlyList<RoutineRunRow> runs,
        int? workSetSize)
    {
        var indexer = row.Target is not null && Guid.TryParse(row.Target, out var id)
            ? indexers.SingleOrDefault(item => item.Id == id)
            : null;
        var last = runs.LastOrDefault();
        var lastCompleted = runs.LastOrDefault(run => run.Outcome == RunOutcome.Succeeded && run.ItemsHandled > 0);
        return new StatusRoutine(
            row.Name,
            row.Target,
            indexer is null ? Label(row.Name) : $"{Label(row.Name)} — {indexer.Name}",
            StageOf(row.Name),
            row.DueAt,
            row.LastSuccessAt,
            row.LastFailureAt,
            row.ConsecutiveFailures,
            row.ConsecutiveFailures is > 0 and < 3,
            workSetSize,
            lastCompleted?.FinishedAt,
            last?.ResultsSeen,
            last?.RowsAdded,
            row.LastRunNowAt,
            row.LastRunNowOutcome,
            row.LastRunNowDetail,
            row.RunNowPending);
    }

    private static void AddInstallationGaps(
        ICollection<StatusCondition> conditions,
        InstallationRow installation,
        PrdbGovernor governor)
    {
        if (installation.SabnzbdSkipped)
            conditions.Add(Gap("SABnzbd is not configured", "Downloads cannot start until this connection is configured.", "download", "/settings/connections/sabnzbd"));
        if (installation.IndexersSkipped)
            conditions.Add(Gap("No Indexer is configured", "Release discovery has nowhere to search.", "sync-indexers", "/settings/connections"));
        var quota = governor.Snapshot();
        var multiplier = IdleProfile.CadenceMultiplier(quota.Hourly?.Limit, quota.Monthly?.Limit, governor.WantedCadence);
        if (multiplier > 1)
            conditions.Add(Brake("prdb polling is adapted to this plan",
                $"Recurring polls run {multiplier:F1} times less often to fit the reported limits. "
                + "20% of each shared account window is reserved; background work keeps capacity for those polls.",
                "sync-prdb", "/settings/connections/prdb"));
        if (governor.RefusedWith is { } status)
            conditions.Add(Gap("prdb refused the API key", $"prdb returned {status}; unattended requests remain stopped until a key works.", "sync-prdb", "/settings/connections/prdb"));
    }

    private static void AddRecentWindowGaps(
        ICollection<StatusCondition> conditions,
        InstallationRow installation,
        RecentWindowCoverageState coverage)
    {
        if (!string.IsNullOrWhiteSpace(installation.PrdbApiKey) && !coverage.Catalogue.Complete)
        {
            conditions.Add(Gap(
                "The prdb Recent Window is incomplete",
                coverage.Catalogue.CompletedAt is null
                    ? "The first ninety-day Catalogue pass is still filling."
                    : $"The last complete ninety-day Catalogue pass finished at {coverage.Catalogue.CompletedAt:u}.",
                "sync-prdb",
                "/status"));
        }

        foreach (var indexer in coverage.Indexers.Where(indexer => indexer.Ranges?.Single(range => range.Days == 14).Fresh != true))
        {
            conditions.Add(Gap(
                $"{indexer.Name}'s 14-day minimum is incomplete",
                indexer.CompletedAt is null
                    ? "Its first 14-day minimum pass is still filling. The initial target is 30 days."
                    : $"The 14-day proof is stale; the last initial-target completion was {indexer.CompletedAt:u}.",
                "sync-indexers",
                $"/settings/connections/indexers/{indexer.Id:D}"));
        }

        if (coverage.Catalogue.Complete && coverage.CatalogueDetailsDue > 0)
        {
            conditions.Add(Gap(
                "Recent Catalogue details are still being prepared",
                $"{coverage.CatalogueDetailsDue} recent Catalogue Video(s) are due for detail revalidation.",
                "sync-prdb",
                "/status"));
        }

        if (coverage.Catalogue.Complete
            && coverage.Indexers.All(indexer => indexer.Complete)
            && coverage.IdentificationsDue > 0)
        {
            conditions.Add(Brake(
                "Recent Release Identification is still being prepared",
                $"{coverage.IdentificationsDue} recent Release(s) are due for prdb Identification.",
                "match",
                "/status"));
        }
    }

    private static void AddRoutineGaps(
        ICollection<StatusCondition> conditions,
        IReadOnlyList<RoutineRow> routines,
        IReadOnlyList<RoutineRunRow> runs,
        IReadOnlyList<IndexerRow> indexers,
        IReadOnlyDictionary<string, int?> workSets)
    {
        var indexerRoutines = routines.Where(row => row.Target is not null && Guid.TryParse(row.Target, out _)).ToArray();
        foreach (var group in indexerRoutines.GroupBy(row => row.Target!))
        {
            var indexer = indexers.SingleOrDefault(item => item.Id.ToString("D") == group.Key);
            // Switched off, its routines do nothing and never reset their count.
            if (indexer is { Enabled: false }) continue;
            var current = group.Where(IsCurrentGap).ToArray();
            var historical = group.Where(row => HadGap(row, runs)).ToArray();
            if (current.Length > 0 || historical.Length > 0)
            {
                conditions.Add(new StatusCondition(
                    StatusConditionKind.Gap,
                    current.Length > 0 ? $"{indexer?.Name ?? "Indexer"} routines are failing" : $"{indexer?.Name ?? "Indexer"} routines recovered",
                    $"Affected routines: {string.Join(", ", (current.Length > 0 ? current : historical).Select(row => Label(row.Name)).Distinct())}.",
                    "sync-indexers",
                    $"/settings/connections/indexers/{group.Key}",
                    current.Length == 0));
            }
        }

        foreach (var row in routines.Except(indexerRoutines))
        {
            // ADR 0032: an empty work set is never a Gap. The count of failures
            // stays where it was, because an empty turn is not a run.
            var current = IsCurrentGap(row) && workSets.GetValueOrDefault(Key(row.Name, row.Target)) is not 0;
            if (!current && !HadGap(row, runs)) continue;
            conditions.Add(new StatusCondition(
                StatusConditionKind.Gap,
                current ? $"{Label(row.Name)} is failing" : $"{Label(row.Name)} recovered",
                current
                    ? $"The routine has failed {row.ConsecutiveFailures} consecutive times. {runs.Where(run => run.RoutineId == row.Id && run.Outcome == RunOutcome.Failed).OrderByDescending(run => run.StartedAt).Select(run => run.Reason).FirstOrDefault()}"
                    : "A qualifying failure remains in the retained run history; the latest evidence is healthy.",
                StageOf(row.Name),
                OwnerRoute(row.Name, row.Target),
                !current));
        }
    }

    /// <summary>
    /// ADR 0064's publishing side as Status reads it: what is waiting, what is
    /// submitted, what prdb has actually shown, and whose request is behind it.
    /// </summary>
    /// <remarks>
    /// <strong>Submitted and shown are counted apart</strong>, which is the one
    /// distinction on this page worth a query of its own. ADR 0064 keeps those
    /// two words separate until a read endpoint has returned the row, because a
    /// <c>201</c> is the entry state of a moderation process and not a verdict
    /// — so a page saying <em>published</em> over a number that only means
    /// <em>accepted</em> would be the one lie this surface cannot afford.
    /// </remarks>
    private async Task<StatusPublishing> PublishingAsync(CancellationToken cancellationToken)
    {
        var counts = (await context.PreviewPublications
                .GroupBy(row => row.State)
                .Select(group => new { State = group.Key, Count = group.Count() })
                .ToListAsync(cancellationToken))
            .ToDictionary(item => item.State, item => item.Count);

        var shown = await context.PreviewPublications
            .CountAsync(
                row => row.State == PreviewPublicationState.Sent && row.PrdbImageId != null
                       && context.UserPreviews.Any(preview => preview.PrdbId == row.PrdbImageId
                                                              && preview.Shown
                                                              && !preview.Deleted),
                cancellationToken);

        var queued = await PreviewPublications.InTheUploadQueue(context).CountAsync(cancellationToken);

        var request = await context.PreviewBackfills
            .AsNoTracking()
            .Where(row => row.State == PreviewBackfillState.Running
                          || row.State == PreviewBackfillState.Paused)
            .OrderByDescending(row => row.RequestedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return new StatusPublishing(
            counts.GetValueOrDefault(PreviewPublicationState.Intended),
            counts.GetValueOrDefault(PreviewPublicationState.Ready),
            queued,
            counts.GetValueOrDefault(PreviewPublicationState.Sent),
            shown,
            counts.GetValueOrDefault(PreviewPublicationState.Uncertain),
            request?.State,
            request?.Selected ?? 0,
            request?.TakenUp ?? 0);
    }

    /// <summary>
    /// ADR 0064's Brakes on the publishing side, beside the gate the Reporting
    /// ones already raise.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Brakes rather than Gaps throughout, and the distinction is the one
    /// ADR 0018 draws: nothing here is broken. An upload nobody can account for
    /// is the tool deliberately not sending again, because the API offers no
    /// way to ask whether the first one arrived and a duplicate in a public
    /// gallery cannot be withdrawn. A full queue is the tool deliberately not
    /// generating more until the backlog drains. A paused request is somebody
    /// having said so.
    /// </para>
    /// <para>
    /// The uncertain one is the one worth the words. It is the only state in
    /// this tool that waits for a person because <em>no amount of waiting or
    /// retrying settles it</em>, so the detail says what deciding either way
    /// would cost rather than only counting rows — and it points at the page
    /// where either decision can be taken.
    /// </para>
    /// </remarks>
    private static void AddPublicationBrakes(
        ICollection<StatusCondition> conditions,
        StatusPublishing publishing)
    {
        if (publishing.Uncertain > 0)
        {
            conditions.Add(Brake(
                "Generated previews were submitted and their outcome is unknown",
                $"{publishing.Uncertain} upload(s) received no confirmation. prdb may have accepted them, "
                + "but submissions awaiting moderation cannot be checked. They are not sent again "
                + "automatically because duplicate previews cannot be retracted. Review each submission "
                + "to retry or leave it.",
                "file",
                PublicationsRoute));
        }

        if (publishing.Queued >= PreviewPublicationContract.MostWaiting)
        {
            conditions.Add(Brake(
                "The generated preview queue is full",
                $"{publishing.Queued} generated previews are waiting to be sent; the limit is "
                + $"{PreviewPublicationContract.MostWaiting}. Nothing more is generated until the backlog drains.",
                "file",
                PublicationsRoute));
        }

        if (publishing.Request == PreviewBackfillState.Paused)
        {
            conditions.Add(Brake(
                "The Library preview request is paused",
                $"{publishing.TakenUp} of about {publishing.Selected} file(s) were selected for processing. "
                + "Generation and submission are paused. Pending work is kept; resume the request to continue.",
                "file",
                PublicationsRoute));
        }
    }

    /// <summary>
    /// ADR 0009's third silent-failure count, beside those of ADR 0006 and
    /// ADR 0007: Library Entries verification could not confirm.
    /// </summary>
    /// <remarks>
    /// A Gap and not a Brake, and the distinction matters here more than
    /// anywhere: ADR 0018 reserves Brake for the tool deliberately not acting,
    /// and this is the tool unable to account for content it believes it holds.
    /// It is still not a conclusion — a library mounted somewhere else reads
    /// exactly like this — which is why the sentence says what was <em>not</em>
    /// done about it.
    /// </remarks>
    private async Task AddLibraryVerificationGapAsync(
        List<StatusCondition> conditions,
        CancellationToken cancellationToken)
    {
        var unconfirmed = await context.LibraryVerifications
            .Where(row => row.Outcome != LibraryVerification.Confirmed)
            .GroupBy(row => row.Outcome)
            .Select(group => new { Outcome = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        if (unconfirmed.Count == 0) return;

        var total = unconfirmed.Sum(item => item.Count);
        var parts = unconfirmed
            .OrderBy(item => item.Outcome)
            .Select(item => $"{item.Count} {item.Outcome.ToString().ToLowerInvariant()}");

        conditions.Add(Gap(
            $"{total} library file(s) could not be confirmed",
            $"{string.Join(", ", parts)}. Check the Library mount, paths and permissions. "
            + "The records are kept as held, so automation will not download replacements. "
            + "No files have been deleted.",
            "file",
            "/library?confirmed=no"));
    }

    private static bool IsCurrentGap(RoutineRow row) =>
        row.Name is SabnzbdRoutine.RoutineName or DownloadFollowingRoutine.RoutineName
            ? row.ConsecutiveFailures >= 1
            : row.ConsecutiveFailures >= 3;

    private static bool HadGap(RoutineRow row, IReadOnlyList<RoutineRunRow> allRuns)
    {
        var threshold = row.Name is SabnzbdRoutine.RoutineName or DownloadFollowingRoutine.RoutineName ? 1 : 3;
        var streak = 0;
        foreach (var run in allRuns.Where(run => run.RoutineId == row.Id).OrderBy(run => run.StartedAt))
        {
            streak = run.Outcome == RunOutcome.Failed ? streak + 1 : run.Outcome == RunOutcome.Succeeded ? 0 : streak;
            if (streak >= threshold) return true;
        }
        return false;
    }

    private static void AddDeferralBrakes(ICollection<StatusCondition> conditions, IEnumerable<RoutineRow> routines, DateTimeOffset now)
    {
        foreach (var row in routines.Where(row => row.DeferredUntil > now))
        {
            conditions.Add(Brake(
                $"{Label(row.Name)} is deliberately waiting",
                $"{row.LastDeferredReason} It may be due again at {row.DeferredUntil:u}.",
                StageOf(row.Name),
                OwnerRoute(row.Name, row.Target)) with
            {
                Deferral = new StatusDeferral(
                    row.LastDeferredReason ?? "The routine is waiting for a governing limit.",
                    row.DeferredUntil!.Value,
                    Label(row.Name),
                    row.Target,
                    UsesPrdb(row.Name) ? "prdb" : "Schedule"),
            });
        }
    }

    private static void AddIndexerBudgetBrakes(
        ICollection<StatusCondition> conditions,
        IEnumerable<IndexerRow> indexers,
        IEnumerable<IndexerWalkStateRow> states,
        DateTimeOffset now)
    {
        foreach (var indexer in indexers.Where(row => row.Enabled))
        {
            var state = states.SingleOrDefault(row => row.IndexerId == indexer.Id);
            var spent = state is not null && state.QueryDay.UtcDateTime.Date == now.UtcDateTime.Date
                ? state.QueriesSpentToday : 0;
            if (spent >= indexer.DailyQueryBudget)
            {
                conditions.Add(Brake(
                    $"{indexer.Name}'s daily query budget is spent",
                    $"{spent} of {indexer.DailyQueryBudget} queries have been used today. Searching resumes on the next UTC day.",
                    "sync-indexers",
                    $"/settings/connections/indexers/{indexer.Id:D}"));
            }
        }
    }

    private static void AddReportingBrakes(
        ICollection<StatusCondition> conditions,
        ReportingSettingsState state,
        StatusPublishing publishing)
    {
        if (!state.ReportFulfilments && state.FulfilmentBacklog > 0)
            conditions.Add(Brake("Fulfilment reporting is off", $"{state.FulfilmentBacklog} Fulfilment updates are waiting for reporting to be enabled.", "file", "/settings/reporting"));
        if (!state.ReportConfirmedAssignments && state.ConfirmedAssignmentBacklog > 0)
            conditions.Add(Brake("Confirmed-assignment reporting is off", $"{state.ConfirmedAssignmentBacklog} Confirmed Assignments are waiting for reporting to be enabled.", "file", "/settings/reporting"));

        // ADR 0064's gate, and the only Brake here that is raised while a
        // channel is switched *on*: the switch says yes and the explanation has
        // not happened, so nothing is generated and nothing is uploaded until
        // somebody has read what would leave.
        if (state.PublishGeneratedPreviews && !state.PreviewPublicationExplained)
            conditions.Add(Brake(
                "Preview publishing needs confirmation",
                "Publishing is enabled but not yet confirmed. Review what is sent and save Reporting settings "
                + "to start generating and submitting previews.",
                "file",
                "/settings/reporting"));

        // The other way round, and the one that needs the count beside it:
        // ADR 0064 has switching off stop generation and unsent uploads without
        // dropping what is already made, so the rows wait until it is switched
        // on again.
        if (!state.PublishGeneratedPreviews && publishing.Waiting + publishing.Ready > 0)
            conditions.Add(Brake(
                "Preview publication is off",
                $"{publishing.Waiting + publishing.Ready} preview(s) are waiting for generation or submission. "
                + "Enable publishing to continue pending work. What was already accepted stays at prdb.",
                "file",
                "/settings/reporting"));
    }

    private static void AddGateBrakes(
        ICollection<StatusCondition> conditions,
        IReadOnlyList<StatusGateTally> tallies,
        IReadOnlyList<GateAdmissionRow> admissions)
    {
        foreach (var gate in tallies)
        {
            var allowed = admissions.Where(row => row.Gate == gate.Gate).Select(row => row.Confidence.ToString()).ToHashSet();
            var admitted = gate.Outcomes.Where(item => allowed.Contains(item.Name)).Sum(item => item.Count);
            if (gate.Total > 0 && admitted == 0)
            {
                conditions.Add(Brake(
                    $"No identification passed the {gate.Gate} setting",
                    $"None of the {gate.Total} identification results from the last seven days met this setting. Review the accepted results in Identification settings.",
                    gate.Gate == BeforeDownloadGate.Name ? "decide" : "file",
                    "/settings/identification"));
            }
        }
    }

    private static void AddAutomationBrakes(
        ICollection<StatusCondition> conditions,
        IReadOnlyList<StatusAutomaticDecision> decisions)
    {
        foreach (var decision in decisions.Where(item => item.Reason is not AutomationDecisionReason.NotWanted
                     and not AutomationDecisionReason.DownloadInFlight))
        {
            var (title, detail, route) = decision.Reason switch
            {
                AutomationDecisionReason.CollectionPreparation => ("Collection preparation holds automatic Downloads", "Finish the inventory, preview decisions and approved import.", "/settings/library/collection"),
                AutomationDecisionReason.WantedBaseline => ("The initial Wanted selection is not ready", "Complete collection preparation and wait for the account's Wanted baseline and metadata.", "/wanted"),
                AutomationDecisionReason.OutsideRecentWanted => ("Videos are outside the supplied Wanted permission", "Older, unknown-date, future or unselected backlog stays manually actionable. The frozen initial selection is never refilled.", "/wanted"),
                AutomationDecisionReason.VideoUnavailable => ("Unavailable Catalogue Videos held automatic Downloads", "prdb deleted or no longer returns these Videos. Held files and historic identities are retained.", "/library"),
                AutomationDecisionReason.SiteIgnored => ("Ignored Sites held automatic Downloads", "Unignore the Site to allow new Favourite or Wanted intent. Existing files and manual Downloads are kept.", "/sites?scope=ignored"),
                AutomationDecisionReason.ConfidenceGate => ("The BeforeDownload Gate held Releases", "Change the fixed named confidence set to reconsider them.", "/settings/identification"),
                AutomationDecisionReason.Size => ("Automation Rule size bounds held Releases", "No enabled rule accepting the Indexer also accepted the Release size.", "/settings/automation"),
                AutomationDecisionReason.IndexerNotAllowed => ("No enabled Automation Rule allowed an Indexer", "Enable or change a rule to permit Releases from that Indexer.", "/settings/automation"),
                AutomationDecisionReason.HeldVideo => ("Held Videos were not automatically upgraded", "The first release never downloads another Quality for a Video the Library already holds.", "/library"),
                AutomationDecisionReason.OpenReviewQueue => ("Open Review Queue entries held Videos", "Resolve the waiting file for each Video before automation continues.", "/review-queue"),
                AutomationDecisionReason.AutomaticDownloadCap => ("The unfinished automatic Download cap was reached", "Work remains in the Decide work set and resumes as automatic Downloads finish.", "/settings/automation"),
                AutomationDecisionReason.RetryBudgetSpent => ("Retry Budgets held automatic Downloads", "Reset one Video's local Download history from its Release view to reconsider it.", "/wanted"),
                AutomationDecisionReason.NoReleasesLeft => ("No eligible Releases were left", "Every ranked Release was unavailable, excluded or already consumed.", "/wanted"),
                _ => (decision.Reason.ToString(), "Automation deliberately did not start a Download.", "/settings/automation"),
            };
            conditions.Add(Brake(title, $"{decision.Count} Release(s). {detail}", "decide", route));
        }
    }

    private async Task AddDownloadBrakesAsync(
        ICollection<StatusCondition> conditions,
        IReadOnlyList<ReviewCount> review,
        int retryBudget,
        CancellationToken cancellationToken)
    {
        var spent = await context.Downloads.GroupBy(row => row.VideoId)
            .Where(group => group.Count() >= retryBudget && group.All(row => row.State == DownloadState.Failed))
            .Select(group => new { VideoId = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        foreach (var group in spent)
        {
            conditions.Add(Brake(
                "A Video's retry budget is spent",
                $"{group.Count} of {retryBudget} Download attempts have been recorded. A person must choose what happens next.",
                "download",
                $"/releases?video={group.VideoId:D}&from=/status"));
        }

        foreach (var group in review)
        {
            conditions.Add(Brake(
                "An arriving Download needs a decision",
                $"{group.Count} file(s) are held in the Review Queue; automation is deliberately stopped for them.",
                "decide",
                $"/review-queue?download={group.DownloadId:D}"));
        }
    }

    private async Task<IReadOnlyList<StatusGateTally>> GateTalliesAsync(
        DateTimeOffset since,
        IReadOnlyList<GateAdmissionRow> admissions,
        CancellationToken cancellationToken)
    {
        var observed = await context.IdentificationOutcomes.Where(row => row.At >= since)
            .GroupBy(row => new { row.Gate, row.Outcome })
            .Select(group => new { group.Key.Gate, group.Key.Outcome, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var names = Enum.GetNames<IdentificationConfidence>().Concat(["SiteOnly", "Unknown"]).Distinct().ToArray();
        return new[] { BeforeDownloadGate.Name, AfterDownloadGate.Name }.Select(gate =>
        {
            var rows = observed.Where(row => row.Gate == gate).ToArray();
            var allowed = admissions.Where(row => row.Gate == gate)
                .Select(row => row.Confidence.ToString())
                .ToHashSet(StringComparer.Ordinal);
            return new StatusGateTally(gate, rows.Sum(row => row.Count),
                names.Select(name => new StatusNamedCount(name, rows.Where(row => row.Outcome == name).Sum(row => row.Count), allowed.Contains(name))).ToArray());
        }).ToArray();
    }

    private static StatusStage BuildStage(
        string id,
        IReadOnlyList<StatusRoutine> routines,
        IReadOnlyList<StatusCondition> conditions,
        IReadOnlyList<IndexerRow> indexers,
        IReadOnlyList<IndexerWalkStateRow> walkStates,
        IReadOnlyList<StatusGateTally> gateTallies,
        IReadOnlyList<StatusNamedCount> notDownloaded,
        OutstandingDownload? oldestOutstanding,
        IReadOnlyList<ReviewCount> review,
        int withoutMatch,
        ArrivingFileRow? filing,
        InstallationRow installation,
        IReadOnlyList<AutomationRuleRow> automationRules,
        IReadOnlyList<StatusAutomaticDecision> automaticDecisions,
        AutopilotState autopilot,
        RecentWindowCoverageState recentWindow,
        PrdbGovernor governor,
        StatusPublishing publishing,
        IReadOnlyDictionary<Guid, IndexerBudgetPlan> indexerBudgets,
        DateTimeOffset now)
    {
        var facts = new List<StatusFact>();
        if (id == "sync-prdb")
        {
            var quota = governor.Snapshot();
            var costs = governor.Costs.Snapshot();
            facts.Add(new("prdb connection", string.IsNullOrWhiteSpace(installation.PrdbApiKey) ? "Not configured" : governor.RefusedWith is null ? "Configured" : $"Refused with {governor.RefusedWith}", "/settings/connections/prdb"));
            facts.Add(new("prdb subscription", governor.Subscriptions is { } subscriptions
                ? $"{subscriptions}; observed {governor.IdentityReadAt:u}"
                : "Waiting for the scheduled account check; limits are read independently", null));
            facts.Add(new("Automatic budget", "20% of both account windows is reserved. Limits come from prdb; no manual quota setting is needed.", null));
            var multiplier = IdleProfile.CadenceMultiplier(quota.Hourly?.Limit, quota.Monthly?.Limit, governor.WantedCadence);
            facts.Add(new("Recurring polling", $"{multiplier:F1}× the ordinary intervals; approximately {IdleProfile.ScheduledRequestsPerWindowFor(governor.WantedCadence) / multiplier:F0} requests per 31 days including preview interest and account checks", null));
            facts.Add(new("Wanted polling", $"Target {governor.WantedCadence.TotalMinutes:0} minutes for this package; budget-adapted interval {governor.WantedCadence.TotalMinutes * multiplier:0.#} minutes", null));
            facts.Add(new("Hourly account budget", QuotaText(quota.Hourly, quota), null));
            facts.Add(new("Rolling monthly account budget", QuotaText(quota.Monthly, quota), null));
            var admission = governor.Ask(PrdbWork.ReleaseIdentification);
            facts.Add(new("Background capacity", admission.Sends ? "Admitted within shared pacing" : admission.Reason ?? "Waiting", null));
            if (quota.RetryAfterUntil is { } until && until > now)
                facts.Add(new("prdb requested wait", $"No unattended request before {until:u}", null));
            else if (quota.BackgroundDueAt is { } next)
                facts.Add(new("Next background admission", $"No earlier than {next:u}; shared account use can delay it", null));
            facts.Add(new("Measured HTTP costs", $"Since {costs.Since:u}: {costs.Requests.Sum(row => row.Requests)} requests "
                + $"({costs.Requests.Where(row => row.Work == PrdbWork.BudgetReading).Sum(row => row.Requests)} unmetered budget reads), "
                + $"{costs.Requests.Sum(row => row.PayloadBytes)} response bytes, {costs.Requests.Sum(row => row.ElapsedMilliseconds) / 1000:F1}s HTTP time", null));
            foreach (var cost in costs.Requests.OrderBy(row => row.Work).ThenBy(row => row.Endpoint).ThenBy(row => row.StatusClass))
                facts.Add(new($"{cost.Work}: {cost.Endpoint} ({cost.StatusClass})", $"{cost.Requests} requests, "
                    + $"{cost.PayloadBytes} bytes, {cost.ElapsedMilliseconds / 1000:F1}s", null));

            // ADR 0064's channel, in the two sentences a person reading this
            // page is owed about it. The first is what is still owed and what
            // is in the queue; the second keeps *submitted* and *published*
            // apart, because prdb's 201 is a moderation process starting and
            // never a verdict.
            facts.Add(new(
                "Generated previews",
                publishing.Waiting == 0 && publishing.Ready == 0 && publishing.Submitted == 0
                    ? "No previews pending or submitted"
                    : $"{publishing.Waiting} waiting for generation, {publishing.Ready} waiting for submission",
                PublicationsRoute));

            if (publishing.Submitted > 0)
            {
                facts.Add(new(
                    "Submitted to prdb",
                    $"{publishing.Submitted} accepted, of which {publishing.Shown} "
                        + $"{(publishing.Shown == 1 ? "is" : "are")} publicly shown; the rest are "
                        + "waiting for moderation",
                    PublicationsRoute));
            }

            if (publishing.Request is { } request)
            {
                facts.Add(new(
                    "Library preview request",
                    $"{request}: {publishing.TakenUp} of about {publishing.Selected} file(s) taken up",
                    PublicationsRoute));
            }

            if (recentWindow.Catalogue.BaselinePhase is { } phase)
                facts.Add(new("Catalogue baseline", $"{phase}; {recentWindow.Catalogue.BaselineDocuments} full document(s) "
                    + $"in {recentWindow.Catalogue.BaselinePages} baseline request(s); Catalogue scope remains 90 days", "/status"));
            facts.Add(new(
                $"Recent Window ({recentWindow.Days} days)",
                recentWindow.Catalogue.CompletedAt is null
                    ? "Initial Catalogue fill in progress"
                    : $"Catalogue last proved complete at {recentWindow.Catalogue.CompletedAt:u}; "
                        + $"{recentWindow.CatalogueDetailsDue} detail revalidation(s) due",
                "/status"));
        }
        if (id == "sync-prdb" && recentWindow.VideoChanges is { } videoFeed)
        {
            facts.Add(new("Video change coverage",
                videoFeed.BaselineCompletedAt is null ? "Local Catalogue baseline in progress"
                    : videoFeed.CaughtUpAt is null ? "Baseline complete; change feed is catching up"
                    : $"Caught up through {videoFeed.CaughtUpAt:u}; lag {videoFeed.LagSeconds:F0} seconds; "
                        + (videoFeed.Fresh ? "details covered" : "fallback repair active"), "/status"));
        }
        if (id == "sync-indexers")
        {
            foreach (var indexer in indexers.Where(row => row.Enabled))
            {
                var state = walkStates.SingleOrDefault(row => row.IndexerId == indexer.Id);
                var spent = state is not null && state.QueryDay.UtcDateTime.Date == now.UtcDateTime.Date
                    ? state.QueriesSpentToday
                    : 0;
                facts.Add(new(indexer.Name, $"{indexer.LastVerdict} at {indexer.LastCheckedAt:u}; {spent} of {indexer.DailyQueryBudget} queries used", $"/settings/connections/indexers/{indexer.Id:D}"));
                var coverage = recentWindow.Indexers.SingleOrDefault(item => item.Id == indexer.Id);
                facts.Add(new($"{indexer.Name} coverage target", "14-day minimum; initial target 30 days; optional history up to 90 days", null));
                facts.Add(new($"{indexer.Name} head poll", coverage?.HeadLastSucceededAt is { } head ? $"Last succeeded at {head:u}" : "No successful head poll recorded", null));
                foreach (var range in coverage?.Ranges ?? [])
                    facts.Add(new($"{indexer.Name}: {range.Days} days", range.Fresh
                        ? $"Proved fresh at {range.CompletedAt:u}"
                        : $"{(range.Days == 90 ? "Optional history" : range.Days == 14 ? "Minimum not yet satisfied" : "Initial target")}; "
                            + $"{(range.PassInProgress ? "pass in progress" : "waiting for capacity")}, source offset {range.ResumeOffset}; "
                            + $"oldest observed {range.OldestProvedAt:u}; last proof {range.CompletedAt:u}", null));
                if (indexerBudgets.TryGetValue(indexer.Id, out var plan))
                    facts.Add(new($"{indexer.Name} protected demand", $"{plan.Remaining} queries remain today; "
                        + $"{plan.HeadReserve} head, {plan.MinimumReserve} minimum, {plan.SearchReserve} search reserved; "
                        + $"at least {plan.RequiredShortfall} additional queries needed to meet today's required demand", null));

            }
        }
        if (id is "decide" or "file")
        {
            var gate = gateTallies.Single(item => item.Gate == (id == "decide" ? BeforeDownloadGate.Name : AfterDownloadGate.Name));
            facts.Add(new($"{gate.Gate} outcomes (7 days)", gate.Total == 0 ? "No named outcomes were observed." : string.Join(", ", gate.Outcomes.Select(item => $"{item.Name}{(item.Admitted ? " ✓" : string.Empty)} {item.Count}")), "/settings/identification"));
        }
        if (id == "match")
        {
            facts.Add(new(
                "Recent Window Identification",
                $"{recentWindow.IdentificationsDue} Release rows, {recentWindow.IdentificationInputsDue} distinct inputs due",
                "/status"));
        }
        if (id == "match")
        {
            var costs = governor.Costs.Snapshot();
            facts.Add(new("Identification freshness", $"{costs.ValidatedInputs} inputs validated; {costs.UnchangedInputs} unchanged answers reused; "
                + $"{costs.ReidentifiedInputs} inputs identified again. Validation spends ordinary quota and never extends token expiry.", "/status"));
            facts.Add(new("Identification reuse", $"Since {costs.Since:u}: {costs.IdentifiedInputs} inputs identified, {costs.ReusedAnswers} reused answers, "
                + $"{costs.DetailFetchesAvoided} detail reads avoided", null));
            var elapsed = (now - costs.Since).TotalHours;
            facts.Add(new("Measured Identification throughput", elapsed >= 1d / 60 && costs.IdentifiedInputs >= 1000
                ? $"{costs.IdentifiedInputs / elapsed:F0} distinct inputs/hour since measurement began; shared quotas make completion time uncertain"
                : "Insufficient sample for a completion estimate; shared account quota remains uncertain", null));
            facts.Add(new("Quota waits", $"{costs.Waits.Sum(row => row.Deferrals)} deferrals; {costs.Waits.Sum(row => row.ScheduledWaitSeconds):F0}s scheduled wait (separate from processing)", null));
        }
        if (id == "decide")
        {
            facts.Add(new("Recent Wanted autopilot", autopilot.Detail, autopilot.ActionRoute));
            facts.Add(new("Frozen initial selection", $"{autopilot.InitialHeld} of {autopilot.InitialAdmitted} in Library; {autopilot.NewAdmitted} later admissions; {autopilot.Excluded} excluded recorded intents. No refill.", "/settings/automation"));
            facts.Add(new(
                "Automation Rules",
                $"{automationRules.Count(rule => rule.Enabled)} enabled, {automationRules.Count(rule => !rule.Enabled)} disabled. No enabled rule is the off state.",
                "/settings/automation"));
            facts.Add(new("Unfinished automatic Download cap", installation.AutomaticDownloadCap.ToString(), "/settings/automation"));
            facts.Add(new(
                "Current automatic non-acts",
                automaticDecisions.Count == 0
                    ? "Every current automatic decision is clear."
                    : string.Join(", ", automaticDecisions.Select(item => $"{item.Reason} {item.Count}")),
                "/settings/automation"));
            facts.Add(new(
                "Releases not downloaded (7 days)",
                notDownloaded.Count == 0
                    ? "No Release exclusion was observed."
                    : string.Join(", ", notDownloaded.Select(item => $"{item.Name} {item.Count}")),
                "/downloads"));
        }
        if (id == "download")
        {
            facts.Add(new("SABnzbd connection", installation.SabnzbdUrl is null ? "Not configured" : "Configured", "/settings/connections/sabnzbd"));
            var oldest = oldestOutstanding;
            facts.Add(new("Outstanding", oldest is null ? "No Downloads are outstanding." : $"{oldest.Count} Download(s); oldest since {oldest.Since:u}; SABnzbd last said {oldest.Status ?? "nothing yet"}.", "/downloads"));
            facts.Add(new("Retry budget", installation.RetryBudget.ToString(), null));
        }
        if (id == "file")
        {
            facts.Add(new("Review Queue", $"{review.Sum(group => group.Count)} waiting", "/review-queue"));
            if (withoutMatch > 0)
                facts.Add(new("Files without a match", $"{withoutMatch}, not counted as waiting", "/review-queue?group=NoMatch"));
            var active = filing;
            facts.Add(new(
                "Filing now",
                active is null
                    ? "No file is being moved."
                    : $"{active.IntendedPath ?? active.ArrivedName}, since {active.LastAttemptedAt:u}",
                null));
        }

        return new StatusStage(
            id,
            id switch { "sync-prdb" => "Sync (prdb)", "sync-indexers" => "Sync (Indexers)", "match" => "Match", "decide" => "Decide", "download" => "Download", _ => "File" },
            routines.Where(routine => routine.Stage == id).ToArray(),
            facts,
            conditions.Where(condition => condition.Stage == id && condition.Kind == StatusConditionKind.Gap).ToArray(),
            conditions.Where(condition => condition.Stage == id && condition.Kind == StatusConditionKind.Brake).ToArray());
    }

    private async Task<StatusUsefulAct?> LastUsefulActAsync(CancellationToken cancellationToken)
    {
        var filed = await context.OperationLogEntries
            .Where(row => row.Act == "Filed")
            .OrderByDescending(row => row.At)
            .Select(row => (DateTimeOffset?)row.At)
            .FirstOrDefaultAsync(cancellationToken);
        var downloaded = await context.Downloads.OrderByDescending(row => row.CreatedAt).Select(row => (DateTimeOffset?)row.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        var cached = await context.Releases.OrderByDescending(row => row.FirstSeenAt).Select(row => (DateTimeOffset?)row.FirstSeenAt).FirstOrDefaultAsync(cancellationToken);
        return new[] { new StatusUsefulAct("Filed a library file", filed), new StatusUsefulAct("Started a Download", downloaded), new StatusUsefulAct("Added a Release to the cache", cached) }
            .Where(item => item.At is not null).OrderByDescending(item => item.At).FirstOrDefault();
    }

    private static string QuotaText(PrdbBudget? budget, PrdbQuotaSnapshot snapshot) => budget is null
        ? "Not read yet; work awaits current account counters"
        : $"{budget.Remaining} of {budget.Limit} remaining account-wide; observed {snapshot.ObservedAt:u} "
            + $"({(snapshot.Fresh ? "fresh" : "stale")}); next oldest-slot expiry after {budget.ResetIn.TotalSeconds:F0}s from that reading, not a full reset";

    private static StatusCondition Gap(string title, string detail, string stage, string? route) => new(StatusConditionKind.Gap, title, detail, stage, route, false);
    private static StatusCondition Brake(string title, string detail, string stage, string? route) => new(StatusConditionKind.Brake, title, detail, stage, route, false);
    private static string Key(string name, string? target) => name + "\0" + target;
    private static bool UsesPrdb(string name) => name.StartsWith("prdb.", StringComparison.Ordinal) || name is DiscoveryRoutineNames.Identification or ArrivalIdentificationRoutine.RoutineName or UnmatchedFilesRoutine.RoutineName or ReportingRoutine.RoutineName;
    private static bool UsesIndexerQueryBudget(string name) => name is DiscoveryRoutineNames.Walk or DiscoveryRoutineNames.RecentWindow or DiscoveryRoutineNames.CatchUp or DiscoveryRoutineNames.WantedSweep;
    private static bool EmptyWorkSetRefusesRunNow(string name) => name is
        DiscoveryRoutineNames.Screening
        or DiscoveryRoutineNames.BackwardsSearch
        or DiscoveryRoutineNames.Identification
        or DiscoveryRoutineNames.WantedSweep
        or ArrivalIdentificationRoutine.RoutineName
        or UnmatchedFilesRoutine.RoutineName
        or FilingRoutine.RoutineName
        or CollectingRoutine.RoutineName
        or TidyUpRoutine.RoutineName
        or LibraryVerificationRoutine.RoutineName
        or DownloadFollowingRoutine.RoutineName
        or DownloadRetryRoutine.RoutineName
        or ReportingRoutine.RoutineName
        or AutomaticDecisionRoutine.RoutineName
        or CatalogueRepairRoutine.RoutineName
        or PreviewGenerationRoutine.RoutineName
        or PreviewUploadRoutine.RoutineName;

    private static string StageOf(string name) => name switch
    {
        var value when value.StartsWith("prdb.", StringComparison.Ordinal) => "sync-prdb",
        DiscoveryRoutineNames.Caps or DiscoveryRoutineNames.Walk or DiscoveryRoutineNames.RecentWindow or DiscoveryRoutineNames.CatchUp or DiscoveryRoutineNames.WantedSweep => "sync-indexers",
        DiscoveryRoutineNames.Screening or DiscoveryRoutineNames.BackwardsSearch or DiscoveryRoutineNames.Identification or ArrivalIdentificationRoutine.RoutineName or UnmatchedFilesRoutine.RoutineName => "match",
        AutomaticDecisionRoutine.RoutineName or WantedAutopilotRoutine.RoutineName => "decide",
        SabnzbdRoutine.RoutineName or DownloadFollowingRoutine.RoutineName or DownloadRetryRoutine.RoutineName or DownloadSubmissionRoutine.RoutineName => "download",
        CollectingRoutine.RoutineName or FilingRoutine.RoutineName or TidyUpRoutine.RoutineName or ReportingRoutine.RoutineName or LibraryVerificationRoutine.RoutineName or CollectionScanRoutine.RoutineName or CollectionPlanningRoutine.RoutineName or CollectionImportRoutine.RoutineName => "file",
        _ => "decide",
    };

    private static string Label(string name) => name switch
    {
        PrdbAccountRoutine.RoutineName => "prdb account and subscription",
        ActorProfileRoutine.RoutineName => "Actor profiles",
        ActorDrainRoutine.RoutineName => "Actor catalogue drain",
        RecentCatalogueRoutine.RoutineName => "Catalogue Recent Window",
        CatalogueRepairRoutine.RoutineName => "Catalogue Repair",
        PreviewPictureRoutine.RoutineName => "Preview pictures",
        ActorVideoLoadRoutine.RoutineName => "Actor Catalogue Fill",
        SiteVideoLoadRoutine.RoutineName => "Site Catalogue Fill",
        PreviewGenerationRoutine.RoutineName => "Preview generation",
        PreviewUploadRoutine.RoutineName => "Preview upload",
        DiscoveryRoutineNames.Caps => "Indexer capabilities",
        DiscoveryRoutineNames.Walk => "Indexer walk",
        DiscoveryRoutineNames.RecentWindow => "Indexer Recent Window",
        DiscoveryRoutineNames.CatchUp => "Indexer catch-up",
        DiscoveryRoutineNames.WantedSweep => "Wanted sweep",
        DiscoveryRoutineNames.Screening => "Release screening",
        DiscoveryRoutineNames.BackwardsSearch => "Backwards screening",
        DiscoveryRoutineNames.Identification => "Release identification",
        LibraryVerificationRoutine.RoutineName => "Library verification",
        DownloadSubmissionRoutine.RoutineName => "Download submission",
        AutomaticDecisionRoutine.RoutineName => "Automatic decisions",
        "prdb.videos.changes" => "Video changes",
        "prdb.user-previews.preview" => "Video user previews",
        "prdb.user-previews.library" => "Library user previews",
        "prdb.user-previews.changes" => "User preview changes",
        _ => name,
    };

    private static string? OwnerRoute(string name, string? target) => name switch
    {
        // ADR 0064's two routines before the general prdb rule below, because a
        // failing decode or a deferred upload is answered on the publishing
        // page rather than at the connection.
        PreviewGenerationRoutine.RoutineName or PreviewUploadRoutine.RoutineName => PublicationsRoute,
        var value when UsesPrdb(value) => "/settings/connections/prdb",
        DiscoveryRoutineNames.Caps or DiscoveryRoutineNames.Walk or DiscoveryRoutineNames.RecentWindow or DiscoveryRoutineNames.CatchUp or DiscoveryRoutineNames.WantedSweep when target is not null => $"/settings/connections/indexers/{target}",
        SabnzbdRoutine.RoutineName or DownloadFollowingRoutine.RoutineName or DownloadSubmissionRoutine.RoutineName or CollectingRoutine.RoutineName => "/settings/connections/sabnzbd",
        AutomaticDecisionRoutine.RoutineName or WantedAutopilotRoutine.RoutineName => "/settings/automation",
        CollectionScanRoutine.RoutineName or CollectionPlanningRoutine.RoutineName or CollectionImportRoutine.RoutineName => "/settings/library/collection",
        CollectionUndoRoutine.RoutineName => "/settings/library/collection/undo",
        NotificationRoutine.RoutineName => "/settings/notifications",
        _ => null,
    };
}

/// <summary>
/// ADR 0064's publishing side, counted once for the page that reads it twice.
/// </summary>
/// <param name="Queued">
/// Of <paramref name="Ready"/>, the ones that count towards
/// <see cref="PreviewPublicationContract.MostWaiting"/>.
/// </param>
/// <param name="Submitted">
/// Accepted by prdb, which ADR 0064 is careful is not the same as public.
/// </param>
/// <param name="Shown">
/// Of those, the ones a read endpoint has since returned — the only evidence
/// moderation let one through.
/// </param>
/// <param name="Request">
/// The state of the one Library request still running or held, or null where
/// nobody has asked for the existing Library.
/// </param>
internal sealed record StatusPublishing(
    int Waiting,
    int Ready,
    int Queued,
    int Submitted,
    int Shown,
    int Uncertain,
    PreviewBackfillState? Request,
    int Selected,
    int TakenUp);

public enum StatusConditionKind { Gap, Brake }
public sealed record StatusState(int GapCount, StatusUsefulAct? LastUsefulAct, IReadOnlyList<StatusStage> Stages, IReadOnlyList<StatusLink> Related);
public sealed record StatusUsefulAct(string Act, DateTimeOffset? At);
public sealed record StatusLink(string Label, string Route)
{
    public string Route { get; init; } = StatusRoutes.Pointing(Route)!;
}
public sealed record StatusStage(string Id, string Title, IReadOnlyList<StatusRoutine> Routines, IReadOnlyList<StatusFact> Facts, IReadOnlyList<StatusCondition> Gaps, IReadOnlyList<StatusCondition> Brakes);
public sealed record StatusFact(string Label, string Value, string? Route)
{
    public string? Route { get; init; } = StatusRoutes.Pointing(Route);
}
/// <summary>
/// Where a Gap or a Brake sends somebody, and where they come back to.
/// </summary>
/// <remarks>
/// ADR 0018 routes a condition to the setting behind it. What it did not say is
/// where the return journey ends, and the answer used to be "the settings
/// index", whatever the visit began at. A settings route carries where it was
/// followed from, and the mask's back control reads it — the convention the
/// Release route already uses for its Catalogue context.
/// </remarks>
internal static class StatusRoutes
{
    public static string? Pointing(string? route) =>
        route is not null
        && route.StartsWith("/settings", StringComparison.Ordinal)
        && !route.Contains('?', StringComparison.Ordinal)
            ? route + "?from=/status"
            : route;
}

public sealed record StatusCondition(StatusConditionKind Kind, string Title, string Detail, string Stage, string? Route, bool Cleared)
{
    /// <summary>
    /// Normalised once here rather than at eighteen call sites, so a condition
    /// added later cannot forget it.
    /// </summary>
    public string? Route { get; init; } = StatusRoutes.Pointing(Route);
    public StatusDeferral? Deferral { get; init; }
}
public sealed record StatusDeferral(string Reason, DateTimeOffset RetryAt, string Work, string? Target, string Source);
public sealed record StatusRoutine(string Name, string? Target, string Label, string Stage, DateTimeOffset DueAt, DateTimeOffset? LastSuccessAt, DateTimeOffset? LastFailureAt, int ConsecutiveFailures, bool BackingOff, int? WorkSetSize, DateTimeOffset? LastCompletedAt, int? ResultsSeen, int? RowsAdded, DateTimeOffset? LastRunNowAt, RunNowOutcome? LastRunNowOutcome, string? LastRunNowDetail, bool RunNowPending);
public sealed record StatusGateTally(string Gate, int Total, IReadOnlyList<StatusNamedCount> Outcomes);
public sealed record StatusNamedCount(string Name, int Count, bool Admitted = false);
public sealed record StatusAutomaticDecision(AutomationDecisionReason Reason, int Count);
public sealed record StatusRunNowRequest(string Name, string? Target);
