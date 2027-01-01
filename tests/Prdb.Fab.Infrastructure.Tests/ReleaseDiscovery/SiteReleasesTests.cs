using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Kiota.Abstractions;

using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.ReleaseDiscovery;
using Prdb.Fab.Infrastructure.Sync;
using Prdb.Sdk.Generated.Models;

using Xunit;

namespace Prdb.Fab.Infrastructure.Tests.ReleaseDiscovery;

/// <summary>
/// ADR 0074: a Video arriving at a Site is the new fact for the Releases prdb
/// could only place at that Site, whether or not anybody wants the Video.
/// </summary>
public sealed class SiteReleasesTests
{
    private static readonly Guid Site = Guid.Parse("aaaa0074-0000-4000-8000-000000000001");
    private static readonly Guid OtherSite = Guid.Parse("aaaa0074-0000-4000-8000-000000000002");
    private static readonly Guid Video = Guid.Parse("bbbb0074-0000-4000-8000-000000000001");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_video_has_the_releases_of_its_site_asked_about_again()
    {
        await using var database = await SeedAsync();
        var now = database.Time.GetUtcNow();

        await WriteAsync(database, createdAt: now);
        Assert.Equal(1, (await RunAsync(database)).ItemsHandled);

        Assert.Equal(["just answered", "site only"], await AwaitingAsync(database));
        Assert.Equal(["just answered", "site only"], await DueAsync(database));

        // Once per arrival: nothing is left to do, and a second read of the
        // same Video is not a second arrival.
        await WriteAsync(database, createdAt: now);
        Assert.Equal(RunResult.NothingToDo, await RunAsync(database));
    }

    /// <summary>
    /// What makes filling a Catalogue free: prdb had the Video when it answered,
    /// so the answer already took it into account.
    /// </summary>
    [Fact]
    public async Task A_video_prdb_already_had_when_it_answered_asks_nothing()
    {
        await using var database = await SeedAsync();

        await WriteAsync(database, createdAt: database.Time.GetUtcNow().AddDays(-20));
        await RunAsync(database);

        Assert.Empty(await AwaitingAsync(database));
    }

    [Fact]
    public async Task A_corrected_release_date_is_a_new_fact_and_an_edited_description_is_not()
    {
        await using var database = await SeedAsync();
        var now = database.Time.GetUtcNow();

        await WriteAsync(database, createdAt: now.AddDays(-20), day: now.AddDays(-9));
        await RunAsync(database);
        Assert.Empty(await AwaitingAsync(database));

        await WriteAsync(database, createdAt: now, day: now.AddDays(-9), description: "Edited");
        Assert.Equal(RunResult.NothingToDo, await RunAsync(database));

        await WriteAsync(database, createdAt: now.AddMinutes(1), day: now.AddDays(-1));
        await RunAsync(database);
        Assert.Equal(["just answered", "site only"], await AwaitingAsync(database));
    }

