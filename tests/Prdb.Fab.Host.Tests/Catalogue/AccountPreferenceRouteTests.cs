using System.Net;
using System.Net.Http.Json;
using System.Text;
using Prdb.Fab.Core.Catalogue;
using Prdb.Fab.Infrastructure.Sync;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Prdb.Fab.Infrastructure.Connections;
using Prdb.Fab.Infrastructure.Persistence;

using Xunit;

namespace Prdb.Fab.Host.Tests.Catalogue;

public sealed class AccountPreferenceRouteTests
{
    [Fact]
    public async Task Catalogue_preferences_write_prdb_then_project_locally_and_delete_is_idempotent()
    {
        var prdb = new PreferenceApi();
        await using var application = Application(prdb);
        using var client = await application.SignedInClientAsync();
        var ids = await SeedAsync(application);

        Assert.Equal("Updated", (await WriteAsync(client, $"/api/catalogue/wanted/{ids.Video}")).Outcome);
        Assert.Equal("Updated", (await WriteAsync(client, $"/api/catalogue/actors/{ids.Actor}/favourite")).Outcome);
        Assert.Equal("Updated", (await WriteAsync(client, $"/api/catalogue/sites/{ids.Site}/favourite")).Outcome);

        using var removed = await client.DeleteAsync(
            $"/api/catalogue/wanted/{ids.Video}",
            TestContext.Current.CancellationToken);
        removed.EnsureSuccessStatusCode();
        Assert.Equal("Updated", (await removed.Content.ReadFromJsonAsync<Verdict>(
            TestContext.Current.CancellationToken))!.Outcome);

        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        Assert.False(await context.WantedVideos.AnyAsync(TestContext.Current.CancellationToken));
        Assert.True(await context.FavouriteActors.AnyAsync(TestContext.Current.CancellationToken));
        Assert.True(await context.FavouriteSites.AnyAsync(TestContext.Current.CancellationToken));
        Assert.Equal(4, prdb.Writes.Count);
    }

    [Fact]
    public async Task A_site_is_ignored_and_unignored_at_prdb()
    {
        var prdb = new PreferenceApi();
        await using var application = Application(prdb);
        using var client = await application.SignedInClientAsync();
        var ids = await SeedAsync(application);
        var path = $"/api/catalogue/sites/{ids.Site}/ignored";

        Assert.Equal("Updated", (await WriteAsync(client, path)).Outcome);
        Assert.Equal("Rejected", (await WriteAsync(client, $"/api/catalogue/sites/{ids.Site}/favourite")).Outcome);
        using var removed = await client.DeleteAsync(path, TestContext.Current.CancellationToken);
        removed.EnsureSuccessStatusCode();
        Assert.Equal("Updated", (await WriteAsync(client, $"/api/catalogue/sites/{ids.Site}/favourite")).Outcome);

        Assert.Equal(
            [
                (HttpMethod.Post, $"/ignored-sites/{ids.Site}"),
                (HttpMethod.Delete, $"/ignored-sites/{ids.Site}"),
                (HttpMethod.Post, $"/favorite-sites/{ids.Site}"),
            ],
            prdb.Writes);
    }

