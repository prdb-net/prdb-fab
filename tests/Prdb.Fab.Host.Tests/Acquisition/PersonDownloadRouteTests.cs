using System.Net;
using System.Net.Http.Json;
using System.Text;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Catalogue;
using Prdb.Fab.Core.Connections;
using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Host.Tests.Connections;
using Prdb.Fab.Infrastructure.Connections;
using Prdb.Fab.Infrastructure.Acquisition;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.Sync;

using Xunit;

namespace Prdb.Fab.Host.Tests.Acquisition;

public sealed class PersonDownloadRouteTests
{
    [Fact]
    public async Task The_card_submits_the_preferred_quality_or_the_next_lower_one_only_once()
    {
        var sabnzbd = new FakeSabnzbd();
        await using var application = Application(new NzbIndexer(), sabnzbd);
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);

        await using (var scope = application.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var installation = await context.Installation.SingleAsync(TestContext.Current.CancellationToken);
            installation.PreferredDownloadQuality = PreferredDownloadQuality.P1080;

            var highest = await context.Releases.SingleAsync(TestContext.Current.CancellationToken);
            highest.Title = "A.Video.2160p";
            context.Releases.Add(new ReleaseRow
            {
                IndexerId = highest.IndexerId,
                DerivedReleaseId = "outside-id-720",
                RawGuid = "raw-720",
                Title = "A.Video.720p",
                NormalisedTitle = "a video 720p",
                Size = 1_000_000_000,
                Categories = highest.Categories,
                PostDate = highest.PostDate,
                PubDate = highest.PubDate,
                DownloadUrl = highest.DownloadUrl,
                FirstSeenAt = highest.FirstSeenAt,
                IdentificationState = IdentificationState.Matched,
                LastIdentifiedAt = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow(),
                VideoId = highest.VideoId,
                Confidence = IdentificationConfidence.Exact,
                MatchedBy = IdentificationRung.ReleaseName,
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var response = await client.PostAsync(
            $"/api/catalogue/videos/{seeded.VideoId}/download-best",
            content: null,
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        Assert.Equal("A.Video.720p", sabnzbd.LastAddFileName);
        var first = await response.Content.ReadFromJsonAsync<Verdict>(TestContext.Current.CancellationToken);
        // A stale card in another tab must not silently take the remaining 2160p Release.
        var again = await PostAsync<Verdict>(client, $"/api/catalogue/videos/{seeded.VideoId}/download-best", new { });
        Assert.Equal("AlreadyDownloading", again.Outcome);
        Assert.Equal(first!.DownloadId, again.DownloadId);
        Assert.Equal(1, sabnzbd.Modes.Count(mode => mode == "addfile"));
        Assert.Equal("Ready", (await PreviewAsync(client, seeded)).Outcome);
    }

    [Fact]
    public async Task A_Download_reserved_during_the_indexer_read_wins_even_if_its_submission_is_unconfirmed()
    {
        var indexer = new NzbIndexer();
        var sabnzbd = new FakeSabnzbd();
        await using var application = Application(indexer, sabnzbd);
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);
        var existingId = Guid.CreateVersion7();
        indexer.BeforeAnswer = async () =>
        {
            await using var scope = application.Services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
            context.Downloads.Add(new DownloadRow
            {
                Id = existingId,
                VideoId = seeded.VideoId,
                IndexerId = await context.Indexers.Select(row => row.Id).SingleAsync(TestContext.Current.CancellationToken),
                DerivedReleaseId = "another-release",
                SubmittedName = "Another.Release",
                State = DownloadState.Outstanding,
                SubmissionState = DownloadSubmissionState.Unknown,
                OutstandingSince = now,
                CreatedAt = now,
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        };

        var answer = await PostAsync<Verdict>(client, $"/api/catalogue/videos/{seeded.VideoId}/download-best", new { });
        Assert.Equal("AlreadyDownloading", answer.Outcome);
        Assert.Equal(existingId, answer.DownloadId);
        Assert.Equal("Unknown", answer.SubmissionState);
        Assert.DoesNotContain("addfile", sabnzbd.Modes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_card_checks_what_is_held_before_network_work_and_again_before_reserving(bool filedDuringRead)
    {
        var indexer = new NzbIndexer();
        var sabnzbd = new FakeSabnzbd();
        await using var application = Application(indexer, sabnzbd);
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);

        async Task FileAsync()
        {
            await using var scope = application.Services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.LibraryEntries.Add(new LibraryEntryRow
            {
                VideoId = seeded.VideoId,
                EntryDirectory = "/library/held",
                FiledAt = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow(),
            });
            context.VideoFiles.Add(new VideoFileRow
            {
                Id = Guid.CreateVersion7(),
                LibraryEntryVideoId = seeded.VideoId,
                FiledPath = "/library/held/video.mkv",
                QualityLabel = "720p",
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        if (filedDuringRead) indexer.BeforeAnswer = FileAsync;
        else await FileAsync();

        var verdict = await PostAsync<Verdict>(client, $"/api/catalogue/videos/{seeded.VideoId}/download-best", new { });
        Assert.Equal("AlreadyHeld", verdict.Outcome);
        Assert.Equal(filedDuringRead ? 1 : 0, indexer.Requests);
        Assert.DoesNotContain("addfile", sabnzbd.Modes);

        // A deliberate exact choice for another Quality remains available.
        indexer.BeforeAnswer = null;
        var preview = await PreviewAsync(client, seeded);
        var exact = await PostAsync<Verdict>(client, $"/api/releases/{seeded.ReleaseId}/download",
            new { downloadId = preview.DownloadId!.Value, videoId = seeded.VideoId });
        Assert.Equal("Submitted", exact.Outcome);
        Assert.Equal(1, sabnzbd.Modes.Count(mode => mode == "addfile"));
    }

    [Fact]
    public async Task A_previewed_person_download_is_reserved_submitted_and_idempotent()
    {
        var indexer = new NzbIndexer();
        var sabnzbd = new FakeSabnzbd();
        var prdb = new PreferencePrdb();
        await using var application = Application(indexer, sabnzbd, prdb);
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);
        await using (var scheduling = application.Services.CreateAsyncScope())
        {
            // The hosted lane turns the same routine this test runs by hand
            // below, and on a busy machine it can get to the write first.
            await scheduling.ServiceProvider.GetRequiredService<FabDbContext>().Routines
                .Where(row => row.Name == AccountPreferenceRoutine.RoutineName)
                .ExecuteUpdateAsync(
                    update => update.SetProperty(row => row.DueAt, DateTimeOffset.UtcNow.AddYears(1)),
                    TestContext.Current.CancellationToken);
        }
        sabnzbd.BeforeAddFileAnswer = async () =>
        {
            await using var atSubmission = application.Services.CreateAsyncScope();
            var context = atSubmission.ServiceProvider.GetRequiredService<FabDbContext>();
            Assert.True(await context.WantedVideos.AnyAsync(
                row => row.Video!.PrdbId == seeded.VideoId,
                TestContext.Current.CancellationToken));
            Assert.True(await context.AccountPreferenceWrites.AnyAsync(
                row => row.Kind == AccountPreferenceKind.WantedVideo
                    && row.EntityId == seeded.VideoId
                    && row.Desired,
                TestContext.Current.CancellationToken));
            Assert.Equal(
                DownloadSubmissionState.Submitting,
                await context.Downloads.Select(row => row.SubmissionState)
                    .SingleAsync(TestContext.Current.CancellationToken));
        };

        var preview = await PreviewAsync(client, seeded);
        Assert.Equal("Ready", preview.Outcome);
        Assert.NotNull(preview.DownloadId);
        Assert.Equal(seeded.ReleaseId, preview.Release.Id);

        var request = new { downloadId = preview.DownloadId!.Value, videoId = seeded.VideoId };
        var first = await PostAsync<Verdict>(client, $"/api/releases/{seeded.ReleaseId}/download", request);
        var repeated = await PostAsync<Verdict>(client, $"/api/releases/{seeded.ReleaseId}/download", request);

        Assert.True(first.Outcome == "Submitted", $"{first.Outcome}: {first.Detail}; modes: {string.Join(',', sabnzbd.Modes)}");
        Assert.Equal(first, repeated);
        Assert.Equal("SABnzbd_nzo_fixture", first.NzoId);
        Assert.Equal(1, indexer.Requests);
        Assert.Equal(1, sabnzbd.Modes.Count(mode => mode == "get_cats"));
        Assert.Equal(1, sabnzbd.Modes.Count(mode => mode == "addfile"));
        Assert.DoesNotContain("retry", sabnzbd.Modes);
        Assert.DoesNotContain("delete", sabnzbd.Modes);
        Assert.Equal("xxx", sabnzbd.LastAddFileCategory);
        Assert.Equal("A.Release.Name", sabnzbd.LastAddFileName);
        Assert.Contains("name=name", sabnzbd.LastAddFileBody);
        Assert.Contains("filename=release.nzb", sabnzbd.LastAddFileBody);
        Assert.Contains(NzbIndexer.Nzb, sabnzbd.LastAddFileBody);

        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var stored = await context.Downloads.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(7, stored.Id.Version);
        Assert.True(stored.OriginIsPerson);
        Assert.Equal(DownloadState.Outstanding, stored.State);
        Assert.Equal("A.Release.Name", stored.SubmittedName);
        Assert.Equal("SABnzbd_nzo_fixture", stored.NzoId);
        Assert.Equal(seeded.VideoId, stored.VideoId);
        Assert.Equal(DownloadSubmissionState.Submitted, stored.SubmissionState);

        await context.Installation.ExecuteUpdateAsync(
            update => update.SetProperty(row => row.PrdbApiKey, "fixture"),
            TestContext.Current.CancellationToken);
        var sync = await scope.ServiceProvider.GetRequiredService<AccountPreferenceRoutine>()
            .RunAsync(null, TestContext.Current.CancellationToken);
        Assert.Equal(1, sync.ItemsHandled);
        Assert.Equal(1, prdb.Posts);
        Assert.False(await context.AccountPreferenceWrites.AnyAsync(TestContext.Current.CancellationToken));

        var log = string.Join(
            '\n',
            Directory.GetFiles(Path.Combine(application.DataDirectory, "logs"), "*.log")
                .Select(ReadWhileWritten));
        Assert.DoesNotContain(FakeSabnzbd.RightKey, log, StringComparison.Ordinal);
        Assert.DoesNotContain(NzbIndexer.Secret, log, StringComparison.Ordinal);
        Assert.DoesNotContain("/nzb?", log, StringComparison.Ordinal);
    }

    /// <summary>
    /// The application still has its log open. Windows wants to be told that
    /// this is all right with the reader.
    /// </summary>
    private static string ReadWhileWritten(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }

    [Fact]
    public async Task No_nzo_id_is_a_readable_failed_download_and_still_consumes_the_release()
    {
        var sabnzbd = new FakeSabnzbd { AddFileNzoIds = [] };
        await using var application = Application(new NzbIndexer(), sabnzbd);
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);
        var preview = await PreviewAsync(client, seeded);

        var verdict = await PostAsync<Verdict>(
            client,
            $"/api/releases/{seeded.ReleaseId}/download",
            new { downloadId = preview.DownloadId!.Value, videoId = seeded.VideoId });

        Assert.True(verdict.Outcome == "Rejected", $"{verdict.Outcome}: {verdict.Detail}; modes: {string.Join(',', sabnzbd.Modes)}");
        Assert.Equal("Failed", verdict.State);
        Assert.Equal("Rejected", verdict.Cause);

        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var stored = await context.Downloads.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(DownloadState.Failed, stored.State);
        Assert.Equal(DownloadCause.Rejected, stored.Cause);

        var secondPreview = await PreviewAsync(client, seeded);
        Assert.Equal("NoReleasesLeft", secondPreview.Outcome);
    }

    [Fact]
    public async Task An_unknown_checked_category_blocks_before_nzb_fetch_and_creates_nothing()
    {
        var indexer = new NzbIndexer();
        var sabnzbd = new FakeSabnzbd();
        await using var application = Application(indexer, sabnzbd);
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application, category: "gone");
        var preview = await PreviewAsync(client, seeded);

        var verdict = await PostAsync<Verdict>(
            client,
            $"/api/releases/{seeded.ReleaseId}/download",
            new { downloadId = preview.DownloadId!.Value, videoId = seeded.VideoId });

        Assert.Equal("ConnectionProblem", verdict.Outcome);
        Assert.Equal(0, indexer.Requests);
        Assert.DoesNotContain("addfile", sabnzbd.Modes);

        await using var scope = application.Services.CreateAsyncScope();
        Assert.Equal(
            0,
            await scope.ServiceProvider.GetRequiredService<FabDbContext>().Downloads.CountAsync(
                TestContext.Current.CancellationToken));
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        Assert.True(await context.WantedVideos.AnyAsync(
            row => row.Video!.PrdbId == seeded.VideoId,
            TestContext.Current.CancellationToken));
        Assert.True(await context.AccountPreferenceWrites.AnyAsync(
            row => row.Kind == AccountPreferenceKind.WantedVideo
                && row.EntityId == seeded.VideoId
                && row.Desired,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_unanswered_addfile_is_reserved_and_never_repeated_blindly()
    {
        var sabnzbd = new FakeSabnzbd
        {
            AddFileThrows = new HttpRequestException("The answer was lost."),
        };
        await using var application = Application(new NzbIndexer(), sabnzbd);
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);
        var preview = await PreviewAsync(client, seeded);
        var request = new { downloadId = preview.DownloadId!.Value, videoId = seeded.VideoId };

        var first = await PostAsync<Verdict>(client, $"/api/releases/{seeded.ReleaseId}/download", request);
        var repeated = await PostAsync<Verdict>(client, $"/api/releases/{seeded.ReleaseId}/download", request);

        Assert.Equal("SubmissionUnknown", first.Outcome);
        Assert.Equal(first, repeated);
        Assert.Equal(1, sabnzbd.Modes.Count(mode => mode == "addfile"));

        await using var scope = application.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<FabDbContext>().Downloads.SingleAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(DownloadState.Outstanding, stored.State);
        Assert.Null(stored.NzoId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_pending_manual_reservation_waits_for_current_authority_and_resumes_once_after_a_process_boundary(bool stale)
    {
        var indexer = new NzbIndexer();
        var sabnzbd = new FakeSabnzbd();
        await using var application = Application(indexer, sabnzbd);
        _ = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);
        var downloadId = Guid.CreateVersion7();

        await using (var beforeCrash = application.Services.CreateAsyncScope())
        {
            var context = beforeCrash.ServiceProvider.GetRequiredService<FabDbContext>();
            var release = await context.Releases.SingleAsync(TestContext.Current.CancellationToken);
            if (stale)
            {
                release.LastIdentifiedAt = beforeCrash.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().AddHours(-24);
                context.Releases.Update(release);
            }
            context.Downloads.Add(new DownloadRow
            {
                Id = downloadId,
                VideoId = seeded.VideoId,
                IndexerId = release.IndexerId,
                DerivedReleaseId = release.DerivedReleaseId,
                SubmittedName = release.Title,
                SubmissionState = DownloadSubmissionState.Pending,
                State = DownloadState.Outstanding,
                OutstandingSince = DateTimeOffset.UtcNow,
                OriginIsPerson = true,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var afterRestart = application.Services.CreateAsyncScope())
        {
            var routine = afterRestart.ServiceProvider.GetRequiredService<DownloadSubmissionRoutine>();
            if (stale)
            {
                var waiting = await routine.RunAsync(null, TestContext.Current.CancellationToken);
                Assert.Null(waiting.Outcome);
                Assert.Equal(0, waiting.ItemsHandled);
                Assert.Contains("fresh matching prdb authority", waiting.Reason);
                Assert.Equal(0, indexer.Requests);
                Assert.DoesNotContain("addfile", sabnzbd.Modes);
                await afterRestart.ServiceProvider.GetRequiredService<FabDbContext>().Releases.ExecuteUpdateAsync(
                    u => u.SetProperty(r => r.IdentificationValidatedAt, afterRestart.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow()),
                    TestContext.Current.CancellationToken);
            }
            Assert.Equal(1, (await routine.RunAsync(null, TestContext.Current.CancellationToken)).ItemsHandled);
        }
        await using (var nextTurn = application.Services.CreateAsyncScope())
        {
            var routine = nextTurn.ServiceProvider.GetRequiredService<DownloadSubmissionRoutine>();
            Assert.Null((await routine.RunAsync(null, TestContext.Current.CancellationToken)).Outcome);
            var stored = await nextTurn.ServiceProvider.GetRequiredService<FabDbContext>()
                .Downloads.SingleAsync(row => row.Id == downloadId, TestContext.Current.CancellationToken);
            Assert.Equal(DownloadSubmissionState.Submitted, stored.SubmissionState);
        }
        Assert.Equal(1, sabnzbd.Modes.Count(mode => mode == "addfile"));
    }

    [Fact]
    public async Task A_pending_reservation_somebody_stopped_is_never_submitted()
    {
        var sabnzbd = new FakeSabnzbd();
        await using var application = Application(new NzbIndexer(), sabnzbd);
        _ = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);
        await using var scope = application.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<FabDbContext>();
        var release = await context.Releases.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
        var download = PendingDownload(seeded.VideoId, release.IndexerId, release.DerivedReleaseId, release.Title, 0);
        context.Downloads.Add(download);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var stopped = await services.GetRequiredService<DownloadBrowse>()
            .StopFollowingAsync([download.Id], TestContext.Current.CancellationToken);
        Assert.Equal(DownloadSelectionOutcome.Stopped, stopped.Outcome);
        Assert.Null((await services.GetRequiredService<DownloadSubmissionRoutine>()
            .RunAsync(null, TestContext.Current.CancellationToken)).Outcome);
        await services.GetRequiredService<PersonDownloads>()
            .SubmitPendingAsync(download.Id, TestContext.Current.CancellationToken);

        Assert.DoesNotContain("addfile", sabnzbd.Modes);
        var stored = await context.Downloads.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(DownloadState.Failed, stored.State);
        Assert.Equal(DownloadCause.Abandoned, stored.Cause);
    }

    [Fact]
    public async Task A_reservation_that_cannot_be_submitted_does_not_hold_up_a_newer_one()
    {
        var sabnzbd = new FakeSabnzbd();
        await using var application = Application(new NzbIndexer(), sabnzbd);
        _ = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);
        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var release = await context.Releases.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
        var stuck = PendingDownload(Guid.NewGuid(), release.IndexerId, "no-longer-cached", "Gone", -5);
        var current = PendingDownload(seeded.VideoId, release.IndexerId, release.DerivedReleaseId, release.Title, 0);
        context.Downloads.AddRange(stuck, current);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await scope.ServiceProvider.GetRequiredService<DownloadSubmissionRoutine>()
            .RunAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ItemsHandled);
        var rows = await context.Downloads.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(DownloadSubmissionState.Pending, rows.Single(row => row.Id == stuck.Id).SubmissionState);
        Assert.Equal(DownloadSubmissionState.Submitted, rows.Single(row => row.Id == current.Id).SubmissionState);
        Assert.Equal(1, sabnzbd.Modes.Count(mode => mode == "addfile"));
    }

    private static DownloadRow PendingDownload(Guid videoId, Guid indexerId, string identity, string name, int minutes) => new()
    {
        Id = Guid.CreateVersion7(),
        VideoId = videoId,
        IndexerId = indexerId,
        DerivedReleaseId = identity,
        SubmittedName = name,
        SubmissionState = DownloadSubmissionState.Pending,
        State = DownloadState.Outstanding,
        OutstandingSince = DateTimeOffset.UtcNow,
        OriginIsPerson = true,
        CreatedAt = DateTimeOffset.UtcNow.AddMinutes(minutes),
    };

    [Fact]
    public async Task An_indexer_redirect_is_not_followed_and_nothing_is_submitted()
    {
        var indexer = new NzbIndexer { Status = HttpStatusCode.Redirect };
        var sabnzbd = new FakeSabnzbd();
        await using var application = Application(indexer, sabnzbd);
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);
        var preview = await PreviewAsync(client, seeded);

        var verdict = await PostAsync<Verdict>(
            client,
            $"/api/releases/{seeded.ReleaseId}/download",
            new { downloadId = preview.DownloadId!.Value, videoId = seeded.VideoId });

        Assert.Equal("IndexerProblem", verdict.Outcome);
        Assert.Equal(1, indexer.Requests);
        Assert.DoesNotContain("addfile", sabnzbd.Modes);
    }

    [Fact]
    public async Task An_http_nzb_from_the_configured_https_indexer_is_upgraded_without_following_a_redirect()
    {
        var indexer = new NzbIndexer();
        var sabnzbd = new FakeSabnzbd();
        await using var application = Application(indexer, sabnzbd);
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application, downloadUrl: $"http://indexer.invalid/nzb?apikey={NzbIndexer.Secret}");
        var preview = await PreviewAsync(client, seeded);

        var verdict = await PostAsync<Verdict>(
            client,
            $"/api/releases/{seeded.ReleaseId}/download",
            new { downloadId = preview.DownloadId!.Value, videoId = seeded.VideoId });

        Assert.Equal("Submitted", verdict.Outcome);
        Assert.Equal(Uri.UriSchemeHttps, indexer.LastRequest?.Scheme);
        Assert.Equal(1, indexer.Requests);
        Assert.Equal(1, sabnzbd.Modes.Count(mode => mode == "addfile"));
    }

    [Fact]
    public async Task The_action_is_authenticated_and_never_returns_remote_credentials_or_the_download_url()
    {
        await using var application = Application(new NzbIndexer(), new FakeSabnzbd());
        using var signedIn = await application.SignedInClientAsync();
        using var anonymous = application.CreateClient();
        var seeded = await SeedAsync(application);

        using var protectedResponse = await anonymous.PostAsJsonAsync(
            $"/api/releases/{seeded.ReleaseId}/download/preview",
            new { videoId = seeded.VideoId },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, protectedResponse.StatusCode);

        using var invented = await signedIn.PostAsJsonAsync(
            $"/api/releases/{seeded.ReleaseId}/download",
            new { downloadId = Guid.NewGuid(), videoId = seeded.VideoId },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invented.StatusCode);

        using var preview = await signedIn.PostAsJsonAsync(
            $"/api/releases/{seeded.ReleaseId}/download/preview",
            new { videoId = seeded.VideoId },
            TestContext.Current.CancellationToken);
        var body = await preview.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(FakeSabnzbd.RightKey, body, StringComparison.Ordinal);
        Assert.DoesNotContain(NzbIndexer.Secret, body, StringComparison.Ordinal);
        Assert.DoesNotContain("/nzb", body, StringComparison.Ordinal);
    }

    private static FabApplication Application(
        HttpMessageHandler indexer,
        HttpMessageHandler sabnzbd,
        HttpMessageHandler? prdb = null)
    {
        var application = new FabApplication()
            .Answering(FabTransports.Indexers, indexer)
            .Answering(FabTransports.Sabnzbd, sabnzbd);
        return prdb is null ? application : application.Answering(FabTransports.Prdb, prdb);
    }

    private static async Task<Seeded> SeedAsync(
        FabApplication application,
        string category = "xxx",
        string? downloadUrl = null)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var installation = await context.Installation.SingleAsync(TestContext.Current.CancellationToken);
        installation.SabnzbdUrl = "http://sabnzbd.invalid:8080";
        installation.SabnzbdApiKey = FakeSabnzbd.RightKey;
        installation.SabnzbdCategory = category;
        context.Installation.Update(installation);

        var indexer = new IndexerRow
        {
            Id = Guid.Parse("0198ec28-1c00-7000-8000-000000000031"),
            Name = "Fixture indexer",
            Url = "https://indexer.invalid/api",
            ApiKey = NzbIndexer.Secret,
            Categories = "Adult",
            LastVerdict = IndexerConnectionOutcome.Saved,
            LastCheckedAt = new DateTimeOffset(2026, 8, 28, 12, 0, 0, TimeSpan.Zero),
            Rank = 1,
        };
        var video = new CatalogueVideoRow
        {
            PrdbId = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000031"),
            Title = "A Video",
            NormalisedTitle = "a video",
            CreatedAtUtc = new DateTimeOffset(2026, 8, 28, 12, 0, 0, TimeSpan.Zero),
            UpdatedAtUtc = new DateTimeOffset(2026, 8, 28, 12, 0, 0, TimeSpan.Zero),
        };
        context.AddRange(indexer, video);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var release = new ReleaseRow
        {
            IndexerId = indexer.Id,
            DerivedReleaseId = "outside-id-31",
            RawGuid = "raw-31",
            Title = "A.Release.Name",
            NormalisedTitle = "a release name",
            Size = 2_000_000_000,
            Categories = "[]",
            PostDate = new DateTimeOffset(2026, 8, 28, 11, 0, 0, TimeSpan.Zero),
            PubDate = new DateTimeOffset(2026, 8, 28, 11, 0, 0, TimeSpan.Zero),
            DownloadUrl = downloadUrl ?? $"https://indexer.invalid/nzb?apikey={NzbIndexer.Secret}",
            FirstSeenAt = new DateTimeOffset(2026, 8, 28, 12, 0, 0, TimeSpan.Zero),
            IdentificationState = IdentificationState.Matched,
            LastIdentifiedAt = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow(),
            VideoId = video.Id,
            Confidence = IdentificationConfidence.Exact,
            MatchedBy = IdentificationRung.ReleaseName,
        };
        context.Releases.Add(release);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new(video.PrdbId, release.Id);
    }

    private static Task<Preview> PreviewAsync(HttpClient client, Seeded seeded) => PostAsync<Preview>(
        client,
        $"/api/releases/{seeded.ReleaseId}/download/preview",
        new { videoId = seeded.VideoId });

    private static async Task<T> PostAsync<T>(HttpClient client, string address, object request)
    {
        using var response = await client.PostAsJsonAsync(address, request, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(TestContext.Current.CancellationToken))!;
    }

    private sealed record Seeded(Guid VideoId, long ReleaseId);
    private sealed record Choice(long Id);
    private sealed record Preview(string Outcome, Guid? DownloadId, Choice Release);
    private sealed record Verdict(string Outcome, Guid DownloadId, string? State, string? Cause,
        string? NzoId, string Detail, string? SubmissionState);

    private sealed class NzbIndexer : HttpMessageHandler
    {
        public const string Secret = "fixture-indexer-key-not-real";
        public const string Nzb = "<?xml version=\"1.0\"?><nzb></nzb>";

        public int Requests { get; private set; }

        public Uri? LastRequest { get; private set; }

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public Func<Task>? BeforeAnswer { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests++;
            LastRequest = request.RequestUri;
            if (BeforeAnswer is not null) await BeforeAnswer();
            return new HttpResponseMessage(Status)
            {
                Content = new StringContent(Nzb, Encoding.UTF8, "application/x-nzb"),
            };
        }
    }

    private sealed class PreferencePrdb : HttpMessageHandler
    {
        public int Posts { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Post) Posts++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        }
    }
}
