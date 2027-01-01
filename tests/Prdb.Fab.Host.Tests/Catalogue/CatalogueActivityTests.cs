using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.Sync;

using Xunit;

namespace Prdb.Fab.Host.Tests.Catalogue;

public sealed class CatalogueActivityTests
{
    private static readonly DateTimeOffset Today = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Fans_are_selected_by_platform_before_paging_and_preserve_the_video_card_links()
    {
        await using var app = new FabApplication().WithTime(new FakeTimeProvider(Today.AddHours(12)));
        using var client = await app.SignedInClientAsync();
        var (site, actor) = await SeedAsync(app);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        for (var i = 0; i < 25; i++)
            db.Add(Video($"Extra {i:D2}", site.Id, 30, 30));
        await db.SaveChangesAsync(Token);

        const string fans = "videos?filter=All&sort=TitleAscending&platform=Fans&favouritesOnly=true";
        var first = await GetAsync<VideoPage>(client, fans);
        var second = await GetAsync<VideoPage>(client, fans + "&page=2");
        Assert.Equal(24, first.Videos.Count);
        Assert.Equal(first.Total, first.Videos.Concat(second.Videos).Select(v => v.PrdbId).Distinct().Count());
        Assert.DoesNotContain(first.Videos.Concat(second.Videos), v => v.Site == "OnlyFans by name");
        var card = Assert.Single((await GetAsync<VideoPage>(client, fans + "&search=Two credits")).Videos);
        Assert.Equal(site.PrdbId, card.SitePrdbId);
        Assert.Equal("OnlyFans", card.Platform);
        Assert.Equal(Today.AddHours(1), card.CreatedAtUtc);
        Assert.Equal(["Alex", "Mira"], card.Actors!.Select(a => a.Name));
        Assert.Contains(card.Actors!, a => a.PrdbId == actor.PrdbId);

        var typed = await GetAsync<VideoPage>(client, "videos?filter=All&platform=Fansly");
        Assert.Equal("Other platform", Assert.Single(typed.Videos).Title);
        var one = await GetAsync<ActorVideos>(client, $"actors/{actor.PrdbId}?platform=OnlyFans&date=Added");
        Assert.Equal("Two credits", one.Videos.Videos[0].Title);
        Assert.DoesNotContain(one.Videos.Videos, v => v.Title == "Other platform");
    }

    [Theory]
    [InlineData("sites", "Added")]
    [InlineData("actors", "Added")]
    [InlineData("sites", "Released")]
    [InlineData("actors", "Released")]
    public async Task Each_activity_link_opens_exactly_the_counted_videos_even_after_midnight(string directory, string date)
    {
        var clock = new FakeTimeProvider(Today.AddDays(1).AddSeconds(-1));
        await using var app = new FabApplication().WithTime(clock);
        using var client = await app.SignedInClientAsync();
        var (site, actor) = await SeedAsync(app);
        var query = $"date={date}&days=7&filter=Available&platform=Fans";
        var ranking = await GetAsync<CatalogueActivityPage>(client, $"whats-new/{directory}?{query}&favouritesOnly=true");
        var item = Assert.Single(ranking.Items);
        Assert.Equal(directory == "sites" ? site.PrdbId : actor.PrdbId, item.PrdbId);
        Assert.Equal(new DateOnly(2027, 1, 1), ranking.Through);
        Assert.Equal(item.VideoCount, item.DailyCounts.Sum());
        Assert.Equal(7, item.DailyCounts.Count);
        var extra = directory == "actors" ? 1 : 0;
        if (date == "Added")
        {
            Assert.Equal(2 + extra, item.VideoCount);
            Assert.Equal(1, item.PreviousCount);
            Assert.Equal([1, 0, 0, 0, 0, extra, 1], item.DailyCounts);
            Assert.Equal(Today.AddHours(1), item.LatestAddedAt);
            Assert.Null(item.LatestReleaseDate);
        }
        else
        {
            Assert.Equal(1 + extra, item.VideoCount);
            Assert.Equal(1, item.PreviousCount);
            Assert.Equal([0, 0, 0, 0, extra, 0, 1], item.DailyCounts);
            Assert.Equal(ranking.Through, item.LatestReleaseDate);
            Assert.Null(item.LatestAddedAt);
        }

        clock.Advance(TimeSpan.FromSeconds(2));
        var path = $"{directory}/{item.PrdbId}?{query}&through=2027-01-01";
        var grid = directory == "sites"
            ? (await GetAsync<SiteVideos>(client, path)).Videos
            : (await GetAsync<ActorVideos>(client, path)).Videos;
        Assert.Equal(item.VideoCount, grid.Total);
        Assert.Equal(item.VideoCount, grid.Videos.Count);
        Assert.Equal(date == "Added" ? "Two credits" : "Released today", grid.Videos[0].Title);
        if (directory == "sites") Assert.Equal(grid.Videos[0].Id, item.RepresentativeVideoId);
        else Assert.Null(item.RepresentativeVideoId);
    }

