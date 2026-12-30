using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Prdb.Fab.Core.Connections;
using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Automation;
using Prdb.Fab.Core.Filing;
using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Core.Sync;
using Prdb.Fab.Infrastructure.Acquisition;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.ReleaseDiscovery;
using Prdb.Fab.Infrastructure.Status;

using Xunit;

namespace Prdb.Fab.Infrastructure.Tests.Status;

public sealed class StatusTests
{
    [Fact]
    public async Task Download_and_review_summaries_preserve_counts_and_only_flag_exhausted_all_failed_videos()
    {
        await using var database = await TestDatabase.CreateAsync();
        var now = database.Time.GetUtcNow();
        var exhausted = Guid.NewGuid();
        var mixed = Guid.NewGuid();
        var belowBudget = Guid.NewGuid();
        var oldestId = Guid.NewGuid();
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            foreach (var (videoId, count, state) in new[]
                     {
                         (exhausted, 3, DownloadState.Failed),
                         (mixed, 3, DownloadState.Failed),
                         (mixed, 1, DownloadState.Collected),
                         (belowBudget, 2, DownloadState.Failed),
                         (Guid.NewGuid(), 100, DownloadState.Collected),
                     })
                for (var index = 0; index < count; index++)
                    context.Downloads.Add(new DownloadRow
                    {
                        Id = Guid.NewGuid(), VideoId = videoId, State = state,
                        DerivedReleaseId = $"{state}-{index}", CreatedAt = now.AddDays(-10),
                    });
            context.Downloads.AddRange(
                new DownloadRow
                {
                    Id = oldestId, VideoId = Guid.NewGuid(), State = DownloadState.Outstanding,
                    OutstandingSince = now.AddHours(-2), LastSabnzbdStatus = "Downloading", CreatedAt = now,
                },
                new DownloadRow
                {
                    Id = Guid.NewGuid(), VideoId = Guid.NewGuid(), State = DownloadState.Outstanding,
                    OutstandingSince = now.AddHours(-1), LastSabnzbdStatus = "Queued", CreatedAt = now,
                });
            for (var index = 0; index < 3; index++)
                context.ArrivingFiles.Add(new ArrivingFileRow
                {
                    Id = Guid.NewGuid(), DownloadId = index < 2 ? oldestId : null,
                    SourcePath = $"/incoming/review-{index}.mkv", Reason = ArrivingFileReason.Unidentified,
                    VideoId = Guid.NewGuid(),
                });
            // ADR 0069: nothing to assign, so neither counted nor a Brake.
            context.ArrivingFiles.Add(new ArrivingFileRow
            {
                Id = Guid.NewGuid(), DownloadId = Guid.NewGuid(), SourcePath = "/incoming/unknown.mkv",
                Reason = ArrivingFileReason.Unidentified,
            });
            context.ArrivingFiles.AddRange(
                new ArrivingFileRow
                {
                    Id = Guid.NewGuid(), State = ArrivingFileState.Filing, SourcePath = "/incoming/first.mkv",
                    IntendedPath = "/library/first.mkv", LastAttemptedAt = now.AddMinutes(-2),
                },
                new ArrivingFileRow
                {
                    Id = Guid.NewGuid(), State = ArrivingFileState.Filing, SourcePath = "/incoming/second.mkv",
                    IntendedPath = "/library/second.mkv", LastAttemptedAt = now.AddMinutes(-1),
                });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);
        var download = status.Stages.Single(stage => stage.Id == "download");
        var brake = Assert.Single(download.Brakes, item => item.Title == "A Video's retry budget is spent");
        Assert.Contains(exhausted.ToString("D"), brake.Route);
        Assert.StartsWith("3 of 3", brake.Detail);
        Assert.Equal($"2 Download(s); oldest since {now.AddHours(-2):u}; SABnzbd last said Downloading.",
            Assert.Single(download.Facts, fact => fact.Label == "Outstanding").Value);
        var file = status.Stages.Single(stage => stage.Id == "file");
        Assert.Equal("3 waiting", Assert.Single(file.Facts, fact => fact.Label == "Review Queue").Value);
        Assert.StartsWith("1,", Assert.Single(file.Facts, fact => fact.Label == "Files without a match").Value);
        Assert.StartsWith("/library/first.mkv", Assert.Single(file.Facts, fact => fact.Label == "Filing now").Value);
        var decisions = status.Stages.Single(stage => stage.Id == "decide").Brakes
            .Where(item => item.Title == "An arriving Download needs a decision").ToArray();
        Assert.Equal(2, decisions.Length);
        Assert.Contains(decisions, item => item.Detail.StartsWith("2 file(s)", StringComparison.Ordinal));
        Assert.Contains(decisions, item => item.Detail.StartsWith("1 file(s)", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Diagnostic_counts_include_the_seven_day_boundary_and_keep_gates_separate()
    {
        await using var database = await TestDatabase.CreateAsync();
        var since = database.Time.GetUtcNow().AddDays(-7);
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.IdentificationOutcomes.AddRange(
                new IdentificationOutcomeRow { At = since, Gate = BeforeDownloadGate.Name, Outcome = "Unknown" },
                new IdentificationOutcomeRow { At = since.AddDays(1), Gate = BeforeDownloadGate.Name, Outcome = "Unknown" },
                new IdentificationOutcomeRow { At = since, Gate = AfterDownloadGate.Name, Outcome = "Unknown" },
                new IdentificationOutcomeRow { At = since.AddTicks(-1), Gate = BeforeDownloadGate.Name, Outcome = "Unknown" });
            context.ReleasesNotDownloaded.AddRange(
                new ReleaseNotDownloadedRow { At = since, Reason = "Consumed" },
                new ReleaseNotDownloadedRow { At = since.AddDays(1), Reason = "Consumed" },
                new ReleaseNotDownloadedRow { At = since, Reason = "PasswordProtected" },
                new ReleaseNotDownloadedRow { At = since.AddTicks(-1), Reason = "Consumed" });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);
        var decide = status.Stages.Single(stage => stage.Id == "decide");
        Assert.Contains("Unknown 2", Assert.Single(decide.Facts,
            fact => fact.Label == $"{BeforeDownloadGate.Name} outcomes (7 days)").Value);
        Assert.Contains("Unknown 1", Assert.Single(status.Stages.Single(stage => stage.Id == "file").Facts,
            fact => fact.Label == $"{AfterDownloadGate.Name} outcomes (7 days)").Value);
        Assert.Equal("Consumed 2, PasswordProtected 1", Assert.Single(decide.Facts,
            fact => fact.Label == "Releases not downloaded (7 days)").Value);
    }

    [Fact]
    public async Task Deferral_causes_targets_and_retry_times_are_local_facts_and_expire_on_the_next_read()
    {
        await using var database = await TestDatabase.CreateAsync();
        var retry = database.Time.GetUtcNow().AddMinutes(10);
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            foreach (var (name, target, reason) in new[]
            {
                ("prdb.actor-profiles", (string?)null, "the hourly budget is spent"),
                ("prdb.user-previews.preview", "video-a", "the hourly budget is spent"),
                ("prdb.user-previews.preview", "video-b", "a distinct reserve limit"),
            })
            {
                context.Routines.Add(new RoutineRow
                {
                    Name = name, Target = target, Lane = Lane.Sync,
                    DueAt = retry, DeferredUntil = retry, LastDeferredReason = reason,
                });
            }
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        await using var reading = database.Scope();
        var service = reading.ServiceProvider.GetRequiredService<StatusService>();
        var before = await service.ReadAsync(TestContext.Current.CancellationToken);
        var waits = before.Stages.SelectMany(stage => stage.Brakes).Where(brake => brake.Deferral is not null).ToArray();
        Assert.Equal(3, waits.Length);
        Assert.Equal(2, waits.Count(brake => brake.Deferral!.Reason == "the hourly budget is spent"));
        Assert.All(waits, brake =>
        {
            Assert.Equal(StatusConditionKind.Brake, brake.Kind);
            Assert.Equal(retry, brake.Deferral!.RetryAt);
            Assert.Equal("prdb", brake.Deferral.Source);
            Assert.Equal("/settings/connections/prdb?from=/status", brake.Route);
        });
        Assert.Contains(waits, brake => brake.Deferral!.Target == "video-a");
        Assert.Contains(waits, brake => brake.Deferral!.Target == "video-b" && brake.Deferral.Reason == "a distinct reserve limit");
        database.Time.Advance(TimeSpan.FromMinutes(11));
        var after = await service.ReadAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(after.Stages.SelectMany(stage => stage.Brakes), brake => brake.Deferral is not null);
        Assert.Equal(before.GapCount, after.GapCount);
    }

    [Fact]
    public async Task Incomplete_recent_window_sources_are_visible_as_gaps()
    {
        await using var database = await TestDatabase.CreateAsync();
        var indexerId = Guid.NewGuid();
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            await context.Installation.ExecuteUpdateAsync(
                update => update.SetProperty(row => row.PrdbApiKey, "configured"),
                TestContext.Current.CancellationToken);
            context.Indexers.Add(new IndexerRow
            {
                Id = indexerId,
                Name = "Fixture",
                Url = "https://indexer.invalid",
                ApiKey = "fixture",
                Categories = "Adult",
                LastVerdict = IndexerConnectionOutcome.Saved,
                LastCheckedAt = database.Time.GetUtcNow(),
            });
            context.IndexerWalkStates.Add(new IndexerWalkStateRow
            {
                IndexerId = indexerId,
                CapsTree = "[]",
                ResolvedCategoryIds = "[]",
                MissingCategoryNames = "[]",
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Contains(
            status.Stages.Single(stage => stage.Id == "sync-prdb").Gaps,
            gap => gap.Title == "The prdb Recent Window is incomplete");
        Assert.Contains(
            status.Stages.Single(stage => stage.Id == "sync-indexers").Gaps,
            gap => gap.Title == "Fixture's 14-day minimum is incomplete");
    }

    [Fact]
    public async Task Complete_source_passes_are_not_ready_while_recent_pipeline_work_remains()
    {
        await using var database = await TestDatabase.CreateAsync();
        var indexerId = Guid.NewGuid();
        var now = database.Time.GetUtcNow();
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            await context.Installation.ExecuteUpdateAsync(
                update => update.SetProperty(row => row.PrdbApiKey, "configured"),
                TestContext.Current.CancellationToken);
            await context.RecentWindowState.ExecuteUpdateAsync(
                update => update.SetProperty(row => row.CatalogueCompletedAt, now),
                TestContext.Current.CancellationToken);
            context.Indexers.Add(new IndexerRow
            {
                Id = indexerId,
                Name = "Fixture",
                Url = "https://indexer.invalid",
                ApiKey = "fixture",
                Categories = "Adult",
                LastVerdict = IndexerConnectionOutcome.Saved,
                LastCheckedAt = now,
            });
            context.IndexerWalkStates.Add(new IndexerWalkStateRow
            {
                IndexerId = indexerId,
                CapsTree = "[]",
                ResolvedCategoryIds = "[]",
                MissingCategoryNames = "[]",
                RecentWindowCompletedAt = now,
            });
            context.CatalogueVideos.Add(new CatalogueVideoRow
            {
                PrdbId = Guid.NewGuid(),
                Title = "Recent",
                NormalisedTitle = "recent",
                CreatedAtUtc = now.AddDays(-1),
                LastReadAt = now - RecentWindow.RevalidateAfter,
            });
            context.Releases.Add(new ReleaseRow
            {
                IndexerId = indexerId,
                DerivedReleaseId = "recent",
                RawGuid = "recent",
                Title = "Recent",
                NormalisedTitle = "recent",
                Categories = "[]",
                PostDate = now.AddDays(-1),
                PubDate = now.AddDays(-1),
                FirstSeenAt = now,
                DownloadUrl = "https://indexer.invalid/get/recent",
                IdentificationState = IdentificationState.Awaiting,
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Contains(
            status.Stages.Single(stage => stage.Id == "sync-prdb").Gaps,
            gap => gap.Title == "Recent Catalogue details are still being prepared");
        Assert.Contains(
            status.Stages.Single(stage => stage.Id == "match").Brakes,
            gap => gap.Title == "Recent Release Identification is still being prepared");
    }

    [Fact]
    public async Task Automatic_non_acts_are_visible_as_decide_brakes_and_facts()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var indexerId = Guid.NewGuid();
            context.Indexers.Add(new IndexerRow
            {
                Id = indexerId,
                Name = "Fixture",
                Url = "https://indexer.invalid",
                ApiKey = "fixture",
                Categories = "Adult",
                LastVerdict = IndexerConnectionOutcome.Saved,
                LastCheckedAt = database.Time.GetUtcNow(),
            });
            context.Releases.Add(new ReleaseRow
            {
                IndexerId = indexerId,
                DerivedReleaseId = "held",
                RawGuid = "held",
                Title = "held",
                NormalisedTitle = "held",
                Categories = "[]",
                PostDate = database.Time.GetUtcNow(),
                PubDate = database.Time.GetUtcNow(),
                DownloadUrl = "https://indexer.invalid/nzb",
                FirstSeenAt = database.Time.GetUtcNow(),
                IdentificationState = IdentificationState.Matched,
                AutomationDecisionReason = AutomationDecisionReason.AutomaticDownloadCap,
                AutomationPending = true,
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);
        var decide = status.Stages.Single(stage => stage.Id == "decide");
        Assert.Contains(decide.Brakes, brake => brake.Title.Contains("automatic Download cap"));
        Assert.Contains(decide.Facts, fact => fact.Label == "Current automatic non-acts"
            && fact.Value.Contains("AutomaticDownloadCap 1"));
    }

    [Fact]
    public async Task Failed_routines_for_one_indexer_are_one_gap()
    {
        await using var database = await TestDatabase.CreateAsync();
        var indexerId = Guid.Parse("0198ec28-1c00-7000-8000-000000000711");

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.Indexers.Add(new IndexerRow
            {
                Id = indexerId,
                Name = "The Indexer",
                Url = "https://indexer.invalid/api",
                ApiKey = "held only in the test database",
                Categories = "XXX",
                LastVerdict = IndexerConnectionOutcome.Saved,
                LastCheckedAt = database.Time.GetUtcNow(),
            });
            context.Routines.AddRange(
                Routine(DiscoveryRoutineNames.Walk, indexerId, 3),
                Routine(DiscoveryRoutineNames.WantedSweep, indexerId, 4));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, status.GapCount);
        var gap = Assert.Single(status.Stages.Single(stage => stage.Id == "sync-indexers").Gaps);
        // ADR 0058's return journey: a settings route carries where it was
        // followed from, so the mask's back control lands on Status rather than
        // on the settings index.
        Assert.Equal(
            "/settings/connections/indexers/0198ec28-1c00-7000-8000-000000000711?from=/status",
            gap.Route);
        Assert.Contains("Indexer walk", gap.Detail);
        Assert.Contains("Wanted sweep", gap.Detail);
    }

    [Fact]
    public async Task A_switched_off_indexers_old_failures_are_not_a_gap()
    {
        await using var database = await TestDatabase.CreateAsync();
        var indexerId = Guid.NewGuid();
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        context.Indexers.Add(new IndexerRow
        {
            Id = indexerId,
            Name = "Switched off",
            Url = "https://indexer.invalid/api",
            ApiKey = "held only in the test database",
            Categories = "XXX",
            Enabled = false,
            LastVerdict = IndexerConnectionOutcome.Saved,
            LastCheckedAt = database.Time.GetUtcNow(),
        });
        context.Routines.Add(Routine(DiscoveryRoutineNames.WantedSweep, indexerId, 4));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var status = await scope.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Empty(status.Stages.Single(stage => stage.Id == "sync-indexers").Gaps);
    }

    [Theory]
    [InlineData(DownloadFollowingRoutine.RoutineName, 1, DownloadSubmissionState.Submitted, "Download following is failing")]
    [InlineData(DownloadSubmissionRoutine.RoutineName, 3, DownloadSubmissionState.Pending, "Download submission is failing")]
    public async Task A_download_routines_failures_are_a_gap_only_while_it_has_work(
        string routine, int failures, DownloadSubmissionState submission, string title)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        context.Routines.Add(new RoutineRow
        {
            Name = routine,
            Lane = Lane.Live,
            DueAt = DateTimeOffset.MaxValue,
            ConsecutiveFailures = failures,
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = scope.ServiceProvider.GetRequiredService<StatusService>();

        var idle = await service.ReadAsync(TestContext.Current.CancellationToken);
        Assert.Empty(idle.Stages.Single(stage => stage.Id == "download").Gaps);

        context.Downloads.Add(new DownloadRow
        {
            Id = Guid.NewGuid(),
            VideoId = Guid.NewGuid(),
            IndexerId = Guid.NewGuid(),
            DerivedReleaseId = "waiting",
            SubmittedName = "waiting",
            State = DownloadState.Outstanding,
            SubmissionState = submission,
            OriginIsPerson = true,
            CreatedAt = database.Time.GetUtcNow(),
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var working = await service.ReadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(title, Assert.Single(working.Stages.Single(stage => stage.Id == "download").Gaps).Title);
    }

    [Fact]
    public async Task Reporting_switched_off_with_a_difference_is_a_brake_not_a_gap()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            await context.Installation.ExecuteUpdateAsync(
                update => update
                    .SetProperty(row => row.PrdbUserHash, "account")
                    .SetProperty(row => row.ReportConfirmedAssignments, false),
                TestContext.Current.CancellationToken);
            context.ConfirmedAssignments.Add(new ConfirmedAssignmentRow
            {
                OsHash = "hash",
                VideoId = Guid.Parse("0198ec28-1c00-7000-8000-000000000712"),
                UserHash = "account",
                ArrivalFileName = "arrival.mkv",
                ReleaseName = "release",
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, status.GapCount);
        var brake = Assert.Single(
            status.Stages.Single(stage => stage.Id == "file").Brakes,
            item => item.Title == "Confirmed-assignment reporting is off");
        Assert.Equal("/settings/reporting?from=/status", brake.Route);
    }

    /// <summary>
    /// ADR 0064: the only Brake raised while a channel is switched <em>on</em>.
    /// Nothing is broken — the tool is working exactly as configured and
    /// deliberately not publishing until somebody has read what would leave.
    /// </summary>
    [Fact]
    public async Task Publication_waiting_to_be_explained_is_a_brake_not_a_gap()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, status.GapCount);
        var brake = Assert.Single(
            status.Stages.Single(stage => stage.Id == "file").Brakes,
            item => item.Title == "Preview publishing needs confirmation");
        Assert.Equal("/settings/reporting?from=/status", brake.Route);
    }

    /// <summary>And once it has been explained, the Brake is gone.</summary>
    [Fact]
    public async Task An_explained_publication_raises_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var scope = database.Scope())
        {
            await scope.ServiceProvider.GetRequiredService<FabDbContext>()
                .Installation.ExecuteUpdateAsync(
                    update => update.SetProperty(
                        row => row.PreviewPublicationExplainedAt,
                        database.Time.GetUtcNow()),
                    TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.DoesNotContain(
            status.Stages.SelectMany(stage => stage.Brakes),
            item => item.Title == "Preview publishing needs confirmation");
    }

    /// <summary>
    /// ADR 0064's uncertain upload, on the page as what it is: a Brake, because
    /// nothing is broken and the tool is deliberately not sending again.
    /// </summary>
    /// <remarks>
    /// The detail is asserted rather than only the title. This is the one state
    /// in the tool that waits for a person because no amount of retrying
    /// settles it, so a page that said only <em>1 upload</em> would leave
    /// somebody to guess why nothing is happening about it.
    /// </remarks>
    [Fact]
    public async Task An_upload_of_unknown_outcome_is_a_brake_not_a_gap()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();

            context.PreviewPublications.Add(new PreviewPublicationRow
            {
                Id = Guid.NewGuid(),
                VideoFileId = Guid.NewGuid(),
                VideoPrdbId = Guid.NewGuid(),
                OsHash = "A1B2C3D4E5F60718",
                UserHash = "a-user-hash",
                OutputVersion = PreviewPublicationContract.OutputVersion,
                State = PreviewPublicationState.Uncertain,
                Note = "Nothing came back.",
                IntendedAt = database.Time.GetUtcNow(),
                SettledAt = database.Time.GetUtcNow(),
            });

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, status.GapCount);

        var brake = Assert.Single(
            status.Stages.Single(stage => stage.Id == "file").Brakes,
            item => item.Title == "Generated previews were submitted and their outcome is unknown");

        Assert.Contains("1 upload(s)", brake.Detail, StringComparison.Ordinal);
        Assert.Contains("not sent", brake.Detail, StringComparison.Ordinal);
    }

    /// <summary>
    /// And the other Brake on this channel: the generated queue at its ceiling,
    /// which stops generation until the uploads drain. The pairs of a paused
    /// request do not fill it, as they do not stop generation either.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_full_generated_queue_is_a_brake(bool paused)
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            Guid? requestId = paused ? Guid.NewGuid() : null;

            if (requestId is { } id)
            {
                context.PreviewBackfills.Add(new PreviewBackfillRow
                {
                    Id = id,
                    UserHash = "a-user-hash",
                    State = PreviewBackfillState.Paused,
                    RequestedAt = database.Time.GetUtcNow(),
                });
            }

            for (var index = 0; index < PreviewPublicationContract.MostWaiting; index++)
            {
                context.PreviewPublications.Add(new PreviewPublicationRow
                {
                    Id = Guid.NewGuid(),
                    VideoFileId = Guid.NewGuid(),
                    VideoPrdbId = Guid.NewGuid(),
                    OsHash = $"{index:X16}",
                    UserHash = "a-user-hash",
                    OutputVersion = PreviewPublicationContract.OutputVersion,
                    State = PreviewPublicationState.Ready,
                    BackfillId = requestId,
                    IntendedAt = database.Time.GetUtcNow(),
                    GeneratedAt = database.Time.GetUtcNow(),
                });
            }

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, status.GapCount);
        Assert.Equal(
            paused ? 0 : 1,
            status.Stages.Single(stage => stage.Id == "file").Brakes
                .Count(item => item.Title == "The generated preview queue is full"));
    }

    /// <summary>
    /// A paused Library request is a Brake: somebody said so, and nothing of it
    /// is given up while it is held.
    /// </summary>
    [Fact]
    public async Task A_paused_library_request_is_a_brake()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();

            context.PreviewBackfills.Add(new PreviewBackfillRow
            {
                Id = Guid.NewGuid(),
                UserHash = "a-user-hash",
                State = PreviewBackfillState.Paused,
                Selected = 40,
                TakenUp = 7,
                RequestedAt = database.Time.GetUtcNow(),
            });

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, status.GapCount);

