using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Prdb.Fab.Core.Filing;
using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Infrastructure.Filing;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.Tests.Sync;

using Xunit;

namespace Prdb.Fab.Infrastructure.Tests.Filing;

/// <summary>ADR 0069: prdb is asked again about files it named nothing for or only proposed a Video for.</summary>
public sealed class UnmatchedFilesTests
{
    private static readonly Guid Video = Guid.Parse("a1a1a1a1-0000-0000-0000-000000000001");
    private static readonly Guid Site = Guid.Parse("a1a1a1a1-0000-0000-0000-000000000002");
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_file_still_unknown_is_asked_about_at_growing_intervals()
    {
        var prdb = new FakePrdbApi();
        await using var database = await WithKeyAsync(prdb);
        var id = await AddAsync(database, reason: null);

        // The arrival itself is the first question.
        prdb.Answers("/videos/identify", Nothing(id));
        await using (var scope = database.Scope())
        {
            await scope.ServiceProvider.GetRequiredService<ArrivalIdentificationRoutine>().RunAsync(null, Token);
        }

        Assert.Equal(RunResult.NothingToDo, await RunAsync(database));

        foreach (var days in new[] { 1, 2, 4, 7, 7 })
        {
            database.Time.Advance(TimeSpan.FromDays(days) - TimeSpan.FromMinutes(1));
            Assert.Equal(RunResult.NothingToDo, await RunAsync(database));

            database.Time.Advance(TimeSpan.FromMinutes(1));
            prdb.Answers("/videos/identify", Nothing(id));
            Assert.Equal(1, (await RunAsync(database)).ItemsHandled);
        }

        Assert.Equal(6, prdb.AskingFor("/videos/identify").Count);
        await using var check = database.Scope();
        var context = check.ServiceProvider.GetRequiredService<FabDbContext>();
        Assert.Equal(1, await context.ReviewGroup(ReviewQueueGroup.NoMatch).CountAsync(Token));
        // Asking again is no new outcome of the gate; only the arrival's was
        // written, and it has since aged out.
        Assert.True(await context.IdentificationOutcomes.CountAsync(Token) <= 1);
    }

    [Fact]
    public async Task A_file_prdb_has_learnt_since_becomes_a_proposal_or_is_filed()
    {
        var prdb = new FakePrdbApi();
        await using var database = await WithKeyAsync(prdb);
        var probable = await AddAsync(database);
        var exact = await AddAsync(database);
        prdb.Answers("/videos/identify", Results(Named(probable, 2, 2), Named(exact, 4, 0)));

        Assert.Equal(2, (await RunAsync(database)).ItemsHandled);

        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        Assert.Equal(probable, (await context.ReviewWaiting().SingleAsync(Token)).Id);
        Assert.Equal(probable, (await context.ReviewGroup(ReviewQueueGroup.Proposed).SingleAsync(Token)).Id);
        var filing = await context.ArrivingFiles.SingleAsync(row => row.Id == exact, Token);
        Assert.Equal(ArrivingFileState.AwaitingFiling, filing.State);
        Assert.Null(filing.Reason);
        Assert.Equal(Video, filing.VideoId);
        // The proposal is asked about again; what is being filed is not.
        Assert.Equal(probable, (await context.UnmatchedFiles.SingleAsync(Token)).ArrivingFileId);
        Assert.Equal(2, await context.IdentificationOutcomes.CountAsync(Token));
    }

    [Fact]
    public async Task Only_files_prdb_can_still_settle_that_are_still_there_are_asked_about()
    {
        var prdb = new FakePrdbApi();
        await using var database = await WithKeyAsync(prdb);
        var siteOnly = await AddAsync(database, change: row => row.SiteId = Site);
        await AddAsync(database, change: row =>
        {
            row.VideoId = Video;
            row.Confidence = IdentificationConfidence.Strong;
            row.MatchedBy = IdentificationRung.PreviewHash;
        });
        await AddAsync(database, change: row => row.IsOnDisk = false);
        await AddAsync(database, ArrivingFileReason.UnreadableQuality);
        var several = await AddAsync(database);
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.ArrivingFileCandidates.Add(new() { ArrivingFileId = several, VideoId = Video });
            await context.SaveChangesAsync(Token);
        }

        prdb.Answers("/videos/identify", Nothing(siteOnly));
        Assert.Equal(1, (await RunAsync(database)).ItemsHandled);