    [Fact]
    public async Task Trending_uses_positive_net_gain_over_the_preceding_equal_period()
    {
        await using var app = new FabApplication().WithTime(new FakeTimeProvider(Today.AddHours(12)));
        using var client = await app.SignedInClientAsync();
        var (site, _) = await SeedAsync(app);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var other = await db.CatalogueSites.SingleAsync(s => s.PlatformKey == "fansly", Token);
        db.AddRange(Video("Flat", site.Id, 8, 8), Video("Falling", site.Id, 9, 9),
            Video("Growing", other.Id, 3, 3));
        await db.SaveChangesAsync(Token);

        const string path = "whats-new/sites?platform=Fans&filter=Available";
        var all = await GetAsync<CatalogueActivityPage>(client, path);
        Assert.Equal(2, all.Total);
        var trend = Assert.Single((await GetAsync<CatalogueActivityPage>(client, path + "&trending=true")).Items);
        Assert.Equal(other.PrdbId, trend.PrdbId);
        Assert.Equal(2, trend.VideoCount);
        Assert.Equal(0, trend.PreviousCount);
        var today = await GetAsync<CatalogueActivityPage>(client, path + "&days=1");
        Assert.Equal(0, Assert.Single(today.Items).PreviousCount);
        var month = await GetAsync<CatalogueActivityPage>(client, path + "&days=30");
        Assert.All(month.Items, row => Assert.Equal(30, row.DailyCounts.Count));
    }

    [Fact]
    public async Task An_ignored_site_offers_only_held_videos_in_a_cross_site_count_and_its_scoped_grid()
    {
        await using var app = new FabApplication().WithTime(new FakeTimeProvider(Today.AddHours(12)));
        using var client = await app.SignedInClientAsync();
        var (site, _) = await SeedAsync(app);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        db.IgnoredSites.Add(new IgnoredSiteRow { SitePrdbId = site.PrdbId, Ignored = true });
        await db.SaveChangesAsync(Token);
        var item = Assert.Single((await GetAsync<CatalogueActivityPage>(client, "whats-new/sites?platform=OnlyFans")).Items);
        Assert.Equal(1, item.VideoCount);
        var scoped = await GetAsync<SiteVideos>(client, $"sites/{site.PrdbId}?days=7&date=Added");
        Assert.Equal("Held", Assert.Single(scoped.Videos.Videos).Title);
        var normal = await GetAsync<SiteVideos>(client, $"sites/{site.PrdbId}");
        Assert.True(normal.Videos.Total > 1);
    }

