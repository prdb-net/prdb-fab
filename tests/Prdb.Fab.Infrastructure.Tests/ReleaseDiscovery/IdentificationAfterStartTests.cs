using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Kiota.Abstractions.Serialization;

using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.Tests.Sync;

using Xunit;

namespace Prdb.Fab.Infrastructure.Tests.ReleaseDiscovery;

/// <summary>
/// Kiota's registries are the process's, so emptying them to stand for a fresh
/// start must not happen while another test is reading an answer.
/// </summary>
[CollectionDefinition(nameof(FreshProcess), DisableParallelization = true)]
public sealed class FreshProcess;

public sealed partial class IdentificationCutTests
{
    [Collection(nameof(FreshProcess))]
    public sealed class AfterStart
    {
        [Fact]
        public async Task A_saved_answer_is_read_before_anything_has_built_a_prdb_client()
        {
            const string answer = "{\"results\":[{\"ref\":\"1\",\"confidence\":0}]}";
            var cancellation = TestContext.Current.CancellationToken;

            // What an earlier run of the container left in the database.
            ReleaseRow saved;
            await using (var before = await TestDatabase.CreateAsync(
                prdb: new FakePrdbApi().Answers("/videos/identify", answer)))
            {
                await SeedAsync(before, Release("saved", "A.Saved.Release", IdentificationState.Awaiting, before.Time.GetUtcNow()));
                await IdentifyTurnAsync(before);
                await using var scope = before.Scope();
                saved = await scope.ServiceProvider.GetRequiredService<FabDbContext>()
                    .Releases.AsNoTracking().SingleAsync(cancellation);
                Assert.NotNull(saved.IdentificationAnswerJson);
            }

            ParseNodeFactoryRegistry.DefaultInstance.ContentTypeAssociatedFactories.Clear();
            SerializationWriterFactoryRegistry.DefaultInstance.ContentTypeAssociatedFactories.Clear();

            var socket = new FakePrdbApi().Answers("/videos/identify", answer);
            await using var database = await TestDatabase.CreateAsync(prdb: socket);
            var release = Release("saved", saved.Title, IdentificationState.Unknown, saved.FirstSeenAt);
            release.IdentificationInputKey = saved.IdentificationInputKey;
            release.IdentificationAnswerJson = saved.IdentificationAnswerJson;
            release.LastIdentifiedAt = saved.LastIdentifiedAt;
            release.IdentificationValidatedAt = saved.IdentificationValidatedAt;
            await SeedAsync(database, release);
            database.Time.Advance(TimeSpan.FromDays(2));

            await IdentifyTurnAsync(database);

            Assert.Single(socket.AskingFor("/videos/identify"));
        }

        private static async Task SeedAsync(TestDatabase database, ReleaseRow release)
        {
            await SeedIndexerAsync(database, IndexerId);
            await SetPrdbKeyAsync(database);
            await using var scope = database.Scope();
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.Releases.Add(release);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
    }
}