        var brake = Assert.Single(
            status.Stages.Single(stage => stage.Id == "file").Brakes,
            item => item.Title == "The Library preview request is paused");

        Assert.Contains("7 of about 40", brake.Detail, StringComparison.Ordinal);
        Assert.Contains("Pending work is kept", brake.Detail, StringComparison.Ordinal);

        // And the prdb stage says where the request stands, which is the fact
        // rather than the condition.
        Assert.Contains(
            status.Stages.Single(stage => stage.Id == "sync-prdb").Facts,
            fact => fact.Label == "Library preview request"
                    && fact.Value.Contains("Paused", StringComparison.Ordinal));
    }

    /// <summary>
    /// Switching the channel off with previews already made is a Brake with the
    /// count beside it: ADR 0064 has the switch stop sending rather than drop
    /// what is made, so the rows wait.
    /// </summary>
    [Fact]
    public async Task Publication_switched_off_with_work_in_hand_is_a_brake()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();

            await context.Installation.ExecuteUpdateAsync(
                update => update.SetProperty(row => row.PublishGeneratedPreviews, false),
                TestContext.Current.CancellationToken);

            foreach (var state in (PreviewPublicationState[])
                     [PreviewPublicationState.Intended, PreviewPublicationState.Ready])
            {
                context.PreviewPublications.Add(new PreviewPublicationRow
                {
                    Id = Guid.NewGuid(),
                    VideoFileId = Guid.NewGuid(),
                    VideoPrdbId = Guid.NewGuid(),
                    OsHash = state == PreviewPublicationState.Ready
                        ? "A1B2C3D4E5F60718"
                        : "0F0E0D0C0B0A0908",
                    UserHash = "a-user-hash",
                    OutputVersion = PreviewPublicationContract.OutputVersion,
                    State = state,
                    IntendedAt = database.Time.GetUtcNow(),
                });
            }

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = await reading.ServiceProvider.GetRequiredService<StatusService>()
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, status.GapCount);

        var brake = Assert.Single(
            status.Stages.Single(stage => stage.Id == "file").Brakes,
            item => item.Title == "Preview publication is off");

        Assert.Contains("2 preview(s)", brake.Detail, StringComparison.Ordinal);
        Assert.Contains("stays at prdb", brake.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_now_refuses_an_empty_work_set_without_changing_due_time()
    {
        await using var database = await TestDatabase.CreateAsync();
        var due = database.Time.GetUtcNow().AddHours(1);
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.Routines.Add(new RoutineRow
            {
                Name = DiscoveryRoutineNames.Screening,
                Lane = Lane.Bulk,
                DueAt = due,
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var reading = database.Scope();
        var status = reading.ServiceProvider.GetRequiredService<StatusService>();
        var verdict = await status.RunNowAsync(
            new StatusRunNowRequest(DiscoveryRoutineNames.Screening, null),
            TestContext.Current.CancellationToken);

        Assert.Equal(RunNowOutcome.Refused, verdict.Outcome);
        var row = await reading.ServiceProvider.GetRequiredService<FabDbContext>().Routines
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(due, row.DueAt);
        Assert.Equal(RunNowOutcome.Refused, row.LastRunNowOutcome);
    }

    private static RoutineRow Routine(string name, Guid indexerId, int failures) => new()
    {
        Name = name,
        Target = indexerId.ToString("D"),
        Lane = Lane.Bulk,
        DueAt = DateTimeOffset.MaxValue,
        ConsecutiveFailures = failures,
    };
}
