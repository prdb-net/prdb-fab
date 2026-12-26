using System.Net;
using System.Net.Http.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Infrastructure.Connections;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.Sync;

using Xunit;

namespace Prdb.Fab.Host.Tests.Catalogue;

/// <summary>The two catalogue-only browse surfaces deferred until Release discovery.</summary>
public sealed class SitesAndActorsRouteTests
{
    [Theory]
    [InlineData("Held", "First Light")]
    [InlineData("Available", "Second Shift")]
    [InlineData("Outstanding", "Second Shift")]
    public async Task Directory_counts_and_detail_grids_use_the_same_video_filter(string filter, string title)
    {
        await using var application = new FabApplication();
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);
        var token = TestContext.Current.CancellationToken;
        if (filter == "Outstanding")
        {
            await using var scope = application.Services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var video = await context.CatalogueVideos.SingleAsync(row => row.Title == title, token);
            context.Downloads.Add(new DownloadRow
            {
                Id = Guid.CreateVersion7(),
                VideoId = video.PrdbId,
                IndexerId = Guid.NewGuid(),
                DerivedReleaseId = "processing",
                SubmittedName = title,
                State = DownloadState.Completed,
                OutstandingSince = video.CreatedAtUtc,
                CreatedAt = video.CreatedAtUtc,
            });
            await context.SaveChangesAsync(token);
        }