    [Fact]
    public async Task Invalid_ranges_are_rejected_and_activity_requires_sign_in()
    {
        await using var app = new FabApplication();
        using var anonymous = app.CreateClient();
        using var refused = await anonymous.GetAsync("/api/catalogue/whats-new/sites", Token);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        using var client = await app.SignedInClientAsync();
        foreach (var url in new[] { "whats-new/actors?days=2", "whats-new/sites?platform=99",
            $"actors/{Guid.NewGuid()}?days=30&through=0001-01-01", $"sites/{Guid.NewGuid()}?days=-1" })
        {
            using var response = await client.GetAsync("/api/catalogue/" + url, Token);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task Starting_the_same_site_twice_enqueues_one_fill_and_reads_never_start_one()
    {
        await using var app = new FabApplication().WithTime(new FakeTimeProvider(Today));
        using var client = await app.SignedInClientAsync();
        var (site, actor) = await SeedAsync(app);
        var path = $"sites/{site.PrdbId}";
        Assert.Null((await GetAsync<SiteVideos>(client, path)).Site.VideoLoad);
        await GetAsync<CatalogueActivityPage>(client, "whats-new/sites");
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        Assert.Empty(await db.SiteVideoLoadStates.ToListAsync(Token));

        async Task<CatalogueFillStart> StartAsync()
        {
            using var response = await client.PostAsync($"/api/catalogue/{path}/latest-videos", null, Token);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<CatalogueFillStart>(Json, Token))!;
        }

        var starts = await Task.WhenAll(StartAsync(), StartAsync());
        Assert.Single(starts, start => start.Outcome == CatalogueFillOutcome.Started);
        Assert.Single(starts, start => start.Outcome == CatalogueFillOutcome.AlreadyRunning);
        var load = (await GetAsync<SiteVideos>(client, path)).Site.VideoLoad;
        Assert.True(load!.Active);
        Assert.Equal(500, load.Limit);
        Assert.Equal(0, load.VideosSeen);
        Assert.Null((await GetAsync<ActorVideos>(client, $"actors/{actor.PrdbId}")).Actor.VideoLoad);
        Assert.Single(await db.Routines.Where(r => r.Name == SiteVideoLoadRoutine.RoutineName).ToListAsync(Token));

        using var missing = await client.PostAsync($"/api/catalogue/sites/{Guid.NewGuid()}/latest-videos", null, Token);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var anonymous = app.CreateClient();
        using var refused = await anonymous.PostAsync($"/api/catalogue/{path}/latest-videos", null, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
    }

    [Fact]
    public async Task Equal_totals_are_paged_stably_and_dated_by_the_selected_event()
    {
        await using var app = new FabApplication().WithTime(new FakeTimeProvider(Today.AddHours(12)));
        using var client = await app.SignedInClientAsync();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var sites = Enumerable.Range(0, 27).Select(i => new CatalogueSiteRow
        {
            PrdbId = Guid.NewGuid(), Title = $"Site {i}", StillOffered = i != 26,
        }).ToList();
        db.AddRange(sites);
        await db.SaveChangesAsync(Token);
        foreach (var site in sites)
            db.Add(Video(site.Title, site.Id, 0, 0));
        db.Add(Video("Yesterday", sites[0].Id, 1, 1));
        db.Add(Video("Missing date", sites[1].Id, 0, null));
        db.Add(Video("Tomorrow", sites[2].Id, -1, -1));
        await db.SaveChangesAsync(Token);

        const string path = "whats-new/sites?days=1&date=Released";
        var first = await GetAsync<CatalogueActivityPage>(client, path);
        var last = await GetAsync<CatalogueActivityPage>(client, path + "&page=2");
        Assert.Equal(26, first.Total);
        Assert.Equal(24, first.Items.Count);
        Assert.Equal(2, last.Items.Count);
        var rows = first.Items.Concat(last.Items).ToList();
        Assert.Equal(sites.Take(26).OrderBy(s => s.Id).Select(s => s.PrdbId), rows.Select(r => r.PrdbId));
        Assert.All(rows, row => Assert.Equal(1, Assert.Single(row.DailyCounts)));
        Assert.Equal(1, rows.Single(r => r.PrdbId == sites[0].PrdbId).PreviousCount);
        var added = await GetAsync<CatalogueActivityPage>(client, "whats-new/sites?days=1");
        Assert.Equal(sites[1].PrdbId, added.Items[0].PrdbId);
        Assert.Equal(2, added.Items[0].VideoCount);
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string relative) =>
        (await client.GetFromJsonAsync<T>("/api/catalogue/" + relative, Json, Token))!;

    private static async Task<(CatalogueSiteRow Site, CatalogueActorRow Actor)> SeedAsync(FabApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var site = new CatalogueSiteRow { PrdbId = Guid.NewGuid(), Title = "Account", PlatformKey = "OnlyFans", PlatformTitle = "OnlyFans" };
        var other = new CatalogueSiteRow { PrdbId = Guid.NewGuid(), Title = "Another", PlatformKey = "fansly" };
        var classic = new CatalogueSiteRow { PrdbId = Guid.NewGuid(), Title = "OnlyFans by name", AccountHandle = "fansly" };
        var actor = new CatalogueActorRow { PrdbId = Guid.NewGuid(), Name = "Mira" };
        var guest = new CatalogueActorRow { PrdbId = Guid.NewGuid(), Name = "Alex" };
        db.AddRange(site, other, classic, actor, guest);
        await db.SaveChangesAsync(Token);
        var newest = Video("Two credits", site.Id, 0, 40);
        newest.CreatedAtUtc = Today.AddHours(1);
        var held = Video("Held", site.Id, 2, 2);
        var removed = Video("Removed", site.Id, 1, 1);
        removed.Available = false;
        var credited = new[]
        {
            newest, held, removed, Video("At midnight", site.Id, 6, null),
            Video("Released today", site.Id, 7, 0), Video("Outside", site.Id, 14, 13),
            Video("Other platform", other.Id, 1, 2), Video("Classic", classic.Id, 0, 0),
        };
        db.CatalogueVideos.AddRange(credited);
        db.AddRange(new FavouriteSiteRow { SiteId = site.Id }, new FavouriteActorRow { ActorId = actor.Id });
        db.LibraryEntries.Add(new LibraryEntryRow { VideoId = held.PrdbId, EntryDirectory = "/library/held", FiledAt = Today });
        db.VideoFiles.Add(new VideoFileRow
        {
            Id = Guid.NewGuid(), LibraryEntryVideoId = held.PrdbId, FiledPath = "/library/held/a.mkv", QualityLabel = "1080p",
        });
        await db.SaveChangesAsync(Token);
        foreach (var video in credited)
            db.CatalogueVideoActors.Add(new CatalogueVideoActorRow { VideoId = video.Id, ActorId = actor.Id });
        db.CatalogueVideoActors.Add(new CatalogueVideoActorRow { VideoId = newest.Id, ActorId = guest.Id });
        await db.SaveChangesAsync(Token);
        return (site, actor);
    }

    private static CatalogueVideoRow Video(string title, long site, int age, int? released) => new()
    {
        Title = title, PrdbId = Guid.NewGuid(), SiteId = site, CreatedAtUtc = Today.AddDays(-age), UpdatedAtUtc = Today,
        ReleaseDate = released is null ? null : DateOnly.FromDateTime(Today.UtcDateTime).AddDays(-released.Value),
    };
}
