using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.ReleaseDiscovery;

using Xunit;

namespace Prdb.Fab.Infrastructure.Tests.ReleaseDiscovery;

/// <summary>
/// ADR 0070: an answer that led to an Ignored Site is not renewed, because
/// nothing offers what it would keep current.
/// </summary>
public sealed class IdentificationOfIgnoredSitesTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lapsed_answers_of_an_ignored_site_are_not_renewed_until_it_is_unignored()
    {
        await using var database = await SeedAsync();

        Assert.Equal(["another site", "matched", "no site known", "site only"], await DueAsync(database));

        await IgnoreAsync(database, true);
        Assert.Equal(["another site", "no site known"], await DueAsync(database));

        await IgnoreAsync(database, false);
        Assert.Equal(["another site", "matched", "no site known", "site only"], await DueAsync(database));
    }

    [Fact]
    public async Task A_name_never_asked_about_is_asked_about_whatever_is_ignored()
    {
        await using var database = await SeedAsync();
        await IgnoreAsync(database, true);
        await using (var scope = database.Scope())
        {
            await scope.ServiceProvider.GetRequiredService<FabDbContext>().Releases
                .Where(row => row.Title == "matched")
                .ExecuteUpdateAsync(update => update
                    .SetProperty(row => row.IdentificationState, IdentificationState.Awaiting), Token);
        }

        Assert.Contains("matched", await DueAsync(database));
    }

    /// <summary>
    /// The way to a Download from an Ignored Site: without it the Releases of
    /// its Videos would lapse and stay lapsed.
    /// </summary>
    [Fact]
    public async Task Searching_the_indexers_for_a_video_renews_its_answers_all_the_same()
    {
        await using var database = await SeedAsync();
        await IgnoreAsync(database, true);
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var video = await context.CatalogueVideos.SingleAsync(row => row.Title == "Ignored Site's Video", Token);
            Assert.Equal(ManualSearchStartOutcome.Started, (await scope.ServiceProvider
                .GetRequiredService<ManualSearches>().StartAsync(video.PrdbId, null, Token)).Outcome);
        }

        Assert.Equal(["another site", "matched", "no site known"], await DueAsync(database));
    }

    private static async Task<string[]> DueAsync(TestDatabase database)
    {
        await using var scope = database.Scope();
        return await ReleaseIdentificationWork
            .Current(scope.ServiceProvider.GetRequiredService<FabDbContext>(), database.Time.GetUtcNow())
            .Select(row => row.Title)
            .OrderBy(title => title)
            .ToArrayAsync(Token);
    }

    private static async Task IgnoreAsync(TestDatabase database, bool ignored)
    {
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var site = await context.CatalogueSites.Where(row => row.Title == "Ignored").Select(row => row.PrdbId).SingleAsync(Token);
        await context.IgnoredSites.ExecuteDeleteAsync(Token);
        context.IgnoredSites.Add(new IgnoredSiteRow { SitePrdbId = site, Ignored = ignored });
        await context.SaveChangesAsync(Token);
    }

    private static async Task<TestDatabase> SeedAsync()
    {
        var database = await TestDatabase.CreateAsync();
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var ignored = new CatalogueSiteRow { PrdbId = Guid.NewGuid(), Title = "Ignored" };
        var other = new CatalogueSiteRow { PrdbId = Guid.NewGuid(), Title = "Other" };
        var indexer = new IndexerRow
        {
            Id = Guid.NewGuid(), Name = "Fixture", Url = "https://indexer.invalid", ApiKey = "fixture",
            Categories = "[]", Enabled = true,
        };
        var lapsed = database.Time.GetUtcNow().AddDays(-2);

        ReleaseRow Of(string title, IdentificationState state) => new()
        {
            Indexer = indexer, DerivedReleaseId = title, RawGuid = title, Title = title, NormalisedTitle = title,
            Categories = "[]", PostDate = lapsed, FirstSeenAt = lapsed, LastIdentifiedAt = lapsed, IdentificationState = state,
        };

        var matched = Of("matched", IdentificationState.Matched);
        matched.Video = new CatalogueVideoRow { PrdbId = Guid.NewGuid(), Title = "Ignored Site's Video", Site = ignored };
        var siteOnly = Of("site only", IdentificationState.SiteOnly);
        siteOnly.Site = ignored;
        var elsewhere = Of("another site", IdentificationState.Matched);
        elsewhere.Video = new CatalogueVideoRow { PrdbId = Guid.NewGuid(), Title = "Another Video", Site = other };

        context.AddRange(matched, siteOnly, elsewhere, Of("no site known", IdentificationState.Unknown));
        await context.SaveChangesAsync(Token);
        return database;
    }
}