        using var body = JsonDocument.Parse(Assert.Single(prdb.AskingFor("/videos/identify")).Body);
        Assert.Equal(siteOnly.ToString("D"), Assert.Single(body.RootElement.GetProperty("files").EnumerateArray()).GetProperty("ref").GetString());
        await using var check = database.Scope();
        Assert.Equal(Site, (await check.ServiceProvider.GetRequiredService<FabDbContext>().ArrivingFiles.SingleAsync(row => row.Id == siteOnly, Token)).SiteId);
    }

    [Fact]
    public async Task A_proposal_that_was_already_waiting_is_filed_once_prdb_is_sure()
    {
        var prdb = new FakePrdbApi();
        await using var database = await WithKeyAsync(prdb);
        var id = await AddAsync(database, change: Proposed);
        prdb.Answers("/videos/identify", Results(Named(id, 3, 3)));

        Assert.Equal(1, (await RunAsync(database)).ItemsHandled);

        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var row = await context.ArrivingFiles.SingleAsync(Token);
        Assert.Equal(ArrivingFileState.AwaitingFiling, row.State);
        Assert.Null(row.Reason);
        Assert.Equal(IdentificationConfidence.Strong, row.Confidence);
        Assert.Empty(await context.UnmatchedFiles.ToListAsync(Token));
    }

    [Fact]
    public async Task A_proposal_prdb_repeats_waits_longer_each_time_and_is_no_new_outcome()
    {
        var prdb = new FakePrdbApi();
        await using var database = await WithKeyAsync(prdb);
        var id = await AddAsync(database, change: Proposed);

        foreach (var days in new[] { 1, 2, 4, 7 })
        {
            prdb.Answers("/videos/identify", Results(Named(id, 2, 3)));
            Assert.Equal(1, (await RunAsync(database)).ItemsHandled);
            database.Time.Advance(TimeSpan.FromDays(days) - TimeSpan.FromMinutes(1));
            Assert.Equal(RunResult.NothingToDo, await RunAsync(database));
            database.Time.Advance(TimeSpan.FromMinutes(1));
        }

        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        Assert.Equal(id, (await context.ReviewGroup(ReviewQueueGroup.Proposed).SingleAsync(Token)).Id);
        Assert.Empty(await context.IdentificationOutcomes.ToListAsync(Token));
    }

    [Fact]
    public async Task A_proposal_prdb_no_longer_makes_is_taken_back()
    {
        var prdb = new FakePrdbApi();
        await using var database = await WithKeyAsync(prdb);
        var id = await AddAsync(database, change: Proposed);
        prdb.Answers("/videos/identify", Nothing(id));

        await RunAsync(database);

        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var row = await context.ReviewGroup(ReviewQueueGroup.NoMatch).SingleAsync(Token);
        Assert.Null(row.VideoId);
        Assert.Equal(1, (await context.UnmatchedFiles.SingleAsync(Token)).Asks);
    }

    [Fact]
    public async Task A_proposal_that_comes_with_candidates_is_not_asked_about_again()
    {
        var prdb = new FakePrdbApi();
        await using var database = await WithKeyAsync(prdb);
        var id = await AddAsync(database, change: Proposed);
        prdb.Answers("/videos/identify", Results(
            Named(id, 2, 3).Replace("\"candidates\": []", $"\"candidates\": [\"{Guid.NewGuid()}\"]", StringComparison.Ordinal)));

        Assert.Equal(1, (await RunAsync(database)).ItemsHandled);
        database.Time.Advance(TimeSpan.FromDays(30));
        Assert.Equal(RunResult.NothingToDo, await RunAsync(database));

        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        Assert.Single(await context.ArrivingFileCandidates.ToListAsync(Token));
        Assert.Empty(await context.UnmatchedFiles.ToListAsync(Token));
    }

    [Fact]
    public async Task What_a_person_does_while_prdb_answers_stands()
    {
        var prdb = new FakePrdbApi();
        await using var database = await WithKeyAsync(prdb);
        var decided = await AddAsync(database);
        var dismissed = await AddAsync(database);
        var other = Guid.NewGuid();
        prdb.BeforeReply = async _ =>
        {
            await using var scope = database.Scope();
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            await context.ArrivingFiles.Where(row => row.Id == dismissed).ExecuteDeleteAsync(Token);
            await context.ArrivingFiles.Where(row => row.Id == decided).ExecuteUpdateAsync(update => update
                .SetProperty(row => row.VideoId, other)
                .SetProperty(row => row.Reason, (ArrivingFileReason?)null)
                .SetProperty(row => row.State, ArrivingFileState.AwaitingFiling), Token);
        };
        prdb.Answers("/videos/identify", Results(Named(decided, 2, 2), Named(dismissed, 2, 2)));

        await RunAsync(database);

        await using var check = database.Scope();
        var row = await check.ServiceProvider.GetRequiredService<FabDbContext>().ArrivingFiles.SingleAsync(Token);
        Assert.Equal(other, row.VideoId);
        Assert.Equal(ArrivingFileState.AwaitingFiling, row.State);
        Assert.Null(row.Reason);
    }

    [Fact]
    public async Task A_new_match_for_a_collection_file_prepares_its_preview_again()
    {
        var prdb = new FakePrdbApi();
        await using var database = await WithKeyAsync(prdb);
        var id = await AddAsync(database, change: row => row.DownloadId = null);
        var second = await AddAsync(database, change: row => row.DownloadId = null);
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var root = Guid.NewGuid();
            context.CollectionPreparations.Add(new() { Phase = "Preview", StartedAt = database.Time.GetUtcNow() });
            context.CollectionRoots.Add(new() { Id = root, Path = "/existing" });
            foreach (var file in new[] { id, second })
            {
                context.CollectionFiles.Add(new()
                {
                    Id = file, RootId = root, SourcePath = "/existing/" + file, LastWriteAt = database.Time.GetUtcNow(),
                    Probed = true, PreviewEvidence = "what was shown",
                });
            }

            await context.SaveChangesAsync(Token);
        }

        prdb.Answers("/videos/identify", Results(Named(id, 4, 0), Named(second, 4, 0)));
        await RunAsync(database);

        await using var check = database.Scope();
        var after = check.ServiceProvider.GetRequiredService<FabDbContext>();
        Assert.Equal("Planning", (await after.CollectionPreparations.SingleAsync(Token)).Phase);
        Assert.All(await after.CollectionFiles.ToListAsync(Token), file =>
        {
            Assert.Null(file.PreviewEvidence);
            Assert.Null(file.ApprovedAt);
        });
    }

    private static void Proposed(ArrivingFileRow row)
    {
        row.VideoId = Video;
        row.Confidence = IdentificationConfidence.Probable;
        row.MatchedBy = IdentificationRung.ReleaseName;
    }

    private static async Task<RunResult> RunAsync(TestDatabase database)
    {
        await using var scope = database.Scope();

        return await scope.ServiceProvider.GetRequiredService<UnmatchedFilesRoutine>().RunAsync(null, Token);
    }

    private static async Task<TestDatabase> WithKeyAsync(FakePrdbApi prdb)
    {
        var database = await TestDatabase.CreateAsync(prdb: prdb);
        await using var scope = database.Scope();
        await scope.ServiceProvider.GetRequiredService<FabDbContext>().Installation.ExecuteUpdateAsync(
            update => update.SetProperty(row => row.PrdbApiKey, "prdb-key"), Token);

        return database;
    }

    private static async Task<Guid> AddAsync(
        TestDatabase database,
        ArrivingFileReason? reason = ArrivingFileReason.Unidentified,
        Action<ArrivingFileRow>? change = null)
    {
        var id = Guid.NewGuid();
        var row = new ArrivingFileRow
        {
            Id = id,
            DownloadId = Guid.NewGuid(),
            DerivedReleaseId = "release",
            SourcePath = "/local/" + id,
            ArrivedName = id + ".mkv",
            State = ArrivingFileState.AwaitingIdentification,
            Reason = reason,
            SizeBytes = 1024,
            QualityLabel = "1080p",
            OsHash = "0123456789abcdef",
            ProbeOutcome = ProbeOutcome.Read,
        };
        change?.Invoke(row);
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        context.ArrivingFiles.Add(row);
        await context.SaveChangesAsync(Token);

        return id;
    }

    private static string Nothing(Guid id) => Results($$"""{ "ref": "{{id:D}}", "candidates": [] }""");

    private static string Named(Guid id, int confidence, int matchedBy) => $$"""
        {
          "ref": "{{id:D}}", "videoId": "{{Video}}", "confidence": {{confidence}}, "matchedBy": {{matchedBy}}, "candidates": [],
          "video": { "id": "{{Video}}", "title": "Learnt since", "preNames": [], "actors": [], "images": [] }
        }
        """;

    private static string Results(params string[] results) => $$"""{ "results": [{{string.Join(",", results)}}] }""";
}
