using System.Net;
using System.Net.Http.Json;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Filing;
using Prdb.Fab.Infrastructure.Persistence;

using Xunit;

namespace Prdb.Fab.Host.Tests.Dashboard;

public sealed class DashboardRouteTests
{
    // Keep the cookie valid for the real HTTP client. Freeze the application
    // at noon so the test rows cannot straddle midnight by accident.
    private static readonly DateTimeOffset Now = new(DateTime.UtcNow.Date.AddHours(12), TimeSpan.Zero);

    [Fact]
    public async Task The_overview_is_private_and_an_empty_installation_still_has_seven_days()
    {
        await using var application = new FabApplication().WithTime(new FakeTimeProvider(Now));
        using var visitor = application.CreateClient();
        using var response = await visitor.GetAsync("/api/dashboard", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var counts = await visitor.GetAsync("/api/dashboard/counts", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, counts.StatusCode);

        using var client = await application.SignedInClientAsync();
        var page = await ReadAsync(client);

        Assert.Equal(0, page.Wanted);
        Assert.Equal(0, page.HeldWanted);
        Assert.Equal(0, page.Outstanding);
        Assert.Equal(0, page.AwaitingCollection);
        Assert.Equal(0, page.WaitingForReview);
        Assert.Empty(page.Recent);
        Assert.Empty(page.ActiveDownloads);
        Assert.Equal(7, page.DownloadsByDay.Count);
        Assert.All(page.DownloadsByDay, day => Assert.Equal(0, day.Count));
    }

    [Fact]
    public async Task The_week_counts_local_attempts_by_creation_day_and_separates_collection_from_submission()
    {
        await using var application = new FabApplication().WithTime(new FakeTimeProvider(Now));
        using var client = await application.SignedInClientAsync();
        var first = new DateTimeOffset(Now.UtcDateTime.Date.AddDays(-6), TimeSpan.Zero);
        await using (var scope = application.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var video = Video("An active Video");
            context.CatalogueVideos.Add(video);
            context.Downloads.AddRange(
                Attempt(video, first.AddTicks(-1), DownloadState.Failed),
                Attempt(video, first, DownloadState.Collected),
                Attempt(video, first.AddDays(1).AddTicks(-1), DownloadState.Abandoned),
                Attempt(video, first.AddDays(1), DownloadState.Failed),
                Attempt(video, first.AddDays(2).ToOffset(TimeSpan.FromHours(-5)), DownloadState.Completed),
                Attempt(video, Now.AddMinutes(-1), DownloadState.Outstanding, DownloadSubmissionState.Unknown),
                Attempt(video, Now, DownloadState.Outstanding, DownloadSubmissionState.Pending),
                Attempt(video, Now.AddMinutes(1), DownloadState.Failed));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var page = await ReadAsync(client);
        Assert.Equal(2, page.Outstanding);
        Assert.Equal(new Counts(2, 0), await ReadCountsAsync(client));
        Assert.Equal(1, page.AwaitingCollection);
        Assert.Equal(["Pending", "Unknown"], page.ActiveDownloads.Select(item => item.SubmissionState));
        Assert.All(page.ActiveDownloads, item => Assert.Equal("An active Video", item.Title));
        Assert.Equal([2, 1, 1, 0, 0, 0, 2], page.DownloadsByDay.Select(day => day.Count));
        Assert.Equal(DateOnly.FromDateTime(first.UtcDateTime), page.DownloadsByDay[0].Date);
        Assert.Equal(DateOnly.FromDateTime(Now.UtcDateTime), page.DownloadsByDay[^1].Date);
    }

    [Fact]
    public async Task Each_Wanted_Video_counts_once_and_only_decidable_reviews_count_as_waiting()
    {
        await using var application = new FabApplication().WithTime(new FakeTimeProvider(Now));
        using var client = await application.SignedInClientAsync();
        var held = Video("Latest arrival");
        await using (var scope = application.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.WantedVideos.AddRange(
                new WantedVideoRow { Video = held, SinceAt = Now },
                new WantedVideoRow { Video = Video("Missing"), SinceAt = Now });
            Hold(context, held, Now, "720p", "1080p");
            for (var index = 1; index <= 7; index++)
            {
                var other = Video($"Earlier {index}");
                context.CatalogueVideos.Add(other);
                Hold(context, other, Now.AddHours(-index), "720p");
                context.Downloads.Add(Attempt(other, Now.AddHours(-index), DownloadState.Outstanding));
            }

            context.ArrivingFiles.AddRange(
                Arrival(ArrivingFileReason.Unidentified, held.PrdbId),
                Arrival(ArrivingFileReason.Duplicate, held.PrdbId),
                Arrival(ArrivingFileReason.Unidentified, null),
                Arrival(ArrivingFileReason.UnreadableQuality, held.PrdbId),
                Arrival(null, null));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var page = await ReadAsync(client);
        Assert.Equal(2, page.Wanted);
        Assert.Equal(1, page.HeldWanted);
        Assert.Equal(2, page.WaitingForReview);
        Assert.Equal(new Counts(page.Outstanding, 2), await ReadCountsAsync(client));
        Assert.Equal(7, page.Outstanding);
        Assert.Equal(5, page.ActiveDownloads.Count);
        Assert.Equal(6, page.Recent.Count);
        Assert.Equal(held.PrdbId, page.Recent[0].VideoId);
        Assert.Equal(held.Id, page.Recent[0].ArtworkId);
        Assert.Equal(["1080p", "720p"], page.Recent[0].Qualities);
        Assert.Equal("Earlier 5", page.Recent[^1].Title);
    }

    private sealed record Counts(int Outstanding, int WaitingForReview);

    private static async Task<Counts> ReadCountsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Counts>("/api/dashboard/counts", TestContext.Current.CancellationToken))!;

    private static async Task<Overview> ReadAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Overview>("/api/dashboard", TestContext.Current.CancellationToken))!;

    private static CatalogueVideoRow Video(string title) => new()
    {
        PrdbId = Guid.NewGuid(), Title = title, NormalisedTitle = title.ToLowerInvariant(),
        CreatedAtUtc = Now, UpdatedAtUtc = Now,
    };

    private static DownloadRow Attempt(CatalogueVideoRow video, DateTimeOffset at, DownloadState state,
        DownloadSubmissionState submission = DownloadSubmissionState.Submitted) => new()
    {
        Id = Guid.NewGuid(), VideoId = video.PrdbId, IndexerId = Guid.NewGuid(),
        DerivedReleaseId = Guid.NewGuid().ToString(), SubmittedName = video.Title,
        CreatedAt = at, OutstandingSince = at, State = state, SubmissionState = submission,
    };

    private static void Hold(FabDbContext context, CatalogueVideoRow video, DateTimeOffset at, params string[] qualities)
    {
        context.LibraryEntries.Add(new LibraryEntryRow { VideoId = video.PrdbId, FiledAt = at, EntryDirectory = "/library/" + video.Title });
        foreach (var quality in qualities)
        {
            context.VideoFiles.Add(new VideoFileRow
            {
                Id = Guid.NewGuid(), LibraryEntryVideoId = video.PrdbId, QualityLabel = quality,
                FiledPath = $"/library/{video.Title}/{quality}.mkv",
            });
        }
    }

    private static ArrivingFileRow Arrival(ArrivingFileReason? reason, Guid? videoId) => new()
    {
        Id = Guid.NewGuid(), VideoId = videoId, Reason = reason, SourcePath = $"/downloads/{Guid.NewGuid()}.mkv",
    };

    private sealed record Overview(int Outstanding, int AwaitingCollection, IReadOnlyList<Active> ActiveDownloads,
        int WaitingForReview, int Wanted, int HeldWanted, IReadOnlyList<Recent> Recent, IReadOnlyList<Day> DownloadsByDay);
    private sealed record Active(string Title, string SubmissionState);
    private sealed record Recent(Guid VideoId, long ArtworkId, string Title, IReadOnlyList<string> Qualities);
    private sealed record Day(DateOnly Date, int Count);
}