    /// <summary>
    /// Identification asks about a name once and gives every copy the answer,
    /// so a copy left behind would hand the old one straight back.
    /// </summary>
    [Fact]
    public async Task Every_copy_of_a_title_goes_together_whenever_it_was_posted()
    {
        await using var database = await SeedAsync();
        await using (var scope = database.Scope())
        {
            await scope.ServiceProvider.GetRequiredService<FabDbContext>().Releases
                .Where(row => row.Title == "before the video was out" || row.Title == "out of the window")
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.Title, "site only"), Token);
        }

        await WriteAsync(database, createdAt: database.Time.GetUtcNow());
        await RunAsync(database);

        Assert.Equal(["just answered", "site only", "site only", "site only"], await AwaitingAsync(database));
    }

    [Fact]
    public async Task A_video_prdb_took_away_and_brought_back_is_a_new_fact()
    {
        await using var database = await SeedAsync();
        var now = database.Time.GetUtcNow();
        await WriteAsync(database, createdAt: now.AddDays(-20), day: now.AddDays(-1));
        await RunAsync(database);
        await using (var scope = database.Scope())
        {
            await scope.ServiceProvider.GetRequiredService<FabDbContext>().CatalogueVideos
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.Available, false), Token);
        }

        await WriteAsync(database, createdAt: now, day: now.AddDays(-1));
        await RunAsync(database);

        Assert.Equal(["just answered", "site only"], await AwaitingAsync(database));
    }

    /// <summary>The question is asked twice a minute, and a Catalogue is tens of thousands of rows.</summary>
    [Fact]
    public async Task What_is_owed_is_read_from_its_index()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        await context.Database.OpenConnectionAsync(Token);
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "EXPLAIN QUERY PLAN " + context.CatalogueVideos
            .Where(video => video.SiteReleasesDueSince != null)
            .OrderBy(video => video.SiteReleasesDueSince).ThenBy(video => video.Id).ToQueryString();
        await using var plan = await command.ExecuteReaderAsync(Token);

        Assert.True(await plan.ReadAsync(Token));
        Assert.Contains("IX_catalogue_video_SiteReleasesDueSince", plan.GetString(3), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_ignored_site_is_not_asked_about_again()
    {
        await using var database = await SeedAsync();
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.IgnoredSites.Add(new IgnoredSiteRow { SitePrdbId = Site, Ignored = true });
            await context.SaveChangesAsync(Token);
        }

        await WriteAsync(database, createdAt: database.Time.GetUtcNow());
        await RunAsync(database);

        Assert.Empty(await AwaitingAsync(database));
        Assert.Equal(RunResult.NothingToDo, await RunAsync(database));
    }

    private static async Task WriteAsync(
        TestDatabase database, DateTimeOffset createdAt, DateTimeOffset? day = null, string? description = null)
    {
        await using var scope = database.Scope();
        await scope.ServiceProvider.GetRequiredService<VideoDetails>().WriteAsync(new VideoDetailDto
        {
            Id = Video,
            Title = "Her Quiet Friend",
            Description = description,
            ReleaseDate = new Date((day ?? database.Time.GetUtcNow().AddDays(-1)).UtcDateTime),
            CreatedAtUtc = createdAt,
            UpdatedAtUtc = createdAt,
            Site = new VideoDetailSiteDto { Id = Site, Title = "dannydirt" },
        }, Token);
    }

    private static async Task<RunResult> RunAsync(TestDatabase database)
    {
        await using var scope = database.Scope();
        return await scope.ServiceProvider.GetRequiredService<BackwardsScreeningRoutine>().RunAsync(null, Token);
    }

    private static async Task<string[]> AwaitingAsync(TestDatabase database)
    {
        await using var scope = database.Scope();
        return await scope.ServiceProvider.GetRequiredService<FabDbContext>().Releases
            .Where(row => row.IdentificationState == IdentificationState.Awaiting)
            .Select(row => row.Title).OrderBy(title => title).ToArrayAsync(Token);
    }

    private static async Task<string[]> DueAsync(TestDatabase database)
    {
        await using var scope = database.Scope();
        return await ReleaseIdentificationWork
            .Current(scope.ServiceProvider.GetRequiredService<FabDbContext>(), database.Time.GetUtcNow())
            .Select(row => row.Title).OrderBy(title => title).ToArrayAsync(Token);
    }

    /// <summary>Six answers, all too young for the daily renewal, two of which a Video out yesterday can change.</summary>
    private static async Task<TestDatabase> SeedAsync()
    {
        var database = await TestDatabase.CreateAsync();
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var now = database.Time.GetUtcNow();
        var site = new CatalogueSiteRow { PrdbId = Site, Title = "dannydirt" };
        var other = new CatalogueSiteRow { PrdbId = OtherSite, Title = "Other" };
        var indexer = new IndexerRow
        {
            Id = Guid.NewGuid(), Name = "Fixture", Url = "https://indexer.invalid", ApiKey = "fixture",
            Categories = "[]", Enabled = true,
        };

        ReleaseRow Of(string title, IdentificationState state, CatalogueSiteRow? at, double postedDaysAgo = 1, int answeredHoursAgo = 4) => new()
        {
            Indexer = indexer, DerivedReleaseId = title, RawGuid = title, Title = title, NormalisedTitle = title,
            Categories = "[]", PostDate = now.AddDays(-postedDaysAgo), FirstSeenAt = now.AddDays(-postedDaysAgo),
            LastIdentifiedAt = now.AddHours(-answeredHoursAgo), IdentificationValidatedAt = now.AddHours(-answeredHoursAgo),
            IdentificationState = state, Site = at,
        };

        context.AddRange(
            Of("site only", IdentificationState.SiteOnly, site),
            // The two clocks may disagree, so an answer as old as the Video is asked about too.
            Of("just answered", IdentificationState.SiteOnly, site, answeredHoursAgo: 0),
            Of("before the video was out", IdentificationState.SiteOnly, site, postedDaysAgo: 8),
            Of("out of the window", IdentificationState.SiteOnly, site, postedDaysAgo: 31),
            Of("another site", IdentificationState.SiteOnly, other),
            Of("unknown", IdentificationState.Unknown, null));
        await context.SaveChangesAsync(Token);
        return database;
    }
}