        var sites = await client.GetFromJsonAsync<SitePage>($"/api/catalogue/sites?filter={filter}", token);
        var site = await client.GetFromJsonAsync<SiteVideos>($"/api/catalogue/sites/{seeded.SiteId}?filter={filter}", token);
        Assert.Equal(1, Assert.Single(sites!.Sites).VideoCount);
        Assert.Equal(title, Assert.Single(site!.Videos.Videos).Title);
        var actors = await client.GetFromJsonAsync<ActorPage>($"/api/catalogue/actors?filter={filter}", token);
        var actor = await client.GetFromJsonAsync<ActorVideos>($"/api/catalogue/actors/{seeded.ActorId}?filter={filter}", token);
        Assert.Equal(1, Assert.Single(actors!.Actors).VideoCount);
        Assert.Equal(title, Assert.Single(actor!.Videos.Videos).Title);
        var held = await client.GetFromJsonAsync<VideoPage>("/api/catalogue/videos?filter=Held", token);
        Assert.Equal("First Light", Assert.Single(held!.Videos).Title);
    }

    [Fact]
    public async Task Sites_and_actors_are_searched_locally_and_open_their_video_grids()
    {
        var prdb = new RefusesEverything();
        await using var application = new FabApplication().Answering(FabTransports.Prdb, prdb);
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);

        var sites = await client.GetFromJsonAsync<SitePage>(
            "/api/catalogue/sites?search=North&page=1",
            TestContext.Current.CancellationToken);
        var actors = await client.GetFromJsonAsync<ActorPage>(
            "/api/catalogue/actors?search=Mira&page=1",
            TestContext.Current.CancellationToken);
        var actorsByAlias = await client.GetFromJsonAsync<ActorPage>(
            "/api/catalogue/actors?search=Night&page=1",
            TestContext.Current.CancellationToken);
        var site = await client.GetFromJsonAsync<SiteVideos>(
            $"/api/catalogue/sites/{seeded.SiteId}?search=Second&page=1",
            TestContext.Current.CancellationToken);
        var actor = await client.GetFromJsonAsync<ActorVideos>(
            $"/api/catalogue/actors/{seeded.ActorId}?page=1",
            TestContext.Current.CancellationToken);
        var videos = await client.GetFromJsonAsync<VideoPage>(
            "/api/catalogue/videos?search=Second&page=1",
            TestContext.Current.CancellationToken);
        using var loadResponse = await client.PostAsync(
            $"/api/catalogue/actors/{seeded.ActorId}/latest-videos",
            content: null,
            TestContext.Current.CancellationToken);
        var load = await loadResponse.Content.ReadFromJsonAsync<ActorVideoLoadStart>(
            TestContext.Current.CancellationToken);

        Assert.NotNull(sites);
        var northline = Assert.Single(sites.Sites);
        Assert.Equal("Northline", northline.Title);
        Assert.Equal(1, northline.HeldVideoCount);
        Assert.NotNull(actors);
        Assert.Equal("Mira Vance", Assert.Single(actors.Actors).Name);
        Assert.Equal("Mira Vance", Assert.Single(actorsByAlias!.Actors).Name);
        var allSites = await client.GetFromJsonAsync<SitePage>(
            "/api/catalogue/sites?scope=all",
            TestContext.Current.CancellationToken);
        Assert.Equal(["Northline", "Blue Harbour"], allSites!.Sites.Select(item => item.Title));
        var heldSites = await client.GetFromJsonAsync<SitePage>(
            "/api/catalogue/sites?scope=all&held=true",
            TestContext.Current.CancellationToken);
        Assert.Equal("Northline", Assert.Single(heldSites!.Sites).Title);

        Assert.NotNull(site);
        Assert.Equal("Northline", site.Site.Title);
        Assert.Equal("Second Shift", Assert.Single(site.Videos.Videos).Title);

        Assert.NotNull(actor);
        Assert.Equal("Mira Vance", actor.Actor.Title);
        Assert.Equal("Female", actor.Actor.Gender);
        Assert.Equal("Mira Night", Assert.Single(actor.Actor.Aliases).Name);
        Assert.Equal("Actor biography", Assert.Single(actor.Actor.Bios).Text);
        Assert.Equal("Homepage", Assert.Single(actor.Actor.Links).Site);
        Assert.Equal(["Second Shift", "First Light"], actor.Videos.Videos.Select(video => video.Title));
        Assert.Equal("Second Shift", Assert.Single(videos!.Videos).Title);
        Assert.Equal("Started", load!.Outcome);
        Assert.True(load.Load.Active);
        Assert.Equal(0, prdb.Requests);
    }

    [Fact]
    public async Task An_ignored_site_is_listed_as_such_and_its_videos_are_offered_nowhere_else()
    {
        await using var application = new FabApplication()
            .Answering(FabTransports.Prdb, new RefusesEverything());
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);
        Assert.Empty((await SitesAsync(client, "scope=ignored")).Sites);

        await using (var scope = application.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IgnoredSites>().ApplyAsync(
                seeded.SiteId, ignored: true, DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken);
        }

        var ignored = Assert.Single((await SitesAsync(client, "scope=ignored")).Sites);
        Assert.Equal("Northline", ignored.Title);
        Assert.True(ignored.Ignored);
        Assert.Equal(2, (await SitesAsync(client, "scope=all")).Total);

        // "First Light" is in the Library, so it is not a suggestion and stays.
        // "Second Shift" is only offered on the Site's own page.
        string[] offered = ["Harbour Lights", "First Light"];
        var search = await client.GetFromJsonAsync<VideoPage>(
            "/api/catalogue/videos?filter=All", TestContext.Current.CancellationToken);
        var whatsNew = await client.GetFromJsonAsync<WhatsNewPage>(
            "/api/catalogue/whats-new", TestContext.Current.CancellationToken);
        Assert.Equal(offered, search!.Videos.Select(video => video.Title));
        Assert.Equal(offered, whatsNew!.Videos.Select(video => video.Title));
        Assert.Equal(2, whatsNew.Total);
        Assert.Equal(2, whatsNew.NewCount);

        var actor = await client.GetFromJsonAsync<ActorVideos>(
            $"/api/catalogue/actors/{seeded.ActorId}", TestContext.Current.CancellationToken);
        var actors = await client.GetFromJsonAsync<ActorPage>(
            "/api/catalogue/actors", TestContext.Current.CancellationToken);
        Assert.Equal("First Light", Assert.Single(actor!.Videos.Videos).Title);
        Assert.Equal(1, Assert.Single(actors!.Actors).VideoCount);

        var site = await client.GetFromJsonAsync<SiteVideos>(
            $"/api/catalogue/sites/{seeded.SiteId}", TestContext.Current.CancellationToken);
        Assert.Equal(2, site!.Videos.Total);
    }

    private static async Task<SitePage> SitesAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<SitePage>(
            $"/api/catalogue/sites?{query}", TestContext.Current.CancellationToken))!;

    [Fact]
    public async Task The_new_browse_routes_are_behind_the_password()
    {
        await using var application = new FabApplication();
        using var client = application.CreateClient();

        using var sites = await client.GetAsync("/api/catalogue/sites", TestContext.Current.CancellationToken);
        using var actors = await client.GetAsync("/api/catalogue/actors", TestContext.Current.CancellationToken);
        using var videos = await client.GetAsync("/api/catalogue/videos", TestContext.Current.CancellationToken);
        using var actorLoad = await client.PostAsync(
            $"/api/catalogue/actors/{Guid.NewGuid()}/latest-videos",
            content: null,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, sites.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, actors.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, videos.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, actorLoad.StatusCode);
    }

    [Fact]
    public async Task Site_detail_and_actor_detail_are_both_newest_first()
    {
        await using var application = new FabApplication()
            .Answering(FabTransports.Prdb, new RefusesEverything());
        using var client = await application.SignedInClientAsync();
        var seeded = await SeedAsync(application);

        var site = await client.GetFromJsonAsync<SiteVideos>(
            $"/api/catalogue/sites/{seeded.SiteId}?page=1",
            TestContext.Current.CancellationToken);
        var actor = await client.GetFromJsonAsync<ActorVideos>(
            $"/api/catalogue/actors/{seeded.ActorId}?page=1",
            TestContext.Current.CancellationToken);

        // The seed releases "First Light" before "Second Shift" and names them
        // the other way round, so an alphabetical grid would answer with the
        // two titles reversed. Both grids render the same component and are
        // pinned to the same order here, because that is the whole point.
        Assert.Equal(["Second Shift", "First Light"], site!.Videos.Videos.Select(video => video.Title));
        Assert.Equal(["Second Shift", "First Light"], actor!.Videos.Videos.Select(video => video.Title));
    }

    private static async Task<Seeded> SeedAsync(FabApplication application)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var site = new CatalogueSiteRow { PrdbId = Guid.NewGuid(), Title = "Northline" };
        var otherSite = new CatalogueSiteRow { PrdbId = Guid.NewGuid(), Title = "Blue Harbour" };
        var actor = new CatalogueActorRow
        {
            PrdbId = Guid.NewGuid(),
            Name = "Mira Vance",
            GenderLabel = "Female",
        };
        context.AddRange(site, otherSite, actor);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var first = Video("First Light", site.Id, 1);
        var second = Video("Second Shift", site.Id, 2);
        var other = Video("Harbour Lights", otherSite.Id, 3);
        context.AddRange(first, second, other);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        context.CatalogueVideoActors.AddRange(
            new CatalogueVideoActorRow { VideoId = first.Id, ActorId = actor.Id },
            new CatalogueVideoActorRow { VideoId = second.Id, ActorId = actor.Id });
        context.CatalogueActorAliases.Add(new CatalogueActorAliasRow
        {
            ActorId = actor.Id,
            Name = "Mira Night",
        });
        context.CatalogueActorBios.Add(new CatalogueActorBioRow
        {
            ActorId = actor.Id,
            PrdbId = Guid.NewGuid(),
            Text = "Actor biography",
        });
        context.CatalogueActorLinks.Add(new CatalogueActorLinkRow
        {
            ActorId = actor.Id,
            ExternalSiteLabel = "Homepage",
            Url = "https://example.invalid/mira",
        });
        context.FavouriteSites.Add(new FavouriteSiteRow { SiteId = site.Id });
        context.FavouriteActors.Add(new FavouriteActorRow { ActorId = actor.Id });
        context.LibraryEntries.Add(new LibraryEntryRow
        {
            VideoId = first.PrdbId,
            EntryDirectory = "/library/Northline/First Light",
            FiledAt = new DateTimeOffset(2026, 8, 4, 12, 0, 0, TimeSpan.Zero),
        });
        context.VideoFiles.Add(new VideoFileRow
        {
            Id = Guid.NewGuid(),
            LibraryEntryVideoId = first.PrdbId,
            FiledPath = "/library/Northline/First Light/First Light.mkv",
            QualityLabel = "1080p",
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return new(site.PrdbId, actor.PrdbId);
    }

    private static CatalogueVideoRow Video(string title, long siteId, int day) => new()
    {
        PrdbId = Guid.NewGuid(),
        Title = title,
        NormalisedTitle = title.ToLowerInvariant(),
        SiteId = siteId,
        ReleaseDate = new DateOnly(2026, 8, day),
        CreatedAtUtc = new DateTimeOffset(2026, 8, day, 12, 0, 0, TimeSpan.Zero),
        UpdatedAtUtc = new DateTimeOffset(2026, 8, day, 12, 0, 0, TimeSpan.Zero),
    };

    private sealed record Seeded(Guid SiteId, Guid ActorId);
    private sealed record SiteCard(Guid PrdbId, string Title, int VideoCount, int HeldVideoCount, bool Ignored);
    private sealed record ActorCard(Guid PrdbId, string Name, int VideoCount);
    private sealed record VideoCard(Guid PrdbId, string Title);
    private sealed record VideoPage(IReadOnlyList<VideoCard> Videos, int Page, int Total);
    private sealed record WhatsNewPage(IReadOnlyList<VideoCard> Videos, int Total, int NewCount);
    private sealed record BrowseContext(Guid PrdbId, string Title);
    private sealed record SitePage(IReadOnlyList<SiteCard> Sites, int Page, int Total);
    private sealed record ActorPage(IReadOnlyList<ActorCard> Actors, int Page, int Total);
    private sealed record SiteVideos(BrowseContext Site, VideoPage Videos);
    private sealed record ActorAlias(string Name);
    private sealed record ActorBio(string Text);
    private sealed record ActorLink(string Site);
    private sealed record ActorProfile(
        Guid PrdbId,
        string Title,
        string? Gender,
        IReadOnlyList<ActorAlias> Aliases,
        IReadOnlyList<ActorBio> Bios,
        IReadOnlyList<ActorLink> Links);
    private sealed record ActorVideos(ActorProfile Actor, VideoPage Videos);
    private sealed record ActorVideoLoadStart(string Outcome, ActorVideoLoad Load);
    private sealed record ActorVideoLoad(bool Active);

    private sealed class RefusesEverything : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests++;
            throw new HttpRequestException("A browse read must not reach prdb.");
        }
    }
}
