using System.Net;
using System.Text;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Connections;
using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Core.Sync;
using Prdb.Fab.Infrastructure.Acquisition;
using Prdb.Fab.Infrastructure.Connections;
using Prdb.Fab.Infrastructure.Dashboard;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.ReleaseDiscovery;
using Prdb.Fab.Infrastructure.Scheduling;
using Prdb.Fab.Infrastructure.Sync;

using Xunit;

namespace Prdb.Fab.Infrastructure.Tests.Acquisition;

public sealed class AcquisitionTests
{
    [Fact]
    public async Task The_release_discovery_schema_migrates_cleanly_to_acquisition()
    {
        await using var database = await TestDatabase.CreateAsync(migratedTo: "ReleaseDiscoveryIdentification");

        await using (var scope = database.Scope())
        {
            await scope.ServiceProvider.GetRequiredService<DatabaseMigrator>()
                .PrepareAsync(TestContext.Current.CancellationToken);
        }

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            Assert.Equal(3, (await context.Installation.SingleAsync(TestContext.Current.CancellationToken)).RetryBudget);
            Assert.Equal(0, await context.Downloads.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, await context.ReleasesNotDownloaded.CountAsync(TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task A_real_ranking_decision_remembers_exclusions_and_prunes_the_old_window()
    {
        await using var database = await TestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.Releases.AddRange(
                Release(seeded, "eligible", 1000, IdentificationConfidence.Exact),
                Release(seeded, "password", 2000, IdentificationConfidence.Exact, password: "1"),
                Release(seeded, "partial", 3000, IdentificationConfidence.Partial),
                Release(seeded, "consumed", 4000, IdentificationConfidence.Strong));
            context.ReleasesNotDownloaded.Add(new ReleaseNotDownloadedRow
            {
                At = database.Time.GetUtcNow().AddDays(-8),
                Reason = "old",
            });
            context.Downloads.Add(Download(database, seeded.VideoId, seeded.IndexerId, "consumed"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var scope = database.Scope())
        {
            var ranking = await scope.ServiceProvider.GetRequiredService<ReleaseRankings>()
                .ForVideoAsync(seeded.VideoId, observeDecision: true, TestContext.Current.CancellationToken);
            Assert.Equal("eligible", Assert.Single(ranking!.Ranked).DerivedReleaseId);
            Assert.Equal(
                [ReleaseExclusion.PasswordProtected, ReleaseExclusion.ConfidenceNotAllowed, ReleaseExclusion.Consumed],
                ranking.Excluded.OrderBy(item => item.Id).Select(item => item.Exclusion));
        }

        await using (var scope = database.Scope())
        {
            var reasons = await scope.ServiceProvider.GetRequiredService<FabDbContext>()
                .ReleasesNotDownloaded.OrderBy(row => row.Reason)
                .Select(row => row.Reason)
                .ToArrayAsync(TestContext.Current.CancellationToken);
            Assert.Equal(["ConfidenceNotAllowed", "Consumed", "PasswordProtected"], reasons);
        }
    }

    [Fact]
    public async Task Download_readiness_uses_the_same_release_ranking_and_retry_budget_as_submission()
    {
        await using var database = await TestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.Releases.AddRange(
                Release(seeded, "eligible", 1000, IdentificationConfidence.Exact),
                Release(seeded, "password", 2000, IdentificationConfidence.Exact, password: "1"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var scope = database.Scope())
        {
            var ready = await scope.ServiceProvider.GetRequiredService<ReleaseRankings>()
                .ReadyVideosAsync([seeded.VideoId], TestContext.Current.CancellationToken);
            Assert.Contains(seeded.VideoId, ready.Keys);
        }

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.Downloads.AddRange(Enumerable.Range(1, 3).Select(number =>
                Download(database, seeded.VideoId, seeded.IndexerId, $"spent-{number}")));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var scope = database.Scope())
        {
            var ready = await scope.ServiceProvider.GetRequiredService<ReleaseRankings>()
                .ReadyVideosAsync([seeded.VideoId], TestContext.Current.CancellationToken);
            Assert.DoesNotContain(seeded.VideoId, ready.Keys);
        }
    }

    [Theory]
    [InlineData(IdentificationConfidence.Exact, null, "https://indexer.invalid/nzb", false, true)]
    [InlineData(IdentificationConfidence.Strong, "0", "https://indexer.invalid/nzb", false, true)]
    [InlineData(IdentificationConfidence.Probable, null, "https://indexer.invalid/nzb", false, true)]
    [InlineData(IdentificationConfidence.Ambiguous, null, "https://indexer.invalid/nzb", false, false)]
    [InlineData(null, null, "https://indexer.invalid/nzb", false, false)]
    [InlineData(IdentificationConfidence.Exact, "1", "https://indexer.invalid/nzb", false, false)]
    [InlineData(IdentificationConfidence.Exact, "", "https://indexer.invalid/nzb", false, false)]
    [InlineData(IdentificationConfidence.Exact, null, "", false, false)]
    [InlineData(IdentificationConfidence.Exact, null, "\t\r\n\u2003", false, false)]
    [InlineData(IdentificationConfidence.Exact, null, "https://indexer.invalid/nzb", true, false)]
    public async Task Card_readiness_preserves_every_ranking_exclusion(
        IdentificationConfidence? confidence, string? password, string url, bool consumed, bool expected)
    {
        await using var database = await TestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var release = Release(seeded, "candidate", 1000, confidence ?? IdentificationConfidence.Exact, password);
            release.Confidence = confidence;
            release.DownloadUrl = url;
            context.Releases.Add(release);
            if (consumed) context.Downloads.Add(Download(database, seeded.VideoId, seeded.IndexerId, "candidate"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var rankings = reading.ServiceProvider.GetRequiredService<ReleaseRankings>();
        var ready = await rankings.ReadyVideosAsync([seeded.VideoId, Guid.NewGuid()], TestContext.Current.CancellationToken);
        var full = await rankings.ForVideoAsync(seeded.VideoId, false, TestContext.Current.CancellationToken);
        Assert.Equal(expected, ready.ContainsKey(seeded.VideoId));
        Assert.Equal(expected ? 1 : 0, ready.Count);
        Assert.Equal(expected, full!.Ranked.Count > 0);
    }

    [Fact]
    public async Task A_card_names_the_best_quality_still_available_whatever_the_preferred_ceiling()
    {
        await using var database = await TestDatabase.CreateAsync(also: services => services.AddScoped<FeedCursors>().AddScoped<CatalogueBrowse>());
        var seeded = await SeedAsync(database);
        var token = TestContext.Current.CancellationToken;

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            (await context.Installation.SingleAsync(token)).PreferredDownloadQuality = PreferredDownloadQuality.P720;
            context.Releases.AddRange(
                Release(seeded, "video.480p", 1000, IdentificationConfidence.Exact),
                Release(seeded, "video.1080p", 2000, IdentificationConfidence.Probable),
                Release(seeded, "unlabelled", 9000, IdentificationConfidence.Exact),
                Release(seeded, "video.2160p.locked", 8000, IdentificationConfidence.Exact, password: "1"),
                Release(seeded, "video.2160p.partial", 8000, IdentificationConfidence.Partial));
            await context.SaveChangesAsync(token);
        }

        // Each Release that is fetched is consumed, so the next best is named
        // on the same poll that refreshes the other marks.
        await ExpectAsync("1080p");
        await ConsumeAsync("video.1080p");
        await ExpectAsync("480p");
        await ConsumeAsync("video.480p");
        await ExpectAsync(null, ready: true);
        await ConsumeAsync("unlabelled");
        await ExpectAsync(null, ready: false);

        async Task ConsumeAsync(string identity)
        {
            await using var scope = database.Scope();
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.Downloads.Add(Download(database, seeded.VideoId, seeded.IndexerId, identity));
            await context.SaveChangesAsync(token);
        }

        async Task ExpectAsync(string? expected, bool ready = true)
        {
            await using var scope = database.Scope();
            var browse = scope.ServiceProvider.GetRequiredService<CatalogueBrowse>();
            var refreshed = Assert.Single(await browse.ActivityAsync([seeded.VideoId], token));
            Assert.Equal(expected, refreshed.BestAvailableQuality);
            Assert.Equal(ready, refreshed.DownloadReady);
            Assert.Equal(ready ? VideoAvailability.Ready : VideoAvailability.ReleasesNeedInspection, refreshed.Availability);
            var card = Assert.Single((await browse.WhatsNewAsync(1, token)).Videos);
            Assert.Equal(expected, card.BestAvailableQuality);
            Assert.Equal(refreshed.DownloadReady, card.DownloadReady);
            Assert.Equal(refreshed.Availability, card.Availability);
        }
    }

    [Fact]
    public async Task A_spent_budget_and_no_releases_left_are_distinct_plans()
    {
        await using var database = await TestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);
        long releaseId;

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var release = Release(seeded, "chosen", 1000, IdentificationConfidence.Exact);
            context.Releases.Add(release);
            context.Downloads.AddRange(Enumerable.Range(1, 3).Select(number =>
                Download(database, seeded.VideoId, seeded.IndexerId, $"spent-{number}")));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            releaseId = release.Id;
        }

        await using (var scope = database.Scope())
        {
            var preview = await scope.ServiceProvider.GetRequiredService<PersonDownloads>()
                .PreviewAsync(seeded.VideoId, releaseId, TestContext.Current.CancellationToken);
            Assert.Equal(DownloadPlanOutcome.RetryBudgetSpent, preview!.Outcome);
        }

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            await context.Downloads.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
            context.Downloads.Add(Download(database, seeded.VideoId, seeded.IndexerId, "chosen"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var scope = database.Scope())
        {
            var preview = await scope.ServiceProvider.GetRequiredService<PersonDownloads>()
                .PreviewAsync(seeded.VideoId, releaseId, TestContext.Current.CancellationToken);
            Assert.Equal(DownloadPlanOutcome.NoReleasesLeft, preview!.Outcome);
        }
    }

    [Fact]
    public async Task The_live_sabnzbd_routine_has_a_row_and_records_what_the_check_saw()
    {
        var sabnzbd = new CategoriesHandler();
        await using var database = await TestDatabase.CreateAsync(also: services =>
            services.AddHttpClient(FabTransports.Sabnzbd).ConfigurePrimaryHttpMessageHandler(() => sabnzbd));

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            await context.Installation.ExecuteUpdateAsync(
                update => update
                    .SetProperty(row => row.SabnzbdUrl, "http://sabnzbd.invalid")
                    .SetProperty(row => row.SabnzbdApiKey, "fixture"),
                TestContext.Current.CancellationToken);
            await scope.ServiceProvider.GetRequiredService<RoutineRegistrar>()
                .EnsureRowsExistAsync(TestContext.Current.CancellationToken);
            await scope.ServiceProvider.GetRequiredService<RoutineRunner>()
                .TurnAsync(Lane.Live, TestContext.Current.CancellationToken);
        }

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var row = await context.Routines.SingleAsync(
                routine => routine.Name == SabnzbdRoutine.RoutineName,
                TestContext.Current.CancellationToken);
            var run = await context.RoutineRuns.SingleAsync(
                item => item.RoutineId == row.Id,
                TestContext.Current.CancellationToken);
            Assert.Equal(Lane.Live, row.Lane);
            Assert.Equal(RunOutcome.Succeeded, run.Outcome);
            Assert.Equal(2, run.ResultsSeen);
            Assert.Equal(0, run.RowsAdded);
            Assert.Equal(["get_cats"], sabnzbd.Modes);
            Assert.True(await context.Routines.AnyAsync(
                routine => routine.Name == DownloadFollowingRoutine.RoutineName
                    && routine.Lane == Lane.Live,
                TestContext.Current.CancellationToken));
        }
    }

    [Theory]
    [InlineData(DownloadState.Outstanding)]
    [InlineData(DownloadState.Completed)]
    public async Task The_five_minute_reachability_check_is_idle_while_following_is_active(DownloadState state)
    {
        var sabnzbd = new CategoriesHandler();
        await using var database = await TestDatabase.CreateAsync(also: services =>
            services.AddHttpClient(FabTransports.Sabnzbd).ConfigurePrimaryHttpMessageHandler(() => sabnzbd));
        var seeded = await SeedAsync(database);

        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        await context.Installation.ExecuteUpdateAsync(update => update
            .SetProperty(row => row.SabnzbdUrl, "http://sabnzbd.invalid")
            .SetProperty(row => row.SabnzbdApiKey, "fixture"), TestContext.Current.CancellationToken);
        var active = Download(database, seeded.VideoId, seeded.IndexerId, "active", "nzo-active");
        active.State = state;
        context.Downloads.Add(active);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await scope.ServiceProvider.GetRequiredService<SabnzbdRoutine>()
            .RunAsync(null, TestContext.Current.CancellationToken);

        Assert.Null(result.Outcome);
        Assert.Empty(sabnzbd.Modes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task Following_recovers_a_completed_downloads_missing_storage_without_reopening_it(string? storage)
    {
        var sabnzbd = new FollowingHandler
        {
            History = """
                {"history":{"slots":[
                  {"nzo_id":"complete","name":"Complete","status":"Completed","storage":"/remote/Complete"}
                ]}}
                """,
        };
        await using var database = await FollowingDatabaseAsync(sabnzbd);
        var seeded = await SeedAsync(database);
        Guid id;
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var row = Download(database, seeded.VideoId, seeded.IndexerId, "Complete", "complete");
            row.State = DownloadState.Completed;
            row.Storage = storage;
            id = row.Id;
            context.Downloads.Add(row);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var scope = database.Scope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<DownloadFollowingRoutine>()
                .RunAsync(null, TestContext.Current.CancellationToken);
            Assert.Equal(1, result.ItemsHandled);
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var row = await context.Downloads.SingleAsync(item => item.Id == id, TestContext.Current.CancellationToken);
            Assert.Equal(DownloadState.Completed, row.State);
            Assert.Null(row.Cause);
            Assert.Equal("/remote/Complete", row.Storage);
            Assert.Equal(0, row.ConsecutiveAbsences);
        }

        sabnzbd.Modes.Clear();
        await using var resumed = database.Scope();
        await resumed.ServiceProvider.GetRequiredService<DownloadFollowingRoutine>()
            .RunAsync(null, TestContext.Current.CancellationToken);
        Assert.Empty(sabnzbd.Modes);
    }

    [Theory]
    [InlineData(false, "{\"history\":{\"slots\":[]}}")]
    [InlineData(false, "{\"history\":{\"slots\":[{\"nzo_id\":\"complete\",\"name\":\"Complete\",\"status\":\"Failed\",\"storage\":\"/remote/Complete\"}]}}")]
    [InlineData(true, "")]
    public async Task Missing_or_failed_history_does_not_undo_a_completed_download(bool throws, string history)
    {
        var sabnzbd = new FollowingHandler { History = history, HistoryThrows = throws };
        await using var database = await FollowingDatabaseAsync(sabnzbd);
        var seeded = await SeedAsync(database);
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var row = Download(database, seeded.VideoId, seeded.IndexerId, "Complete", "complete");
        row.State = DownloadState.Completed;
        context.Downloads.Add(row);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        for (var attempt = 0; attempt < DownloadFollowing.AbsencesBeforeVanished + 1; attempt++)
        {
            await scope.ServiceProvider.GetRequiredService<DownloadFollowingRoutine>()
                .RunAsync(null, TestContext.Current.CancellationToken);
        }

        await context.Entry(row).ReloadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(DownloadState.Completed, row.State);
        Assert.Null(row.Cause);
        Assert.Null(row.Storage);
        Assert.Equal(0, row.ConsecutiveAbsences);
        Assert.Single(await context.Downloads.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Cards_dashboard_and_downloads_use_only_recent_valid_queue_values_for_the_observed_download()
    {
        var sabnzbd = new FollowingHandler();
        await using var database = await FollowingDatabaseAsync(sabnzbd);
        var seeded = await SeedAsync(database);
        var token = TestContext.Current.CancellationToken;
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var download = Download(database, seeded.VideoId, seeded.IndexerId, "Observed", "observed");
        context.Downloads.Add(download);
        await context.SaveChangesAsync(token);
        var routine = scope.ServiceProvider.GetRequiredService<DownloadFollowingRoutine>();
        async Task<VideoActivity> CardAsync()
        {
            await using var read = database.Scope();
            return Assert.Single(await read.ServiceProvider.GetRequiredService<CatalogueBrowse>()
                .ActivityAsync([seeded.VideoId], token));
        }

        async Task CheckProgressAsync(int? expected, bool completed = false)
        {
            await using var read = database.Scope();
            var services = read.ServiceProvider;
            var dashboard = ActivatorUtilities.CreateInstance<DashboardOverview>(services);
            var overview = await dashboard.ReadAsync(token);
            var downloads = await services.GetRequiredService<DownloadBrowse>().ReadAsync(null, null, 1, token);
            if (completed) Assert.Empty(overview.ActiveDownloads);
            else Assert.Equal(expected, Assert.Single(overview.ActiveDownloads).DownloadPercent);
            var listed = Assert.Single(downloads.Downloads);
            Assert.Equal(seeded.LocalVideoId, listed.ArtworkId);
            Assert.Equal(expected, listed.DownloadPercent);
        }

        foreach (var (value, expected) in new (string, int?)[]
        {
            ("\"0\"", 0), ("43.9", 43), ("100", 100), ("101", null), ("-1", null),
            ("\"unknown\"", null), ("null", null), ("{}", null), ("\"61\"", 61),
        })
        {
            sabnzbd.Queue = $$$"""
                {"queue":{"paused":false,"slots":[
                    {"nzo_id":"observed","filename":"Observed","status":"Downloading","percentage":{{{value}}}}
                ]}}
                """;
            await routine.RunAsync(null, token);
            var card = await CardAsync();
            Assert.Equal(download.Id, card.ActiveDownloadId);
            Assert.Equal(expected, card.DownloadPercent);
            await CheckProgressAsync(expected);
        }
        Assert.All(sabnzbd.Modes, mode => Assert.Equal("queue", mode));
        database.Time.Advance(TimeSpan.FromSeconds(31));
        Assert.Null((await CardAsync()).DownloadPercent);
        await CheckProgressAsync(null);
        await routine.RunAsync(null, token);
        Assert.Equal(61, (await CardAsync()).DownloadPercent);

        sabnzbd.Queue = """{"queue":{"paused":true,"slots":[]}}""";
        await routine.RunAsync(null, token);
        Assert.Null((await CardAsync()).DownloadPercent);
        sabnzbd.Queue = """{"queue":{"paused":false,"slots":[]}}""";
        sabnzbd.History = """{"history":{"slots":[{"nzo_id":"observed","status":"Completed","percentage":100}]}}""";
        await routine.RunAsync(null, token);
        var processing = await CardAsync();
        Assert.Equal(DownloadState.Completed, processing.ActiveDownloadState);
        Assert.Null(processing.DownloadPercent);
        await CheckProgressAsync(null, completed: true);
    }

    [Fact]
    public async Task Following_reads_queue_then_only_missing_history_and_applies_machine_states()
    {
        var sabnzbd = new FollowingHandler
        {
            Queue = """
                {"queue":{"paused":false,"slots":[
                  {"nzo_id":"unusable","filename":"Encrypted","status":"Paused","labels":["ENCRYPTED"]}
                ]}}
                """,
            History = """
                {"history":{"slots":[
                  {"nzo_id":"complete","name":"Complete","status":"Completed","fail_message":"","stage_log":[],"storage":"/remote/Complete"},
                  {"nzo_id":"failed","name":"Failed","status":"Failed","fail_message":"translated words","stage_log":[{"name":"Unpack","actions":["bad"]}]}
                ]}}
                """,
        };
        await using var database = await FollowingDatabaseAsync(sabnzbd);
        var seeded = await SeedAsync(database);

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.Downloads.AddRange(
                Download(database, seeded.VideoId, seeded.IndexerId, "Encrypted", "unusable"),
                Download(database, seeded.VideoId, seeded.IndexerId, "Complete", "complete"),
                Download(database, seeded.VideoId, seeded.IndexerId, "Failed", "failed"),
                Download(database, seeded.VideoId, seeded.IndexerId, "Gone", "gone"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);

            var observed = await scope.ServiceProvider.GetRequiredService<SabnzbdGateway>()
                .ObserveAsync(
                    "http://sabnzbd.invalid",
                    "fixture",
                    ["unusable", "complete", "failed", "gone"],
                    recoverSubmittedNames: false,
                    TestContext.Current.CancellationToken);
            Assert.Equal(SabnzbdConnectionOutcome.Saved, observed.Outcome);
            var observedQueue = Assert.Single(observed.Queue);
            Assert.Equal("unusable", observedQueue.NzoId);
            Assert.Equal("Paused", observedQueue.Status);
            Assert.Equal(["ENCRYPTED"], observedQueue.Labels);
            Assert.Equal(2, observed.History.Count);
            sabnzbd.Modes.Clear();

            var result = await scope.ServiceProvider.GetRequiredService<DownloadFollowingRoutine>()
                .RunAsync(null, TestContext.Current.CancellationToken);
            Assert.Equal(RunOutcome.Succeeded, result.Outcome);
        }

        await using (var scope = database.Scope())
        {
            var rows = await scope.ServiceProvider.GetRequiredService<FabDbContext>().Downloads
                .OrderBy(row => row.SubmittedName)
                .ToListAsync(TestContext.Current.CancellationToken);
            var unusable = rows.Single(row => row.SubmittedName == "Encrypted");
            Assert.True(
                unusable.Cause == DownloadCause.Unusable,
                $"state={unusable.State}; cause={unusable.Cause}; nzo={unusable.NzoId}; status={unusable.LastSabnzbdStatus}; absences={unusable.ConsecutiveAbsences}");
            var complete = rows.Single(row => row.SubmittedName == "Complete");
            Assert.Equal(DownloadState.Completed, complete.State);
            Assert.Equal("/remote/Complete", complete.Storage);
            var failed = rows.Single(row => row.SubmittedName == "Failed");
            Assert.Equal(DownloadCause.Failed, failed.Cause);
            Assert.Equal("translated words", failed.FailMessage);
            Assert.Contains("Unpack", failed.StageLog);
            Assert.Equal(1, rows.Single(row => row.SubmittedName == "Gone").ConsecutiveAbsences);
        }

        Assert.Equal(["queue", "history"], sabnzbd.Modes);
        Assert.Contains("unusable", sabnzbd.LastQueueIds);
        Assert.DoesNotContain("unusable", sabnzbd.LastHistoryIds);
        Assert.Contains("complete", sabnzbd.LastHistoryIds);
    }

    [Fact]
    public async Task A_failed_history_request_and_a_paused_installation_change_no_download_evidence()
    {
        var sabnzbd = new FollowingHandler { HistoryThrows = true };
        await using var database = await FollowingDatabaseAsync(sabnzbd);
        var seeded = await SeedAsync(database);
        Guid id;

        await using (var scope = database.Scope())
        {
            var row = Download(database, seeded.VideoId, seeded.IndexerId, "Unknown", "unknown");
            row.ConsecutiveAbsences = 2;
            row.LastSabnzbdStatus = "Downloading";
            scope.ServiceProvider.GetRequiredService<FabDbContext>().Downloads.Add(row);
            await scope.ServiceProvider.GetRequiredService<FabDbContext>().SaveChangesAsync(TestContext.Current.CancellationToken);
            id = row.Id;

            var result = await scope.ServiceProvider.GetRequiredService<DownloadFollowingRoutine>()
                .RunAsync(null, TestContext.Current.CancellationToken);
            Assert.Equal(RunOutcome.Failed, result.Outcome);
        }

        sabnzbd.HistoryThrows = false;
        sabnzbd.Queue = """{"queue":{"paused":true,"slots":[]}}""";
        await using (var scope = database.Scope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<DownloadFollowingRoutine>()
                .RunAsync(null, TestContext.Current.CancellationToken);
            Assert.Equal(RunOutcome.Failed, result.Outcome);
        }

        await using (var scope = database.Scope())
        {
            var row = await scope.ServiceProvider.GetRequiredService<FabDbContext>().Downloads
                .SingleAsync(download => download.Id == id, TestContext.Current.CancellationToken);
            Assert.Equal(2, row.ConsecutiveAbsences);
            Assert.Equal("Downloading", row.LastSabnzbdStatus);
            Assert.Equal(DownloadState.Outstanding, row.State);
        }
    }

    [Fact]
    public async Task An_uncertain_submission_is_recovered_only_by_one_exact_name()
    {
        var sabnzbd = new FollowingHandler
        {
            Queue = """
                {"queue":{"paused":false,"slots":[
                  {"nzo_id":"recovered","filename":"Exact.Name","status":"Downloading","labels":[]},
                  {"nzo_id":"other","filename":"Exact.Name.extra","status":"Downloading","labels":[]}
                ]}}
                """,
        };
        await using var database = await FollowingDatabaseAsync(sabnzbd);
        var seeded = await SeedAsync(database);

        await using (var scope = database.Scope())
        {
            scope.ServiceProvider.GetRequiredService<FabDbContext>().Downloads.Add(
                Download(database, seeded.VideoId, seeded.IndexerId, "Exact.Name", nzoId: null));
            await scope.ServiceProvider.GetRequiredService<FabDbContext>().SaveChangesAsync(TestContext.Current.CancellationToken);
            await scope.ServiceProvider.GetRequiredService<DownloadFollowingRoutine>()
                .RunAsync(null, TestContext.Current.CancellationToken);
        }

        await using var read = database.Scope();
        var stored = await read.ServiceProvider.GetRequiredService<FabDbContext>().Downloads
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("recovered", stored.NzoId);
        Assert.Equal("Downloading", stored.LastSabnzbdStatus);
        Assert.Equal(["queue", "history"], sabnzbd.Modes);
    }

    [Fact]
    public async Task Three_successful_absences_consume_the_release_and_submit_the_next_ranked_one()
    {
        var sabnzbd = new FollowingHandler();
        var indexer = new NzbHandler();
        await using var database = await FollowingDatabaseAsync(sabnzbd, indexer);
        var seeded = await SeedAsync(database);

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            await context.Installation.ExecuteUpdateAsync(update => update
                .SetProperty(row => row.SabnzbdCategory, "xxx"), TestContext.Current.CancellationToken);
            context.Releases.AddRange(
                Release(seeded, "first", 1000, IdentificationConfidence.Exact),
                Release(seeded, "next", 2000, IdentificationConfidence.Exact));
            context.Downloads.Add(Download(database, seeded.VideoId, seeded.IndexerId, "first", "old"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);

            await WantAsync(context, seeded.LocalVideoId);

            var routine = scope.ServiceProvider.GetRequiredService<DownloadFollowingRoutine>();
            var retries = scope.ServiceProvider.GetRequiredService<DownloadRetryRoutine>();
            for (var turn = 0; turn < 3; turn++)
            {
                await routine.RunAsync(null, TestContext.Current.CancellationToken);
                await retries.RunAsync(null, TestContext.Current.CancellationToken);
            }
        }

        await using (var scope = database.Scope())
        {
            var rows = await scope.ServiceProvider.GetRequiredService<FabDbContext>().Downloads
                .OrderBy(row => row.CreatedAt)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(2, rows.Count);
            Assert.Equal(DownloadCause.Vanished, rows[0].Cause);
            Assert.Equal("next", rows[1].DerivedReleaseId);
            Assert.Equal(DownloadState.Outstanding, rows[1].State);
            Assert.Equal("submitted-next", rows[1].NzoId);
        }

        Assert.Equal(1, indexer.Requests);
        Assert.Equal(1, sabnzbd.Modes.Count(mode => mode == "addfile"));
        Assert.DoesNotContain("retry", sabnzbd.Modes);
        Assert.DoesNotContain("delete", sabnzbd.Modes);
    }

    [Fact]
    public async Task Every_terminal_failure_cause_spends_one_attempt_and_uses_the_same_retry_path()
    {
        var sabnzbd = new FollowingHandler();
        var indexerTransport = new NzbHandler();
        await using var database = await FollowingDatabaseAsync(sabnzbd, indexerTransport);
        var indexerId = Guid.NewGuid();
        var causes = Enum.GetValues<DownloadCause>();

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            await context.Installation.ExecuteUpdateAsync(update => update
                .SetProperty(row => row.SabnzbdCategory, "xxx"), TestContext.Current.CancellationToken);
            context.Indexers.Add(new IndexerRow
            {
                Id = indexerId,
                Name = "Fixture",
                Url = "https://indexer.invalid/api",
                ApiKey = "fixture",
                LastVerdict = IndexerConnectionOutcome.Saved,
            });

            foreach (var (cause, position) in causes.Select((cause, position) => (cause, position)))
            {
                var video = new CatalogueVideoRow
                {
                    PrdbId = Guid.NewGuid(),
                    Title = $"Video {cause}",
                    NormalisedTitle = $"video {position}",
                    CreatedAtUtc = database.Time.GetUtcNow(),
                    UpdatedAtUtc = database.Time.GetUtcNow(),
                };
                context.CatalogueVideos.Add(video);
                await context.SaveChangesAsync(TestContext.Current.CancellationToken);
                await WantAsync(context, video.Id);
                context.Releases.Add(new ReleaseRow
                {
                    IndexerId = indexerId,
                    DerivedReleaseId = $"next-{position}",
                    RawGuid = $"next-{position}",
                    Title = $"next-{position}",
                    NormalisedTitle = $"next-{position}",
                    Categories = "[]",
                    DownloadUrl = "https://indexer.invalid/nzb",
                    FirstSeenAt = database.Time.GetUtcNow(),
                    PostDate = database.Time.GetUtcNow(),
                    PubDate = database.Time.GetUtcNow(),
                    IdentificationState = IdentificationState.Matched,
            LastIdentifiedAt = new DateTimeOffset(2026, 8, 28, 10, 0, 0, TimeSpan.Zero),
                    VideoId = video.Id,
                    Confidence = IdentificationConfidence.Exact,
                    MatchedBy = IdentificationRung.ReleaseName,
                });
                var failed = Download(database, video.PrdbId, indexerId, $"spent-{position}", $"old-{position}");
                failed.State = DownloadState.Failed;
                failed.Cause = cause;
                context.Downloads.Add(failed);
            }

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            var result = await scope.ServiceProvider.GetRequiredService<DownloadRetryRoutine>()
                .RunAsync(null, TestContext.Current.CancellationToken);
            Assert.Equal(RunOutcome.Succeeded, result.Outcome);
        }

        await using var read = database.Scope();
        var rows = await read.ServiceProvider.GetRequiredService<FabDbContext>().Downloads
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(causes.Length * 2, rows.Count);
        Assert.All(rows.GroupBy(row => row.VideoId), group => Assert.Equal(2, group.Count()));
        Assert.All(rows, row => Assert.True(row.OriginIsPerson));
        Assert.Equal(causes.Length, sabnzbd.Modes.Count(mode => mode == "addfile"));
        Assert.Equal(causes.Length, indexerTransport.Requests);
    }

    [Fact]
    public async Task A_retry_whose_nzb_is_dead_neither_fails_following_nor_blocks_another_retry()
    {
        var token = TestContext.Current.CancellationToken;
        var sabnzbd = new FollowingHandler
        {
            Queue = """{"queue":{"paused":false,"slots":[{"nzo_id":"live","filename":"live","status":"Downloading"}]}}""",
        };
        await using var database = await FollowingDatabaseAsync(sabnzbd, new NzbHandler { DeadPath = "/dead" });
        var dead = await SeedAsync(database);
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        await UseCategoryAsync(context);
        var good = await AnotherVideoAsync(database, context, dead.IndexerId);
        var live = await AnotherVideoAsync(database, context, dead.IndexerId);
        var gone = Release(dead, "gone", 1000, IdentificationConfidence.Exact);
        gone.DownloadUrl = "https://indexer.invalid/dead";
        context.Releases.AddRange(gone, Release(good, "good", 1000, IdentificationConfidence.Exact));
        context.Downloads.AddRange(
            FailedDownload(database, dead, "dead-first", minutes: 0),
            FailedDownload(database, good, "good-first", minutes: 1),
            Download(database, live.VideoId, live.IndexerId, "live", "live"));
        await WantAsync(context, dead.LocalVideoId);
        await WantAsync(context, good.LocalVideoId);

        var followed = await scope.ServiceProvider.GetRequiredService<DownloadFollowingRoutine>().RunAsync(null, token);
        Assert.Equal(RunOutcome.Succeeded, followed.Outcome);
        var retried = await scope.ServiceProvider.GetRequiredService<DownloadRetryRoutine>().RunAsync(null, token);
        Assert.Equal(RunOutcome.Succeeded, retried.Outcome);
        Assert.Equal(1, retried.ItemsHandled);
        Assert.Equal(TimeSpan.FromMinutes(1), retried.DueIn);

        Assert.Equal(1, await context.Downloads.CountAsync(row => row.VideoId == dead.VideoId, token));
        Assert.Equal(2, await context.Downloads.CountAsync(row => row.VideoId == good.VideoId, token));
        Assert.Equal("Downloading", (await context.Downloads.AsNoTracking()
            .SingleAsync(row => row.VideoId == live.VideoId, token)).LastSabnzbdStatus);

        // Alone, the dead link is a failure of this routine and backs off here.
        var alone = await scope.ServiceProvider.GetRequiredService<DownloadRetryRoutine>().RunAsync(null, token);
        Assert.Equal(RunOutcome.Failed, alone.Outcome);
    }

    [Theory]
    [InlineData("removed", 0)]
    [InlineData("ignored", 0)]
    [InlineData("refused", 1)]
    [InlineData("wanted", 1)]
    public async Task A_failed_manual_download_is_retried_only_while_the_video_is_still_wanted(string intent, int submitted)
    {
        var token = TestContext.Current.CancellationToken;
        var sabnzbd = new FollowingHandler();
        await using var database = await FollowingDatabaseAsync(sabnzbd, new NzbHandler());
        var seeded = await SeedAsync(database);
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        await UseCategoryAsync(context);
        context.Releases.Add(Release(seeded, "fresh", 1000, IdentificationConfidence.Exact));
        context.Downloads.Add(FailedDownload(database, seeded, "first", minutes: 0));
        if (intent == "wanted") await WantAsync(context, seeded.LocalVideoId);
        if (intent is "refused" or "ignored")
        {
            context.AccountPreferenceWrites.Add(new AccountPreferenceWriteRow
            {
                Id = Guid.NewGuid(),
                Kind = Prdb.Fab.Core.Catalogue.AccountPreferenceKind.WantedVideo,
                EntityId = seeded.VideoId,
                Desired = true,
                Blocked = true,
                RequestedAt = database.Time.GetUtcNow(),
            });
        }
        if (intent == "ignored")
        {
            var site = new CatalogueSiteRow { PrdbId = Guid.NewGuid(), Title = "Ignored" };
            var video = await context.CatalogueVideos.AsTracking().SingleAsync(token);
            video.Site = site;
            context.IgnoredSites.Add(new IgnoredSiteRow { SitePrdbId = site.PrdbId, Ignored = true });
        }
        await context.SaveChangesAsync(token);
        var writes = await context.AccountPreferenceWrites.CountAsync(token);

        await scope.ServiceProvider.GetRequiredService<DownloadRetryRoutine>().RunAsync(null, token);

        Assert.Equal(submitted, sabnzbd.Modes.Count(mode => mode == "addfile"));
        Assert.Equal(1 + submitted, await context.Downloads.CountAsync(token));
        Assert.Equal(writes, await context.AccountPreferenceWrites.CountAsync(token));
    }

    [Theory]
    [InlineData("Video 720p", "Video 720p")]
    [InlineData("Video", "Video")]
    [InlineData(null, null)]
    public async Task A_retry_never_goes_above_the_preferred_quality(string? alternative, string? submitted)
    {
        var token = TestContext.Current.CancellationToken;
        var sabnzbd = new FollowingHandler();
        await using var database = await FollowingDatabaseAsync(sabnzbd, new NzbHandler());
        var seeded = await SeedAsync(database);
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        await UseCategoryAsync(context);
        await context.Installation.ExecuteUpdateAsync(
            update => update.SetProperty(row => row.PreferredDownloadQuality, PreferredDownloadQuality.P1080),
            token);

        // The larger Release leads the ranking, so only the ceiling keeps it out.
        context.Releases.Add(Release(seeded, "Video 2160p", 9000, IdentificationConfidence.Exact));
        if (alternative is not null)
            context.Releases.Add(Release(seeded, alternative, 1000, IdentificationConfidence.Exact));
        context.Downloads.Add(FailedDownload(database, seeded, "Video 1080p", minutes: 0));
        await WantAsync(context, seeded.LocalVideoId);

        var result = await scope.ServiceProvider.GetRequiredService<DownloadRetryRoutine>().RunAsync(null, token);

        Assert.NotEqual(RunOutcome.Failed, result.Outcome);
        Assert.Equal(
            submitted,
            await context.Downloads
                .Where(row => row.State == DownloadState.Outstanding)
                .Select(row => row.DerivedReleaseId)
                .SingleOrDefaultAsync(token));
        Assert.Equal(submitted is null ? 0 : 1, sabnzbd.Modes.Count(mode => mode == "addfile"));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task The_latest_attempt_decides_who_retries_a_video_both_have_tried(bool personLast, int submitted)
    {
        var token = TestContext.Current.CancellationToken;
        var sabnzbd = new FollowingHandler();
        await using var database = await FollowingDatabaseAsync(sabnzbd, new NzbHandler());
        var seeded = await SeedAsync(database);
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        await UseCategoryAsync(context);
        context.Releases.Add(Release(seeded, "third", 1000, IdentificationConfidence.Exact));
        var first = FailedDownload(database, seeded, "first", minutes: 0);
        first.OriginIsPerson = !personLast;
        var second = FailedDownload(database, seeded, "second", minutes: 1);
        second.OriginIsPerson = personLast;
        context.Downloads.AddRange(first, second);
        await WantAsync(context, seeded.LocalVideoId);

        await scope.ServiceProvider.GetRequiredService<DownloadRetryRoutine>().RunAsync(null, token);

        Assert.Equal(submitted, sabnzbd.Modes.Count(mode => mode == "addfile"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Videos_with_nothing_left_to_try_do_not_fill_the_retry_batch(bool unusable)
    {
        var token = TestContext.Current.CancellationToken;
        var sabnzbd = new FollowingHandler();
        await using var database = await FollowingDatabaseAsync(sabnzbd, new NzbHandler());
        var newest = await SeedAsync(database);
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        await UseCategoryAsync(context);
        for (var number = 0; number < 100; number++)
        {
            var spent = await AnotherVideoAsync(database, context, newest.IndexerId);
            context.Downloads.Add(FailedDownload(database, spent, $"spent-{number}", minutes: 0));
            if (unusable)
                context.Releases.Add(Release(spent, $"locked-{number}", 1000, IdentificationConfidence.Exact, password: "1"));
            context.WantedVideos.Add(new WantedVideoRow { VideoId = spent.LocalVideoId });
        }
        context.Releases.Add(Release(newest, "next", 1000, IdentificationConfidence.Exact));
        context.Downloads.Add(FailedDownload(database, newest, "first", minutes: 1));
        await WantAsync(context, newest.LocalVideoId);

        var result = await scope.ServiceProvider.GetRequiredService<DownloadRetryRoutine>().RunAsync(null, token);

        Assert.Equal(1, result.ItemsHandled);
        Assert.Equal(2, await context.Downloads.CountAsync(row => row.VideoId == newest.VideoId, token));
    }

    [Fact]
    public async Task A_download_pins_its_release_in_the_disposable_indexer_cache()
    {
        await using var database = await TestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.Releases.AddRange(
                Release(seeded, "downloaded", 1000, IdentificationConfidence.Exact),
                Release(seeded, "disposable", 2000, IdentificationConfidence.Exact));
            foreach (var release in context.ChangeTracker.Entries<ReleaseRow>().Select(entry => entry.Entity))
            {
                release.PostDate = database.Time.GetUtcNow().AddDays(-RecentWindow.Days - 1);
            }
            context.Downloads.Add(Download(database, seeded.VideoId, seeded.IndexerId, "downloaded"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);

            var result = await scope.ServiceProvider.GetRequiredService<ReleaseEviction>()
                .EvictAsync(seeded.IndexerId, ceiling: 1, TestContext.Current.CancellationToken);
            Assert.Equal(1, result.Removed);
        }

        await using var read = database.Scope();
        Assert.Equal(
            ["downloaded"],
            await read.ServiceProvider.GetRequiredService<FabDbContext>().Releases
                .Select(row => row.DerivedReleaseId)
                .ToArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Downloads_created_in_the_same_tick_keep_one_order()
    {
        await using var database = await TestDatabase.CreateAsync();
        var seeded = await SeedAsync(database);
        var sameTick = database.Time.GetUtcNow();

        // One instant for all three, because a submission pass writes its
        // Downloads within a tick of each other — so nothing but the tiebreak
        // decides the order. The ids are minted out of order to make sure the
        // order comes from the id and not from the order they were written in.
        var ids = new[]
        {
            Guid.Parse("0198ec28-1c00-7000-8000-0000000000a2"),
            Guid.Parse("0198ec28-1c00-7000-8000-0000000000a1"),
            Guid.Parse("0198ec28-1c00-7000-8000-0000000000a3"),
        };
        Guid[] newestFirst =
        [
            Guid.Parse("0198ec28-1c00-7000-8000-0000000000a3"),
            Guid.Parse("0198ec28-1c00-7000-8000-0000000000a2"),
            Guid.Parse("0198ec28-1c00-7000-8000-0000000000a1"),
        ];

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            for (var index = 0; index < ids.Length; index++)
            {
                var download = Download(database, seeded.VideoId, seeded.IndexerId, $"attempt-{index}");
                download.Id = ids[index];
                download.CreatedAt = sameTick;
                context.Downloads.Add(download);
            }

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = database.Scope();
        var browse = read.ServiceProvider.GetRequiredService<DownloadBrowse>();

        var history = await browse.ForVideoAsync(seeded.VideoId, TestContext.Current.CancellationToken);
        Assert.Equal(newestFirst, history.Select(row => row.Id).ToArray());

        var selection = await browse.PreviewStopFollowingAsync(ids, TestContext.Current.CancellationToken);
        Assert.Equal(DownloadSelectionOutcome.Ready, selection.Outcome);
        Assert.Equal(newestFirst, selection.Downloads.Select(row => row.Id).ToArray());
    }

    private static async Task<Seeded> SeedAsync(TestDatabase database)
    {
        var indexerId = Guid.Parse("0198ec28-1c00-7000-8000-000000000041");
        var videoId = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000041");
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var indexer = new IndexerRow
        {
            Id = indexerId,
            Name = "Fixture",
            Url = "https://indexer.invalid/api",
            ApiKey = "fixture",
            Categories = "Adult",
            LastVerdict = IndexerConnectionOutcome.Saved,
            LastCheckedAt = database.Time.GetUtcNow(),
            Rank = 2,
        };
        var video = new CatalogueVideoRow
        {
            PrdbId = videoId,
            Title = "A Video",
            NormalisedTitle = "a video",
            CreatedAtUtc = database.Time.GetUtcNow(),
            UpdatedAtUtc = database.Time.GetUtcNow(),
        };
        context.AddRange(indexer, video);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new(videoId, video.Id, indexerId);
    }

    private static ReleaseRow Release(
        Seeded seeded,
        string identity,
        long size,
        IdentificationConfidence confidence,
        string? password = null) => new()
        {
            IndexerId = seeded.IndexerId,
            DerivedReleaseId = identity,
            RawGuid = identity,
            Title = identity,
            NormalisedTitle = identity,
            Size = size,
            Categories = "[]",
            PostDate = new DateTimeOffset(2026, 8, 28, 10, 0, 0, TimeSpan.Zero),
            PubDate = new DateTimeOffset(2026, 8, 28, 10, 0, 0, TimeSpan.Zero),
            DownloadUrl = "https://indexer.invalid/nzb",
            Password = password,
            FirstSeenAt = new DateTimeOffset(2026, 8, 28, 10, 0, 0, TimeSpan.Zero),
            IdentificationState = IdentificationState.Matched,
            LastIdentifiedAt = new DateTimeOffset(2026, 8, 28, 10, 0, 0, TimeSpan.Zero),
            VideoId = seeded.LocalVideoId,
            Confidence = confidence,
            MatchedBy = IdentificationRung.ReleaseName,
        };

    private static DownloadRow Download(
        TestDatabase database,
        Guid videoId,
        Guid indexerId,
        string identity,
        string? nzoId = null) => new()
    {
        Id = Guid.CreateVersion7(database.Time.GetUtcNow()),
        VideoId = videoId,
        IndexerId = indexerId,
        DerivedReleaseId = identity,
        SubmittedName = identity,
        NzoId = nzoId,
        State = DownloadState.Outstanding,
        OutstandingSince = database.Time.GetUtcNow(),
        OriginIsPerson = true,
        CreatedAt = database.Time.GetUtcNow(),
    };

    private static DownloadRow FailedDownload(TestDatabase database, Seeded seeded, string identity, int minutes)
    {
        var row = Download(database, seeded.VideoId, seeded.IndexerId, identity, identity);
        row.State = DownloadState.Failed;
        row.Cause = DownloadCause.Failed;
        row.CreatedAt = database.Time.GetUtcNow().AddMinutes(minutes - 60);
        return row;
    }

    /// <summary>What a person's Download leaves behind, and what a retry acts on.</summary>
    private static async Task WantAsync(FabDbContext context, long localVideoId)
    {
        context.WantedVideos.Add(new WantedVideoRow { VideoId = localVideoId });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static Task UseCategoryAsync(FabDbContext context) =>
        context.Installation.ExecuteUpdateAsync(
            update => update.SetProperty(row => row.SabnzbdCategory, "xxx"),
            TestContext.Current.CancellationToken);

    private static async Task<Seeded> AnotherVideoAsync(TestDatabase database, FabDbContext context, Guid indexerId)
    {
        var video = new CatalogueVideoRow
        {
            PrdbId = Guid.NewGuid(),
            Title = "Another Video",
            NormalisedTitle = "another video",
            CreatedAtUtc = database.Time.GetUtcNow(),
            UpdatedAtUtc = database.Time.GetUtcNow(),
        };
        context.CatalogueVideos.Add(video);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new(video.PrdbId, video.Id, indexerId);
    }

    private sealed record Seeded(Guid VideoId, long LocalVideoId, Guid IndexerId);

    private static async Task<TestDatabase> FollowingDatabaseAsync(
        FollowingHandler sabnzbd,
        HttpMessageHandler? indexer = null)
    {
        var database = await TestDatabase.CreateAsync(also: services =>
        {
            services.AddScoped<FeedCursors>();
            services.AddScoped<CatalogueBrowse>();
            services.AddHttpClient(FabTransports.Sabnzbd).ConfigurePrimaryHttpMessageHandler(() => sabnzbd);
            if (indexer is not null)
            {
                services.AddHttpClient(FabTransports.Indexers).ConfigurePrimaryHttpMessageHandler(() => indexer);
            }
        });
        await using var scope = database.Scope();
        await scope.ServiceProvider.GetRequiredService<FabDbContext>().Installation.ExecuteUpdateAsync(
            update => update
                .SetProperty(row => row.SabnzbdUrl, "http://sabnzbd.invalid")
                .SetProperty(row => row.SabnzbdApiKey, "fixture"),
            TestContext.Current.CancellationToken);
        return database;
    }

    private sealed class CategoriesHandler : HttpMessageHandler
    {
        public List<string> Modes { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var query = System.Web.HttpUtility.ParseQueryString(request.RequestUri?.Query ?? string.Empty);
            Modes.Add(query["mode"] ?? string.Empty);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"categories\":[\"*\",\"xxx\"]}", Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class FollowingHandler : HttpMessageHandler
    {
        public string Queue { get; set; } = """{"queue":{"paused":false,"slots":[]}}""";
        public string History { get; set; } = """{"history":{"slots":[]}}""";
        public bool HistoryThrows { get; set; }
        public List<string> Modes { get; } = [];
        public string LastQueueIds { get; private set; } = string.Empty;
        public string LastHistoryIds { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var query = System.Web.HttpUtility.ParseQueryString(request.RequestUri?.Query ?? string.Empty);
            var mode = query["mode"] ?? string.Empty;
            Modes.Add(mode);
            if (mode == "queue")
            {
                LastQueueIds = query["nzo_ids"] ?? string.Empty;
                return Json(Queue);
            }

            if (mode == "history")
            {
                LastHistoryIds = query["nzo_ids"] ?? string.Empty;
                if (HistoryThrows) throw new HttpRequestException("history unavailable");
                return Json(History);
            }

            if (mode == "get_cats") return Json("{\"categories\":[\"xxx\"]}");
            if (mode == "addfile")
            {
                var name = query["nzbname"] ?? string.Empty;
                _ = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
                return Json($"{{\"status\":true,\"nzo_ids\":[\"submitted-{name}\"]}}");
            }

            return Json("{}");
        }

        private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
    }

    private sealed class NzbHandler : HttpMessageHandler
    {
        public int Requests { get; private set; }
        public string? DeadPath { get; init; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests++;
            if (request.RequestUri!.AbsolutePath == DeadPath)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([1, 2, 3]),
            });
        }
    }
}
