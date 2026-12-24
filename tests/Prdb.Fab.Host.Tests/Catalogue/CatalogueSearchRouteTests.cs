using System.Net.Http.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Connections;
using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Sync;
using Prdb.Fab.Infrastructure.Persistence;

using Xunit;

namespace Prdb.Fab.Host.Tests.Catalogue;

/// <summary>The top-level Search surface is a local, linkable acquisition view.</summary>
public sealed class CatalogueSearchRouteTests
{
    private static readonly DateTimeOffset Noon = new(2026, 8, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task The_default_is_available_to_acquire_with_newest_release_first()
    {
        await using var application = new FabApplication();
        using var client = await application.SignedInClientAsync();
        await SeedAsync(application);

        var page = await ReadAsync(client, string.Empty);

        Assert.Equal(
            ["Newest available", "Ready scene", "Wanted scene", "Old available", "Undated available"],
            page.Videos.Select(video => video.Title));
    }

    [Theory]
    [InlineData("filter=DownloadReady", "Ready scene")]
    [InlineData("filter=NeedsSearch", "Newest available,Old available,Undated available,Wanted scene")]
    [InlineData("filter=Wanted", "Wanted scene")]
    [InlineData("filter=Held", "Held scene")]
    [InlineData("filter=Outstanding", "Outstanding scene")]
    public async Task Status_filters_select_the_population_before_paging(string query, string expected)
    {
        await using var application = new FabApplication();
        using var client = await application.SignedInClientAsync();
        await SeedAsync(application);

        var page = await ReadAsync(client, query + "&sort=TitleAscending");

        Assert.Equal(expected.Split(','), page.Videos.Select(video => video.Title));
    }

    /// <summary>
    /// What the filter returns has to be what its card can do. Each of these
    /// Videos has a usable Release in the cache and no Download to offer: one
    /// answer has lapsed, one Video is held, and one is being processed.
    /// </summary>
    [Fact]
    public async Task Download_ready_returns_only_Videos_whose_card_offers_a_Download()
    {
        await using var application = new FabApplication();
        using var client = await application.SignedInClientAsync();
        await SeedAsync(application);

        await using (var scope = application.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
            var videos = await context.CatalogueVideos.ToDictionaryAsync(
                row => row.Title, TestContext.Current.CancellationToken);
            var indexer = await context.Indexers.SingleAsync(TestContext.Current.CancellationToken);
            context.Releases.AddRange(
                Release(indexer.Id, videos["Old available"].Id, "lapsed", now - RecentWindow.RevalidateAfter),
                Release(indexer.Id, videos["Held scene"].Id, "held", now),
                Release(indexer.Id, videos["Wanted scene"].Id, "processing", now));
            context.Downloads.Add(new DownloadRow
            {
                Id = Guid.CreateVersion7(),
                VideoId = videos["Wanted scene"].PrdbId,
                IndexerId = indexer.Id,
                DerivedReleaseId = "completed",
                SubmittedName = "Wanted.Scene",
                State = DownloadState.Completed,
                OutstandingSince = Noon,
                CreatedAt = Noon,
                OriginIsPerson = true,
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var ready = await ReadAsync(client, "filter=DownloadReady&sort=TitleAscending");
        var needsSearch = await ReadAsync(client, "filter=NeedsSearch&sort=TitleAscending");

        Assert.Equal(["Ready scene"], ready.Videos.Select(video => video.Title));
        Assert.Equal(1, ready.Total);
        Assert.Equal(
            ["Newest available", "Old available", "Undated available"],
            needsSearch.Videos.Select(video => video.Title));
    }

    [Fact]
    public async Task Sorts_include_prdb_recency_title_and_search_relevance()
    {
        await using var application = new FabApplication();
        using var client = await application.SignedInClientAsync();
        await SeedAsync(application);

        var recentlyAdded = await ReadAsync(client, "filter=All&sort=CreatedDescending");
        var reverseTitle = await ReadAsync(client, "filter=All&sort=TitleDescending");
        var relevant = await ReadAsync(client, "filter=All&search=Ready%20scene&sort=Relevance");

        Assert.Equal("Undated available", recentlyAdded.Videos[0].Title);
        Assert.Equal("Wanted scene", reverseTitle.Videos[0].Title);
        Assert.Equal("Ready scene", relevant.Videos[0].Title);
    }

    /// <summary>
    /// A title order reads ADR 0025's comparison form rather than the title.
    /// </summary>
    /// <remarks>
    /// The shared seed cannot tell the two apart: every title in it begins with
    /// a capital, and SQLite's BINARY collation agrees with a case-insensitive
    /// order on those. Under BINARY this seed comes back as "Banana", "Cherry",
    /// "apple", "zebra" — every lower-cased title after every upper-cased one.
    /// </remarks>
    [Fact]
    public async Task A_title_order_reads_the_comparison_form_and_not_the_title()
    {
        await using var application = new FabApplication();
        using var client = await application.SignedInClientAsync();
        await SeedTitlesAsync(application, "apple scene", "Banana scene", "Cherry scene", "zebra scene");

        var ascending = await ReadAsync(client, "filter=All&sort=TitleAscending");
        var descending = await ReadAsync(client, "filter=All&sort=TitleDescending");

        Assert.Equal(
            ["apple scene", "Banana scene", "Cherry scene", "zebra scene"],
            ascending.Videos.Select(video => video.Title));
        Assert.Equal(
            ["zebra scene", "Cherry scene", "Banana scene", "apple scene"],
            descending.Videos.Select(video => video.Title));
    }

    [Fact]
    public async Task Favourites_combine_sites_and_actors_before_counting_and_paging_without_duplicates()
    {
        await using var application = new FabApplication();
        using var client = await application.SignedInClientAsync();
        await SeedAsync(application);
        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var site = new CatalogueSiteRow { PrdbId = Guid.NewGuid(), Title = "Favourite Site" };
        var actor = new CatalogueActorRow { PrdbId = Guid.NewGuid(), Name = "Favourite Actor" };
        context.CatalogueSites.Add(site);
        context.CatalogueActors.Add(actor);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        context.FavouriteSites.Add(new FavouriteSiteRow { SiteId = site.Id, SinceAt = Noon });
        context.FavouriteActors.Add(new FavouriteActorRow { ActorId = actor.Id, SinceAt = Noon });
        var ready = await context.CatalogueVideos.SingleAsync(v => v.Title == "Ready scene", TestContext.Current.CancellationToken);
        var old = await context.CatalogueVideos.SingleAsync(v => v.Title == "Old available", TestContext.Current.CancellationToken);
        ready.SiteId = site.Id;
        context.CatalogueVideoActors.AddRange(
            new CatalogueVideoActorRow { VideoId = ready.Id, ActorId = actor.Id },
            new CatalogueVideoActorRow { VideoId = old.Id, ActorId = actor.Id });
        for (var index = 0; index < 24; index++)
        {
            var video = Video($"Favourite {index:00}", null, 1);
            video.SiteId = site.Id;
            context.CatalogueVideos.Add(video);
        }
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var first = await ReadAsync(client, "filter=All&favouritesOnly=true&sort=TitleAscending");
        var second = await ReadAsync(client, "filter=All&favouritesOnly=true&sort=TitleAscending&page=2");
        var available = await ReadAsync(client, "filter=DownloadReady&favouritesOnly=true");
        var search = await ReadAsync(client, "filter=All&favouritesOnly=true&search=Old");

        Assert.Equal(26, first.Total);
        Assert.Equal(24, first.Videos.Count);
        Assert.Equal(["Old available", "Ready scene"], second.Videos.Select(video => video.Title));
        Assert.Equal(["Ready scene"], available.Videos.Select(video => video.Title));
        Assert.Equal(["Old available"], search.Videos.Select(video => video.Title));
    }

    private static async Task<Page> ReadAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<Page>(
            "/api/catalogue/videos" + (query.Length > 0 ? $"?{query}" : string.Empty),
            TestContext.Current.CancellationToken))!;

    private static async Task SeedAsync(FabApplication application)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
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

        var newest = Video("Newest available", new DateOnly(2026, 8, 29), 6);
        var ready = Video("Ready scene", new DateOnly(2026, 8, 20), 5);
        var wanted = Video("Wanted scene", new DateOnly(2026, 8, 18), 4);
        var old = Video("Old available", new DateOnly(2024, 1, 2), 3);
        var undated = Video("Undated available", null, 9);
        var held = Video("Held scene", new DateOnly(2026, 8, 28), 8);
        var outstanding = Video("Outstanding scene", new DateOnly(2026, 8, 27), 7);
        context.CatalogueVideos.AddRange(newest, ready, wanted, old, undated, held, outstanding);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        context.WantedVideos.Add(new WantedVideoRow { VideoId = wanted.Id, SinceAt = Noon });
        context.Releases.Add(Release(
            indexer.Id,
            ready.Id,
            "ready",
            scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow()));
        context.LibraryEntries.Add(new LibraryEntryRow
        {
            VideoId = held.PrdbId,
            EntryDirectory = "/library/held",
            FiledAt = Noon,
        });
        context.VideoFiles.Add(new VideoFileRow
        {
            Id = Guid.CreateVersion7(),
            LibraryEntryVideoId = held.PrdbId,
            FiledPath = "/library/held/video.mkv",
            QualityLabel = "1080p",
        });
        context.Downloads.Add(new DownloadRow
        {
            Id = Guid.CreateVersion7(),
            VideoId = outstanding.PrdbId,
            IndexerId = indexer.Id,
            DerivedReleaseId = "outstanding",
            SubmittedName = "Outstanding.Scene",
            State = DownloadState.Outstanding,
            OutstandingSince = Noon,
            CreatedAt = Noon,
            OriginIsPerson = true,
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static ReleaseRow Release(Guid indexerId, long videoId, string identity, DateTimeOffset identifiedAt) => new()
    {
        IndexerId = indexerId,
        DerivedReleaseId = identity,
        RawGuid = identity,
        Title = identity,
        NormalisedTitle = identity,
        Categories = "[]",
        DownloadUrl = $"https://indexer.invalid/{identity}.nzb",
        IdentificationState = IdentificationState.Matched,
        LastIdentifiedAt = identifiedAt,
        Confidence = IdentificationConfidence.Exact,
        VideoId = videoId,
    };

    /// <summary>Undated Videos with nothing about them but their titles.</summary>
    private static async Task SeedTitlesAsync(FabApplication application, params string[] titles)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        context.CatalogueVideos.AddRange(
            titles.Select((title, place) => Video(title, released: null, createdDay: place + 1)));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static CatalogueVideoRow Video(string title, DateOnly? released, int createdDay) => new()
    {
        PrdbId = Guid.NewGuid(),
        Title = title,
        NormalisedTitle = title.ToLowerInvariant(),
        ReleaseDate = released,
        CreatedAtUtc = new DateTimeOffset(2026, 8, createdDay, 12, 0, 0, TimeSpan.Zero),
        UpdatedAtUtc = Noon,
    };

    private sealed record Card(string Title);
    private sealed record Page(IReadOnlyList<Card> Videos, int Total);
}
