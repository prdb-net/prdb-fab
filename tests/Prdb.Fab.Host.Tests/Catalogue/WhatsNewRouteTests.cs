using System.Net;
using System.Net.Http.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Prdb.Fab.Infrastructure.Connections;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Connections;
using Prdb.Fab.Core.Filing;
using Prdb.Fab.Core.ReleaseDiscovery;

using Xunit;

namespace Prdb.Fab.Host.Tests.Catalogue;

/// <summary>
/// What's New, the landing page: a grid over the catalogue that reaches prdb
/// for nothing at all.
/// </summary>
public sealed class WhatsNewRouteTests
{
    private static readonly DateTimeOffset Noon = new(2026, 8, 27, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// ADR 0013's order, which is prdb's own <c>createdAtUtc</c>. Not the order
    /// this installation happened to see them in: the backfill reads backwards,
    /// so an older video discovered later would otherwise sit at the top of a
    /// page calling itself What's New.
    /// </summary>
    [Fact]
    public async Task Whats_new_answers_with_the_catalogue_newest_first()
    {
        await using var application = new FabApplication();

        using var client = await application.SignedInClientAsync();

        // Written in the wrong order on purpose, so the answer is a sort rather
        // than the order the rows were inserted in.
        await FillAsync(application, ("The middle one", 2), ("The oldest", 3), ("The newest", 1));

        var page = await ReadAsync(client, page: 1);

        Assert.Equal(
            ["The newest", "The middle one", "The oldest"],
            page.Videos.Select(video => video.Title));
    }

    /// <summary>
    /// ADR 0036: what is worth linking to is in the address, which for a grid is
    /// where in it the user is. So the page is a parameter, and asking for it
    /// twice answers the same — which is the whole of a reload landing where it
    /// left off.
    /// </summary>
    [Fact]
    public async Task A_page_is_in_the_address_and_answers_the_same_twice()
    {
        await using var application = new FabApplication();

        using var client = await application.SignedInClientAsync();

        await FillAsync(
            application,
            [.. Enumerable.Range(1, 60).Select(number => ($"Video {number}", 61 - number))]);

        var third = await ReadAsync(client, page: 3);
        var again = await ReadAsync(client, page: 3);

        Assert.Equal(3, third.Page);
        Assert.Equal(60, third.Total);

        // Twenty-four to a page, so the third holds the remaining twelve.
        Assert.Equal(12, third.Videos.Count);

        Assert.Equal(
            again.Videos.Select(video => video.Title),
            third.Videos.Select(video => video.Title));
    }

    /// <summary>
    /// ADR 0027 has the library grid never read the library; the counterpart
    /// here is that a browse grid never reads prdb. Asserted against a socket
    /// that refuses everything, so a request would fail loudly rather than being
    /// counted somewhere.
    /// </summary>
    [Fact]
    public async Task The_surface_makes_no_request_to_prdb()
    {
        var prdb = new RefusesEverything();

        await using var application = new FabApplication()
            .Answering(FabTransports.Prdb, prdb);

        using var client = await application.SignedInClientAsync();

        await FillAsync(application, ("A video", 1));

        var page = await ReadAsync(client, page: 1);

        Assert.Single(page.Videos);
        Assert.Equal(0, prdb.Requests);
    }

    [Fact]
    public async Task New_since_the_previous_visit_advances_only_after_the_loaded_page_is_observed()
    {
        await using var application = new FabApplication();
        using var firstBrowser = await application.SignedInClientAsync();
        using var secondBrowser = await application.SignedInClientAsync();
        await FillAsync(application, ("Already here", 2));

        var loaded = await ReadAsync(firstBrowser, page: 1);
        Assert.Equal(1, loaded.NewCount);

        using var observed = await firstBrowser.PostAsJsonAsync(
            "/api/catalogue/whats-new/observed",
            new { videoId = loaded.CheckpointVideoId, createdAt = loaded.CheckpointCreatedAt },
            TestContext.Current.CancellationToken);
        observed.EnsureSuccessStatusCode();

        Assert.Equal(0, (await ReadAsync(secondBrowser, page: 1)).NewCount);
        await FillAsync(application, ("New arrival", 1));
        Assert.Equal(1, (await ReadAsync(secondBrowser, page: 1)).NewCount);
    }

    /// <summary>
    /// The filtered views leave Videos out, so they say how many are new
    /// without counting as having seen them.
    /// </summary>
    [Fact]
    public async Task Arrivals_count_from_the_checkpoint_and_do_not_move_it()
    {
        await using var application = new FabApplication();
        using var client = await application.SignedInClientAsync();
        await FillAsync(application, ("Older", 3), ("Already here", 2));

        // Nothing to count from yet: the whole catalogue is not news.
        var before = await ArrivalsAsync(client);
        Assert.False(before.Started);
        Assert.Equal(0, before.NewCount);

        using var started = await client.PostAsJsonAsync(
            "/api/catalogue/whats-new/observed",
            new { videoId = before.NewestVideoId, createdAt = before.NewestCreatedAt },
            TestContext.Current.CancellationToken);
        started.EnsureSuccessStatusCode();
        await FillAsync(application, ("New arrival", 1));

        Assert.Equal(new Arrivals(1, true, null, null), await ArrivalsAsync(client));
        Assert.Equal(new Arrivals(1, true, null, null), await ArrivalsAsync(client));
    }

    [Fact]
    public async Task Cards_distinguish_ready_inspection_wanted_outstanding_and_held_states()
    {
        await using var application = new FabApplication();
        using var client = await application.SignedInClientAsync();
        await FillAsync(
            application,
            ("Ready", 1),
            ("Needs inspection", 2),
            ("Held", 3),
            ("Processing", 4));

        var outstandingDownloadId = Guid.CreateVersion7();
        var processingDownloadId = Guid.CreateVersion7();

        await using (var scope = application.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var videos = await context.CatalogueVideos.ToDictionaryAsync(
                row => row.Title,
                TestContext.Current.CancellationToken);
            var indexer = new IndexerRow
            {
                Id = Guid.NewGuid(),
                Name = "Fixture",
                Url = "https://indexer.invalid/api",
                ApiKey = "fixture",
                Categories = "Adult",
                LastVerdict = IndexerConnectionOutcome.Saved,
                Rank = 1,
            };
            context.Indexers.Add(indexer);
            context.Releases.AddRange(
                Release(videos["Ready"].Id, indexer.Id, "ready.2160p", password: null, scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow()),
                Release(videos["Needs inspection"].Id, indexer.Id, "blocked.1080p", password: "1", scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow()),
                Release(videos["Held"].Id, indexer.Id, "held.720p", password: null, scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow()));
            context.WantedVideos.Add(new WantedVideoRow { VideoId = videos["Held"].Id, SinceAt = Noon });
            context.Downloads.Add(new DownloadRow
            {
                Id = outstandingDownloadId,
                VideoId = videos["Held"].PrdbId,
                IndexerId = indexer.Id,
                DerivedReleaseId = "held",
                SubmittedName = "held",
                State = DownloadState.Outstanding,
                SubmissionState = DownloadSubmissionState.Unknown,
                OutstandingSince = Noon,
                OriginIsPerson = true,
                CreatedAt = Noon,
            });
            context.Downloads.Add(new DownloadRow
            {
                Id = processingDownloadId,
                VideoId = videos["Processing"].PrdbId,
                IndexerId = indexer.Id,
                DerivedReleaseId = "processing",
                SubmittedName = "processing",
                State = DownloadState.Completed,
                OutstandingSince = Noon,
                OriginIsPerson = true,
                CreatedAt = Noon,
            });
            context.LibraryEntries.Add(new LibraryEntryRow
            {
                VideoId = videos["Held"].PrdbId,
                EntryDirectory = "/library/held",
                FiledAt = Noon,
            });
            context.VideoFiles.Add(new VideoFileRow
            {
                Id = Guid.CreateVersion7(),
                LibraryEntryVideoId = videos["Held"].PrdbId,
                FiledPath = "/library/held/video.mkv",
                QualityLabel = "1080p",
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var cards = (await ReadAsync(client, page: 1)).Videos.ToDictionary(card => card.Title);
        Assert.True(cards["Ready"].DownloadReady);
        Assert.Equal("Ready", cards["Ready"].Availability);
        Assert.Equal("2160p", cards["Ready"].BestAvailableQuality);
        Assert.Null(cards["Needs inspection"].BestAvailableQuality);
        Assert.Equal("ReleasesNeedInspection", cards["Needs inspection"].Availability);
        Assert.True(cards["Held"].Wanted);
        Assert.True(cards["Held"].Outstanding);
        Assert.Equal(outstandingDownloadId, cards["Held"].ActiveDownloadId);
        Assert.Equal("Outstanding", cards["Held"].ActiveDownloadState);
        Assert.Equal("Unknown", cards["Held"].ActiveSubmissionState);
        Assert.Equal(["1080p"], cards["Held"].HeldQualities);
        Assert.False(cards["Processing"].Outstanding);
        Assert.Equal(processingDownloadId, cards["Processing"].ActiveDownloadId);
        Assert.Equal("Completed", cards["Processing"].ActiveDownloadState);

        var heldId = cards["Held"].PrdbId;
        var processingId = cards["Processing"].PrdbId;
        var activity = await client.GetFromJsonAsync<Activity[]>(
            $"/api/catalogue/videos/activity?id={heldId}&id={processingId}&id={heldId}",
            TestContext.Current.CancellationToken);
        Assert.Collection(activity!,
            held =>
            {
                Assert.Equal(heldId, held.PrdbId);
                Assert.True(held.Wanted);
                Assert.Equal(outstandingDownloadId, held.ActiveDownloadId);
                Assert.Equal("Unknown", held.ActiveSubmissionState);
                Assert.Equal(["1080p"], held.HeldQualities);
                Assert.Equal("720p", held.BestAvailableQuality);
            },
            processing => Assert.Equal("Completed", processing.ActiveDownloadState));

        var library = await client.GetFromJsonAsync<Library>("/api/library", TestContext.Current.CancellationToken);
        Assert.Equal(outstandingDownloadId, Assert.Single(library!.Entries).ActiveDownloadId);
        var upgrades = await client.GetFromJsonAsync<Library>("/api/library?inProgress=true", TestContext.Current.CancellationToken);
        Assert.Equal(outstandingDownloadId, Assert.Single(upgrades!.Entries).ActiveDownloadId);
        var inProgress = await client.GetFromJsonAsync<Answer>("/api/catalogue/videos?filter=Outstanding", TestContext.Current.CancellationToken);
        Assert.Equal(["Held", "Processing"], inProgress!.Videos.Select(row => row.Title).Order());
    }

    [Theory]
    [InlineData(ArrivingFileState.AwaitingIdentification, ArrivingFileReason.Unidentified)]
    [InlineData(ArrivingFileState.AwaitingFiling, ArrivingFileReason.Duplicate)]
    [InlineData(ArrivingFileState.Filed, null)]
    public async Task Processing_continues_after_collection_until_filing_or_review(ArrivingFileState state, ArrivingFileReason? reason)
    {
        await using var application = new FabApplication();
        using var client = await application.SignedInClientAsync();
        await FillAsync(application, ("On the way", 1));
        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var video = await context.CatalogueVideos.SingleAsync(TestContext.Current.CancellationToken);
        var download = new DownloadRow
        {
            Id = Guid.CreateVersion7(),
            VideoId = video.PrdbId,
            IndexerId = Guid.NewGuid(),
            DerivedReleaseId = "collected",
            SubmittedName = "collected",
            State = DownloadState.Collected,
            OutstandingSince = Noon,
            CreatedAt = Noon,
        };
        context.Downloads.Add(download);
        var fileId = Guid.CreateVersion7();
        context.ArrivingFiles.Add(new ArrivingFileRow
        {
            Id = fileId,
            DownloadId = download.Id,
            SourcePath = "/downloads/video.mkv",
            State = ArrivingFileState.AwaitingIdentification,
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var card = Assert.Single((await ReadAsync(client, 1)).Videos);
        Assert.Equal("Collected", card.ActiveDownloadState);
        Assert.Equal(download.Id, card.ActiveDownloadId);
        var available = await client.GetFromJsonAsync<Answer>("/api/catalogue/videos?filter=Available",
            TestContext.Current.CancellationToken);
        Assert.Empty(available!.Videos);

        await context.ArrivingFiles.ExecuteUpdateAsync(
            update => update.SetProperty(row => row.State, state).SetProperty(row => row.Reason, reason),
            TestContext.Current.CancellationToken);
        var activity = await client.GetFromJsonAsync<Activity[]>(
            $"/api/catalogue/videos/activity?id={video.PrdbId}", TestContext.Current.CancellationToken);
        var updated = Assert.Single(activity!);
        Assert.Null(updated.ActiveDownloadId);
        if (reason is null)
        {
            Assert.Null(updated.DownloadProblem);
            return;
        }
        Assert.Equal(fileId, updated.DownloadProblem?.ReviewEntryId);
        Assert.Equal(reason.ToString(), updated.DownloadProblem?.Reason);
        var queue = await client.GetFromJsonAsync<Review>($"/api/review-queue?file={fileId}", TestContext.Current.CancellationToken);
        Assert.Equal(fileId, Assert.Single(queue!.Entries).Id);
    }

    [Fact]
    public async Task A_newer_attempt_supersedes_a_failure_and_a_local_review_can_be_opened_without_a_download()
    {
        await using var application = new FabApplication();
        using var client = await application.SignedInClientAsync();
        await FillAsync(application, ("Retry", 1));
        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var token = TestContext.Current.CancellationToken;
        var video = await context.CatalogueVideos.SingleAsync(token);
        var failed = new DownloadRow
        {
            Id = Guid.CreateVersion7(),
            VideoId = video.PrdbId,
            IndexerId = Guid.NewGuid(),
            DerivedReleaseId = "first",
            SubmittedName = "first",
            State = DownloadState.Failed,
            Cause = DownloadCause.Vanished,
            OutstandingSince = Noon,
            CreatedAt = Noon,
        };
        context.Downloads.Add(failed);
        await context.SaveChangesAsync(token);
        var card = Assert.Single((await ReadAsync(client, 1)).Videos);
        Assert.Equal(failed.Id, card.DownloadProblem?.DownloadId);
        Assert.Equal("Vanished", card.DownloadProblem?.Cause);
        context.Downloads.Add(new DownloadRow
        {
            Id = Guid.CreateVersion7(),
            VideoId = video.PrdbId,
            IndexerId = failed.IndexerId,
            DerivedReleaseId = "next",
            SubmittedName = "next",
            State = DownloadState.Collected,
            OutstandingSince = Noon.AddMinutes(1),
            CreatedAt = Noon.AddMinutes(1),
        });
        await context.SaveChangesAsync(token);
        Assert.Null(Assert.Single((await ReadAsync(client, 1)).Videos).DownloadProblem);
        var fileId = Guid.CreateVersion7();
        context.ArrivingFiles.Add(new ArrivingFileRow
        {
            Id = fileId,
            VideoId = video.PrdbId,
            SourcePath = "/imports/review.mkv",
            State = ArrivingFileState.AwaitingIdentification,
            Reason = ArrivingFileReason.Unidentified,
        });
        await context.SaveChangesAsync(token);
        Assert.Equal(fileId, Assert.Single((await ReadAsync(client, 1)).Videos).DownloadProblem?.ReviewEntryId);
        var queue = await client.GetFromJsonAsync<Review>($"/api/review-queue?file={fileId}", token);
        Assert.Equal(fileId, Assert.Single(queue!.Entries).Id);
        var another = await client.GetFromJsonAsync<Review>($"/api/review-queue?file={Guid.NewGuid()}", token);
        Assert.Empty(another!.Entries);
    }

    [Fact]
    public async Task Activity_is_an_authenticated_bounded_local_read()
    {
        var prdb = new RefusesEverything();
        await using var application = new FabApplication().Answering(FabTransports.Prdb, prdb);
        using var client = await application.SignedInClientAsync();
        using var anonymous = application.CreateClient();
        var query = "/api/catalogue/videos/activity?" + string.Join('&',
            Enumerable.Range(0, 48).Select(_ => $"id={Guid.NewGuid()}"));

        using var denied = await anonymous.GetAsync(query, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var empty = await client.GetAsync("/api/catalogue/videos/activity", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        using var oversized = await client.GetAsync($"{query}&id={Guid.NewGuid()}", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, oversized.StatusCode);
        var activity = await client.GetFromJsonAsync<Activity[]>(query, TestContext.Current.CancellationToken);
        Assert.Equal(48, activity!.Length);
        Assert.Equal(0, prdb.Requests);
    }

    /// <summary>
    /// A card whose video publishes no image. ADR 0030 answers nothing, and the
    /// grid draws the frame it was going to draw anyway — the layout is the box,
    /// not the picture.
    /// </summary>
    [Fact]
    public async Task A_video_with_no_image_answers_nothing_rather_than_failing()
    {
        await using var application = new FabApplication();

        using var client = await application.SignedInClientAsync();

        await FillAsync(application, ("A video with no artwork", 1));

        var page = await ReadAsync(client, page: 1);

        using var artwork = await client.GetAsync(
            $"/api/artwork/{page.Videos[0].Id}",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, artwork.StatusCode);
    }

    /// <summary>
    /// ADR 0010: everything is behind the password unless it says otherwise, and
    /// this does not say otherwise.
    /// </summary>
    [Fact]
    public async Task The_surface_is_behind_the_password()
    {
        await using var application = new FabApplication();

        using var client = application.CreateClient();

        using var answer = await client.GetAsync(
            "/api/catalogue/whats-new",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
    }

    private static async Task<Arrivals> ArrivalsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Arrivals>(
            "/api/catalogue/whats-new/arrivals",
            TestContext.Current.CancellationToken))!;

    private static async Task<Answer> ReadAsync(HttpClient client, int page)
    {
        using var answer = await client.GetAsync(
            $"/api/catalogue/whats-new?page={page}",
            TestContext.Current.CancellationToken);

        answer.EnsureSuccessStatusCode();

        return (await answer.Content.ReadFromJsonAsync<Answer>(TestContext.Current.CancellationToken))!;
    }

    /// <summary>
    /// Catalogue rows written straight. What is under test is the order a page
    /// comes back in, and a fixture that spent a prdb request per row would say
    /// nothing more about it.
    /// </summary>
    private static async Task FillAsync(
        FabApplication application,
        params (string Title, int DaysOld)[] videos)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();

        foreach (var (title, daysOld) in videos)
        {
            context.CatalogueVideos.Add(new CatalogueVideoRow
            {
                PrdbId = Guid.NewGuid(),
                Title = title,
                CreatedAtUtc = Noon.AddDays(-daysOld),
                UpdatedAtUtc = Noon.AddDays(-daysOld),
            });
        }

        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static ReleaseRow Release(long videoId, Guid indexerId, string identity, string? password, DateTimeOffset identifiedAt) => new()
    {
        IndexerId = indexerId,
        DerivedReleaseId = identity,
        RawGuid = identity,
        Title = identity,
        NormalisedTitle = identity,
        Categories = "[]",
        DownloadUrl = "https://indexer.invalid/nzb",
        FirstSeenAt = Noon,
        IdentificationState = IdentificationState.Matched,
            LastIdentifiedAt = identifiedAt,
        VideoId = videoId,
        Confidence = IdentificationConfidence.Exact,
        MatchedBy = IdentificationRung.ReleaseName,
        Password = password,
    };

    private sealed record Arrivals(int NewCount, bool Started, long? NewestVideoId, DateTimeOffset? NewestCreatedAt);

    private sealed record Card(
        long Id,
        Guid PrdbId,
        string Title,
        string? Site,
        DateOnly? ReleaseDate,
        bool DownloadReady,
        bool Wanted,
        bool Outstanding,
        IReadOnlyList<string>? HeldQualities,
        string Availability,
        Guid? ActiveDownloadId,
        string? ActiveDownloadState,
        string? ActiveSubmissionState,
        Problem? DownloadProblem,
        string? BestAvailableQuality);

    private sealed record Activity(Guid PrdbId, bool Wanted, string[] HeldQualities, Guid? ActiveDownloadId,
        string? ActiveDownloadState, string? ActiveSubmissionState, Problem? DownloadProblem, string? BestAvailableQuality);
    private sealed record Problem(Guid? DownloadId, string? Cause, Guid? ReviewEntryId, string? Reason);
    private sealed record Review(IReadOnlyList<ReviewFile> Entries);
    private sealed record ReviewFile(Guid Id);
    private sealed record Library(IReadOnlyList<LibraryCard> Entries);
    private sealed record LibraryCard(Guid? ActiveDownloadId);

    private sealed record Answer(
        IReadOnlyList<Card> Videos,
        int Page,
        int PageSize,
        int Total,
        int NewCount,
        long? CheckpointVideoId,
        DateTimeOffset? CheckpointCreatedAt);

    /// <summary>
    /// A socket that answers nothing. ADR 0042 puts the fake here rather than at
    /// an interface, so a request that should not have been made fails where it
    /// would really be made.
    /// </summary>
    private sealed class RefusesEverything : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests++;

            throw new HttpRequestException("Nothing here may reach prdb.");
        }
    }
}