    [Fact]
    public async Task A_failed_remote_write_leaves_the_previous_local_state_unchanged()
    {
        var prdb = new PreferenceApi { PostStatus = HttpStatusCode.ServiceUnavailable };
        await using var application = Application(prdb);
        using var client = await application.SignedInClientAsync();
        var ids = await SeedAsync(application);

        var verdict = await WriteAsync(client, $"/api/catalogue/actors/{ids.Actor}/favourite");
        Assert.Equal("Failed", verdict.Outcome);

        await using var scope = application.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<FabDbContext>()
            .FavouriteActors.AnyAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("site_ignored", "ignored", true)]
    [InlineData("site_ignored", "ignored", false)]
    [InlineData("wanted_video_limit_exceeded", "limit", true)]
    [InlineData("unknown", "current state", true)]
    [InlineData(null, "current state", false)]
    public async Task Conflict_codes_explain_the_actual_refusal_without_projecting_success(string? code, string expected, bool wanted)
    {
        var prdb = new PreferenceApi { PostStatus = HttpStatusCode.Conflict, Code = code };
        await using var application = Application(prdb);
        using var client = await application.SignedInClientAsync();
        var ids = await SeedAsync(application);
        var verdict = await WriteAsync(client, wanted ? $"/api/catalogue/wanted/{ids.Video}" : $"/api/catalogue/sites/{ids.Site}/favourite");
        Assert.Equal("Rejected", verdict.Outcome);
        Assert.Contains(expected, verdict.Detail);
        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        Assert.False(await context.WantedVideos.AnyAsync(TestContext.Current.CancellationToken));
        Assert.False(await context.FavouriteSites.AnyAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_permanent_pending_Wanted_refusal_is_blocked_with_its_reason_and_does_not_retry()
    {
        var prdb = new PreferenceApi { PostStatus = HttpStatusCode.Conflict, Code = "site_ignored" };
        await using var application = Application(prdb);
        using var client = await application.SignedInClientAsync();
        var ids = await SeedAsync(application);
        await using (var scope = application.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AccountPreferences>().StageWantedAsync(
                ids.Video, scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow(), TestContext.Current.CancellationToken);
        }
        await using (var scope = application.Services.CreateAsyncScope())
        {
            var routine = scope.ServiceProvider.GetRequiredService<AccountPreferenceRoutine>();
            await routine.RunAsync(null, TestContext.Current.CancellationToken);
            await routine.RunAsync(null, TestContext.Current.CancellationToken);
        }
        await using var after = application.Services.CreateAsyncScope();
        var context = after.ServiceProvider.GetRequiredService<FabDbContext>();
        var write = await context.AccountPreferenceWrites.SingleAsync(TestContext.Current.CancellationToken);
        Assert.True(write.Blocked);
        Assert.Contains("ignored", write.LastFailure);
        Assert.False(await context.WantedVideos.AnyAsync(TestContext.Current.CancellationToken));
        Assert.Single(prdb.Writes);
    }

    [Fact]
    public async Task A_refused_Wanted_intent_is_sent_again_when_it_is_staged_again()
    {
        var prdb = new PreferenceApi { PostStatus = HttpStatusCode.Conflict, Code = "wanted_video_limit_exceeded" };
        await using var application = Application(prdb);
        using var client = await application.SignedInClientAsync();
        var ids = await SeedAsync(application);
        await StageAndRunAsync(run: true);
        prdb.PostStatus = HttpStatusCode.NoContent;
        prdb.Code = null;

        await StageAndRunAsync(run: false);
        await using (var scope = application.Services.CreateAsyncScope())
        {
            var write = await scope.ServiceProvider.GetRequiredService<FabDbContext>()
                .AccountPreferenceWrites.SingleAsync(TestContext.Current.CancellationToken);
            Assert.False(write.Blocked);
            Assert.Null(write.LastFailure);
        }

        await StageAndRunAsync(run: true);
        await using var after = application.Services.CreateAsyncScope();
        var context = after.ServiceProvider.GetRequiredService<FabDbContext>();
        Assert.Equal(2, prdb.Writes.Count);
        Assert.False(await context.AccountPreferenceWrites.AnyAsync(TestContext.Current.CancellationToken));
        Assert.True(await context.WantedVideos.AnyAsync(TestContext.Current.CancellationToken));

        async Task StageAndRunAsync(bool run)
        {
            await using var scope = application.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AccountPreferences>().StageWantedAsync(
                ids.Video, scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow(), TestContext.Current.CancellationToken);
            if (run) await scope.ServiceProvider.GetRequiredService<AccountPreferenceRoutine>().RunAsync(null, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task A_rate_limited_pending_intent_remains_pending_and_keeps_the_deferred_outcome()
    {
        var prdb = new PreferenceApi { PostStatus = HttpStatusCode.TooManyRequests };
        await using var application = Application(prdb);
        using var client = await application.SignedInClientAsync();
        var ids = await SeedAsync(application);
        await using var scope = application.Services.CreateAsyncScope();
        var preferences = scope.ServiceProvider.GetRequiredService<AccountPreferences>();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        await preferences.StageWantedAsync(ids.Video, scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow(), TestContext.Current.CancellationToken);
        var write = await context.AccountPreferenceWrites.SingleAsync(TestContext.Current.CancellationToken);
        var verdict = await preferences.CompleteAsync(write, TestContext.Current.CancellationToken);
        Assert.Equal(AccountPreferenceOutcome.Deferred, verdict.Outcome);
        Assert.False((await context.AccountPreferenceWrites.SingleAsync(TestContext.Current.CancellationToken)).Blocked);
        Assert.True(await context.WantedVideos.AnyAsync(TestContext.Current.CancellationToken));
    }

    // The test drives the preference routine explicitly. A background Sync
    // tick must not race the assertions against the same prdb transport.
    private static FabApplication Application(PreferenceApi prdb) =>
        new FabApplication().WithTime(new FakeTimeProvider(DateTimeOffset.UtcNow))
            .Answering(FabTransports.Prdb, prdb);

    private static async Task<Ids> SeedAsync(FabApplication application)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        await context.Installation.ExecuteUpdateAsync(
            update => update.SetProperty(row => row.PrdbApiKey, "fixture"),
            TestContext.Current.CancellationToken);
        var video = new CatalogueVideoRow { PrdbId = Guid.NewGuid(), Title = "Video" };
        var actor = new CatalogueActorRow { PrdbId = Guid.NewGuid(), Name = "Actor" };
        var site = new CatalogueSiteRow { PrdbId = Guid.NewGuid(), Title = "Site" };
        context.AddRange(video, actor, site);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new(video.PrdbId, actor.PrdbId, site.PrdbId);
    }

    private static async Task<Verdict> WriteAsync(HttpClient client, string path)
    {
        using var response = await client.PostAsync(path, null, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Verdict>(TestContext.Current.CancellationToken))!;
    }

    private sealed class PreferenceApi : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Path)> Writes { get; } = [];
        public HttpStatusCode PostStatus { get; set; } = HttpStatusCode.NoContent;
        public string? Code { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Writes.Add((request.Method, request.RequestUri!.AbsolutePath));
            return Task.FromResult(new HttpResponseMessage(
                request.Method == HttpMethod.Delete ? HttpStatusCode.NotFound : PostStatus)
            {
                Content = PostStatus == HttpStatusCode.Conflict
                    ? new StringContent(System.Text.Json.JsonSerializer.Serialize(new { status = 409, code = Code }), Encoding.UTF8, "application/problem+json") : null,
            });
        }
    }

    private sealed record Ids(Guid Video, Guid Actor, Guid Site);
    private sealed record Verdict(string Outcome, bool Desired, string Detail);
}
