using System.Net;
using System.Text;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Prdb.Fab.Core.Catalogue;
using Prdb.Fab.Infrastructure.Connections;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.Sync;

using Xunit;

namespace Prdb.Fab.Infrastructure.Tests.Sync;

/// <summary>
/// What a person is told when their act was held back before it reached prdb.
/// The governor holds it for three reasons, and only one of them is a budget
/// they can wait for.
/// </summary>
public sealed class AccountPreferenceDeferralTests
{
    private static readonly Guid Site = Guid.NewGuid();

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "not answering")]
    [InlineData(HttpStatusCode.Unauthorized, "API key was rejected")]
    [InlineData(HttpStatusCode.TooManyRequests, "rate-limited")]
    public async Task A_held_back_act_says_what_it_is_waiting_for(HttpStatusCode answer, string expected)
    {
        await using var database = await TestDatabase.CreateAsync(also: services =>
        {
            services.AddFabSync();
            services.AddHttpClient(FabTransports.Prdb).ConfigurePrimaryHttpMessageHandler(() => new Always(answer));
        });
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var token = TestContext.Current.CancellationToken;
        await context.Installation.ExecuteUpdateAsync(update => update.SetProperty(row => row.PrdbApiKey, "fixture"), token);
        context.CatalogueSites.Add(new CatalogueSiteRow { PrdbId = Site, Title = "Site" });
        await context.SaveChangesAsync(token);
        var preferences = scope.ServiceProvider.GetRequiredService<AccountPreferences>();

        // The first one reaches prdb and hears it from there. What is asked
        // about here is the next one, which no longer leaves the machine.
        await preferences.SetAsync(AccountPreferenceKind.IgnoredSite, Site, true, token);
        var held = await preferences.SetAsync(AccountPreferenceKind.IgnoredSite, Site, true, token);

        Assert.Equal(AccountPreferenceOutcome.Deferred, held.Outcome);
        Assert.Contains(expected, held.Detail, StringComparison.Ordinal);
        Assert.False(await context.IgnoredSites.AnyAsync(token));
    }

    private sealed class Always(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/problem+json"),
            });
    }
}
