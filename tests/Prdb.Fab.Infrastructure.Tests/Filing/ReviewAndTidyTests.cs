using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Filing;
using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Infrastructure.Filing;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.Tests.Sync;

using Xunit;

namespace Prdb.Fab.Infrastructure.Tests.Filing;

public sealed class ReviewAndTidyTests
{
    [Fact]
    public async Task Contact_sheet_reads_only_an_unchanged_open_file()
    {
        var directory = TemporaryDirectory();
        var path = Path.Combine(directory, "review.mp4");
        await File.WriteAllBytesAsync(path, [1, 2, 3, 4], TestContext.Current.CancellationToken);
        var rendered = new byte[] { 7, 8, 9 };
        var process = new RecordedContactSheetProcess(rendered);

        try
        {
            await using var database = await TestDatabase.CreateAsync(
                also: services => services.AddSingleton<IContactSheetProcess>(process));
            var download = Guid.NewGuid();
            var arrival = Arrival(Guid.NewGuid(), download, path, 4);
            arrival.RuntimeSeconds = 1_653;
            await SeedDownloadAndArrivalsAsync(database, download, arrival);

            await using var scope = database.Scope();
            var sheet = await scope.ServiceProvider.GetRequiredService<ReviewFileContactSheet>()
                .ReadAsync(arrival.Id, TestContext.Current.CancellationToken);

            Assert.Equal(rendered, sheet);
            Assert.Equal(path, process.Path);
            Assert.Equal(1_653, process.RuntimeSeconds);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Contact_sheet_refuses_a_file_that_changed_after_collecting()
    {
        var directory = TemporaryDirectory();
        var path = Path.Combine(directory, "changed.mp4");
        await File.WriteAllBytesAsync(path, [1, 2, 3, 4], TestContext.Current.CancellationToken);
        var process = new RecordedContactSheetProcess([7, 8, 9]);

        try
        {
            await using var database = await TestDatabase.CreateAsync(
                also: services => services.AddSingleton<IContactSheetProcess>(process));
            var download = Guid.NewGuid();
            var arrival = Arrival(Guid.NewGuid(), download, path, 3);
            arrival.RuntimeSeconds = 60;
            await SeedDownloadAndArrivalsAsync(database, download, arrival);

            await using var scope = database.Scope();
            var sheet = await scope.ServiceProvider.GetRequiredService<ReviewFileContactSheet>()
                .ReadAsync(arrival.Id, TestContext.Current.CancellationToken);

            Assert.Null(sheet);
            Assert.Null(process.Path);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Review_queue_exposes_probe_facts_and_known_video_artwork()
    {
        await using var database = await TestDatabase.CreateAsync();
        var download = Guid.NewGuid();
        var videoId = Guid.NewGuid();
        var arrival = Arrival(Guid.NewGuid(), download, "/downloads/review.mkv", 16L * 1024 * 1024 * 1024);
        arrival.VideoId = videoId;
        arrival.RuntimeSeconds = 1_653;
        arrival.QualityLabel = "2160p";
        arrival.Width = 3_840;
        arrival.Height = 2_160;
        arrival.VideoCodec = "h264";
        await SeedDownloadAndArrivalsAsync(database, download, arrival);

        long artworkId;
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            var video = new CatalogueVideoRow
            {
                PrdbId = videoId,
                Title = "Known Video",
                DurationMs = 1_650_000,
                DurationFileCount = 4,
            };
            context.CatalogueVideos.Add(video);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            artworkId = video.Id;
        }

        await using var read = database.Scope();
        var page = await read.ServiceProvider.GetRequiredService<ReviewQueue>()
            .ReadAsync(null, null, 1, TestContext.Current.CancellationToken);
        var entry = Assert.Single(page.Entries);
        Assert.Equal(1_653, entry.RuntimeSeconds);
        Assert.Equal("2160p", entry.Quality);
        Assert.Equal(3_840, entry.Width);
        Assert.Equal(2_160, entry.Height);
        Assert.Equal("h264", entry.VideoCodec);
        Assert.NotNull(entry.Video);
        Assert.Equal(artworkId, entry.Video.ArtworkId);
    }

    /// <summary>Every shape an open entry has, against both statements of ADR 0069's rule.</summary>
    [Fact]
    public async Task What_prdb_names_comes_first_and_a_file_without_a_match_is_only_found_by_asking()
    {
        await using var database = await TestDatabase.CreateAsync();
        var token = TestContext.Current.CancellationToken;
        var download = Guid.NewGuid();
        var entries = new List<ArrivingFileRow>();
        foreach (var reason in Enum.GetValues<ArrivingFileReason>())
            foreach (var names in new[] { true, false })
                foreach (var candidates in new[] { true, false })
                {
                    var row = Arrival(Guid.CreateVersion7(), download, $"/downloads/{reason}-{names}-{candidates}.mkv", 1);
                    row.Reason = reason;
                    row.VideoId = names ? Guid.NewGuid() : null;
                    entries.Add(row);
                }
        await SeedDownloadAndArrivalsAsync(database, download, [.. entries]);

        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        var candidate = new CatalogueVideoRow { PrdbId = Guid.NewGuid(), Title = "Candidate" };
        context.CatalogueVideos.Add(candidate);
        context.ArrivingFileCandidates.AddRange(entries
            .Where(row => row.ArrivedName.EndsWith("-True.mkv", StringComparison.Ordinal))
            .Select(row => new ArrivingFileCandidateRow { ArrivingFileId = row.Id, VideoId = candidate.PrdbId }));
        await context.SaveChangesAsync(token);

        var queue = scope.ServiceProvider.GetRequiredService<ReviewQueue>();
        foreach (var group in Enum.GetValues<ReviewQueueGroup>())
        {
            var expected = entries
                .Where(row => ReviewQueueGroups.Of(
                    row.Reason!.Value,
                    row.VideoId is not null,
                    row.ArrivedName.EndsWith("-True.mkv", StringComparison.Ordinal)) == group)
                .Select(row => row.Id)
                .Order();
            var page = await queue.ReadAsync(group, null, 1, token);
            Assert.Equal(expected, page.Entries.Select(entry => entry.Id).Order());
            Assert.All(page.Entries, entry => Assert.Equal(group, entry.Group));
        }

        var waiting = await queue.ReadAsync(null, null, 1, token);
        Assert.Equal(new ReviewQueueCounts(2, 1, 12, 5), waiting.Counts);
        Assert.Equal(15, waiting.Total);
        Assert.Equal(15, await context.ReviewWaiting().CountAsync(token));
        Assert.Equal(
            [ReviewQueueGroup.Proposed, ReviewQueueGroup.Candidates, ReviewQueueGroup.Library],
            waiting.Entries.Select(entry => entry.Group).Distinct());
        Assert.Equal(waiting.Entries.Select(entry => entry.Group).Order(), waiting.Entries.Select(entry => entry.Group));

        var ofTheDownload = await queue.ReadAsync(null, download, 1, token);
        Assert.Equal(20, ofTheDownload.Total);
        Assert.Equal(ReviewQueueGroup.NoMatch, ofTheDownload.Entries[^1].Group);
    }

    [Fact]
    public async Task Confirm_files_what_was_seen_without_asking_prdb_and_refuses_the_rest_one_by_one()
    {
        var token = TestContext.Current.CancellationToken;
        var prdb = new FakePrdbApi();
        await using var database = await TestDatabase.CreateAsync(prdb: prdb);
        var download = Guid.NewGuid();
        var video = Guid.NewGuid();
        var incomplete = Guid.NewGuid();
        var withdrawn = Guid.NewGuid();
        ArrivingFileRow Proposed(string name, Guid named, string? osHash = "0123456789abcdef")
        {
            var row = Arrival(Guid.NewGuid(), download, $"/downloads/{name}.mkv", 17);
            row.VideoId = named;
            row.Confidence = IdentificationConfidence.Probable;
            row.OsHash = osHash;
            return row;
        }

        var good = Proposed("good", video);
        // The same bytes twice: one Confirmed Assignment, both filed or refused
        // by the ordinary checks.
        var copy = Proposed("copy", video);
        var changed = Proposed("changed", video);
        var stub = Proposed("stub", incomplete);
        var gone = Proposed("gone", withdrawn);
        var unhashed = Proposed("unhashed", video, null);
        await SeedDownloadAndArrivalsAsync(database, download, good, copy, changed, stub, gone, unhashed);
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            await context.Installation.ExecuteUpdateAsync(
                update => update.SetProperty(row => row.PrdbUserHash, "person-hash"), token);
            var site = new CatalogueSiteRow { PrdbId = Guid.NewGuid(), Title = "Site" };
            context.CatalogueVideos.AddRange(
                new CatalogueVideoRow { PrdbId = video, Title = "Seen", Site = site },
                new CatalogueVideoRow { PrdbId = incomplete, Title = "Stub" },
                new CatalogueVideoRow { PrdbId = withdrawn, Title = "Gone", Site = site, Available = false });
            await context.SaveChangesAsync(token);

            var verdict = await scope.ServiceProvider.GetRequiredService<ReviewDecisions>().ConfirmAsync(
                [
                    new(good.Id, video), new(good.Id, video), new(copy.Id, video), new(changed.Id, Guid.NewGuid()),
                    new(stub.Id, incomplete), new(gone.Id, withdrawn), new(unhashed.Id, video),
                    new(Guid.NewGuid(), video),
                ],
                token);
            Assert.Equal(2, verdict.Confirmed);
            Assert.Equal(5, verdict.Refused.Count);
        }

        Assert.Empty(prdb.Requests);
        await using var check = database.Scope();
        var after = check.ServiceProvider.GetRequiredService<FabDbContext>();
        var assignment = await after.ConfirmedAssignments.SingleAsync(token);
        Assert.Equal(video, assignment.VideoId);
        Assert.Equal("person-hash", assignment.UserHash);
        var filing = await after.ArrivingFiles.Where(row => row.Reason == null).ToListAsync(token);
        Assert.Equal(new[] { good.Id, copy.Id }.Order(), filing.Select(row => row.Id).Order());
        Assert.All(filing, row => Assert.Equal(ArrivingFileState.AwaitingFiling, row.State));
        Assert.Equal(4, await after.ArrivingFiles.CountAsync(row => row.Reason == ArrivingFileReason.Unidentified, token));

        // A gate that would not have admitted prdb's answer has no say about a
        // file a person has decided.
        await check.ServiceProvider.GetRequiredService<IdentificationSettings>()
            .SaveAsync(Prdb.Fab.Core.Automation.BeforeDownloadGateChoice.ExactOnly, AfterDownloadGateChoice.ExactOnly, token);
        await using var gated = database.Scope();
        Assert.Equal(2, await gated.ServiceProvider.GetRequiredService<FabDbContext>().ArrivingFiles
            .CountAsync(row => row.Reason == null && row.State == ArrivingFileState.AwaitingFiling, token));
    }

    [Fact]
    public async Task Live_review_search_links_only_known_catalogue_artwork()
    {
        var knownId = Guid.NewGuid();
        var unknownId = Guid.NewGuid();
        var prdb = new FakePrdbApi().Answers(
            "/videos",
            $$"""
            {
              "items": [
                { "id": "{{knownId:D}}", "title": "Known", "siteTitle": "Site", "releaseDate": "2026-01-02", "durationMs": 123000, "durationFileCount": 3 },
                { "id": "{{unknownId:D}}", "title": "Unknown", "siteTitle": "Site", "releaseDate": "2026-01-01" }
              ],
              "page": 1,
              "pageSize": 20,
              "totalCount": 2
            }
            """);
        await using var database = await TestDatabase.CreateAsync(prdb: prdb);
        long artworkId;
        await using (var scope = database.Scope())
        {
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            await context.Installation.ExecuteUpdateAsync(
                update => update.SetProperty(row => row.PrdbApiKey, "prdb-key"),
                TestContext.Current.CancellationToken);
            var known = new CatalogueVideoRow { PrdbId = knownId, Title = "Known" };
            context.CatalogueVideos.Add(known);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            artworkId = known.Id;
        }

        await using var search = database.Scope();
        var page = await search.ServiceProvider.GetRequiredService<ReviewVideoSearch>()
            .SearchAsync("known", null, 1, TestContext.Current.CancellationToken);
        Assert.Equal(2, page.Total);
        Assert.Equal(artworkId, page.Videos.Single(video => video.Id == knownId).ArtworkId);
        Assert.Null(page.Videos.Single(video => video.Id == unknownId).ArtworkId);
    }

    [Fact]
    public async Task File_As_records_a_confirmed_assignment_before_returning_to_filing()
    {
        var chosen = Guid.NewGuid();
        var prdb = new FakePrdbApi().Answers(
            $"/videos/{chosen:D}",
            $$"""{"id":"{{chosen:D}}","title":"Chosen Video","images":[],"actors":[],"preNames":[]}""");
        await using var database = await TestDatabase.CreateAsync(prdb: prdb);
        var download = Guid.NewGuid();
        var arrival = Arrival(Guid.NewGuid(), download, "/downloads/chosen.mkv", 17);
        arrival.OsHash = "0123456789abcdef";
        await SeedDownloadAndArrivalsAsync(database, download, arrival);
        await using (var scope = database.Scope())
        {
            await scope.ServiceProvider.GetRequiredService<FabDbContext>().Installation.ExecuteUpdateAsync(
                update => update
                    .SetProperty(row => row.PrdbApiKey, "prdb-key")
                    .SetProperty(row => row.PrdbUserHash, "person-hash"),
                TestContext.Current.CancellationToken);
            var verdict = await scope.ServiceProvider.GetRequiredService<ReviewDecisions>()
                .FileAsAsync(arrival.Id, chosen, TestContext.Current.CancellationToken);
            Assert.Equal(ReviewDecisionOutcome.QueuedForFiling, verdict.Outcome);
        }

        await using var check = database.Scope();
        var context = check.ServiceProvider.GetRequiredService<FabDbContext>();
        var assignment = await context.ConfirmedAssignments.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(chosen, assignment.VideoId);
        Assert.Equal("person-hash", assignment.UserHash);
        var queued = await context.ArrivingFiles.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Null(queued.Reason);
        Assert.Equal(ArrivingFileState.AwaitingFiling, queued.State);
    }

    [Fact]
    public async Task Delete_confirms_exact_files_records_each_act_and_dismiss_leaves_disk_untouched()
    {
        var directory = TemporaryDirectory();
        var deleted = Path.Combine(directory, "deleted.mkv");
        var dismissed = Path.Combine(directory, "dismissed.mkv");
        await File.WriteAllBytesAsync(deleted, new byte[17], TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(dismissed, new byte[23], TestContext.Current.CancellationToken);

        try
        {
            await using var database = await TestDatabase.CreateAsync();
            var download = Guid.NewGuid();
            var deleteId = Guid.NewGuid();
            var dismissId = Guid.NewGuid();
            await SeedDownloadAndArrivalsAsync(database, download,
                Arrival(deleteId, download, deleted, 17),
                Arrival(dismissId, download, dismissed, 23));

            await using (var scope = database.Scope())
            {
                var queue = scope.ServiceProvider.GetRequiredService<ReviewQueue>();
                var removed = await queue.DeleteAsync([deleteId], TestContext.Current.CancellationToken);
                var left = await queue.DismissAsync([dismissId], TestContext.Current.CancellationToken);
                Assert.Equal(ReviewSelectionOutcome.Deleted, removed.Outcome);
                Assert.Equal(ReviewSelectionOutcome.Dismissed, left.Outcome);
            }

            Assert.False(File.Exists(deleted));
            Assert.True(File.Exists(dismissed));
            await using var check = database.Scope();
            var context = check.ServiceProvider.GetRequiredService<FabDbContext>();
            Assert.Empty(await context.ArrivingFiles.ToListAsync(TestContext.Current.CancellationToken));
            var operation = await context.OperationLogEntries.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("Deleted", operation.Act);
            Assert.Equal(deleted, operation.PathBefore);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Delete_refuses_a_file_whose_confirmed_size_changed()
    {
        var directory = TemporaryDirectory();
        var path = Path.Combine(directory, "changed.mkv");
        await File.WriteAllBytesAsync(path, new byte[18], TestContext.Current.CancellationToken);

        try
        {
            await using var database = await TestDatabase.CreateAsync();
            var download = Guid.NewGuid();
            var id = Guid.NewGuid();
            await SeedDownloadAndArrivalsAsync(database, download, Arrival(id, download, path, 17));

            await using var scope = database.Scope();
            var verdict = await scope.ServiceProvider.GetRequiredService<ReviewQueue>()
                .DeleteAsync([id], TestContext.Current.CancellationToken);
            Assert.Equal(ReviewSelectionOutcome.SelectionChanged, verdict.Outcome);
            Assert.True(File.Exists(path));
            Assert.Empty(await scope.ServiceProvider.GetRequiredService<FabDbContext>()
                .OperationLogEntries.ToListAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Tidy_removes_only_fixed_leftovers_after_every_review_row_has_exited()
    {
        var root = TemporaryDirectory();
        var job = Path.Combine(root, "job");
        Directory.CreateDirectory(job);
        var leftover = Path.Combine(job, "sample.nfo");
        var unsupported = Path.Combine(job, "keep.dat");
        await File.WriteAllTextAsync(leftover, "remove", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(unsupported, "keep", TestContext.Current.CancellationToken);

        try
        {
            await using var database = await TestDatabase.CreateAsync();
            var download = Guid.NewGuid();
            await SeedDownloadAndArrivalsAsync(
                database,
                download,
                Arrival(Guid.NewGuid(), download, Path.Combine(job, "review.mkv"), 1));
            await ConfigureTidyAsync(database, root);

            await using (var scope = database.Scope())
            {
                var routine = scope.ServiceProvider.GetRequiredService<TidyUpRoutine>();
                Assert.Equal(0, (await routine.RunAsync(null, TestContext.Current.CancellationToken)).ItemsHandled);
                await scope.ServiceProvider.GetRequiredService<FabDbContext>().ArrivingFiles.ExecuteDeleteAsync(
                    TestContext.Current.CancellationToken);
            }

            await using (var scope = database.Scope())
            {
                var result = await scope.ServiceProvider.GetRequiredService<TidyUpRoutine>()
                    .RunAsync(null, TestContext.Current.CancellationToken);
                Assert.Equal(1, result.ItemsHandled);
            }

            Assert.False(File.Exists(leftover));
            Assert.True(File.Exists(unsupported));
            await using var check = database.Scope();
            var context = check.ServiceProvider.GetRequiredService<FabDbContext>();
            Assert.NotNull((await context.Downloads.SingleAsync(TestContext.Current.CancellationToken)).TidiedAt);
            Assert.Equal("Tidied", (await context.OperationLogEntries.SingleAsync(TestContext.Current.CancellationToken)).Act);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Tidy_never_walks_a_top_level_directory_link_when_removing_empty_directories()
    {
        var root = TemporaryDirectory();
        var external = TemporaryDirectory();
        var job = Path.Combine(root, "job");
        Directory.CreateDirectory(job);
        var externalEmpty = Directory.CreateDirectory(Path.Combine(external, "empty")).FullName;
        var link = Path.Combine(job, "linked");

        try
        {
            SymbolicLinks.ToDirectory(link, external);

            await using var database = await TestDatabase.CreateAsync();
            await SeedDownloadAndArrivalsAsync(database, Guid.NewGuid());
            await ConfigureTidyAsync(database, root);
            await using var scope = database.Scope();
            await scope.ServiceProvider.GetRequiredService<TidyUpRoutine>()
                .RunAsync(null, TestContext.Current.CancellationToken);

            Assert.True(Directory.Exists(externalEmpty));
            Assert.True(Directory.Exists(link));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
            Directory.Delete(external, recursive: true);
        }
    }

    [Theory]
    [InlineData(".hidden")]
    [InlineData("#snapshot")]
    public async Task Tidy_leaves_ignored_top_level_directories_and_their_children_untouched(string name)
    {
        var root = TemporaryDirectory();
        var job = Path.Combine(root, "job");
        var ignored = Directory.CreateDirectory(Path.Combine(job, name, "empty")).FullName;
        var ordinary = Directory.CreateDirectory(Path.Combine(job, "ordinary", "empty")).FullName;

        try
        {
            await using var database = await TestDatabase.CreateAsync();
            await SeedDownloadAndArrivalsAsync(database, Guid.NewGuid());
            await ConfigureTidyAsync(database, root);
            await using var scope = database.Scope();
            await scope.ServiceProvider.GetRequiredService<TidyUpRoutine>()
                .RunAsync(null, TestContext.Current.CancellationToken);

            Assert.True(Directory.Exists(ignored));
            Assert.False(Directory.Exists(ordinary));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Tidy_never_uses_the_parent_of_single_file_storage()
    {
        var root = TemporaryDirectory();
        var storage = Path.Combine(root, "video.mkv");
        var neighbour = Path.Combine(root, "neighbour.nfo");
        await File.WriteAllTextAsync(storage, "video", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(neighbour, "keep", TestContext.Current.CancellationToken);

        try
        {
            await using var database = await TestDatabase.CreateAsync();
            await SeedDownloadAndArrivalsAsync(database, Guid.NewGuid());
            await ConfigureTidyAsync(database, root, "/sab/video.mkv");
            await using var scope = database.Scope();
            await scope.ServiceProvider.GetRequiredService<TidyUpRoutine>()
                .RunAsync(null, TestContext.Current.CancellationToken);
            Assert.True(File.Exists(neighbour));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Replace_is_durable_then_runs_once_in_the_serial_file_lane()
    {
        var root = TemporaryDirectory();
        var entryDirectory = Path.Combine(root, "Entry");
        Directory.CreateDirectory(entryDirectory);
        var filedPath = Path.Combine(entryDirectory, "Entry.mkv");
        var sourcePath = Path.Combine(root, "replacement.mkv");
        await File.WriteAllBytesAsync(filedPath, [1, 1, 1, 1], TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(sourcePath, [2, 2, 2, 2], TestContext.Current.CancellationToken);

        try
        {
            await using var database = await TestDatabase.CreateAsync();
            var download = Guid.NewGuid();
            var video = Guid.NewGuid();
            var arrival = Arrival(Guid.NewGuid(), download, sourcePath, 4);
            arrival.Reason = ArrivingFileReason.Duplicate;
            arrival.VideoId = video;
            arrival.QualityLabel = "1080p";
            await SeedDownloadAndArrivalsAsync(database, download, arrival);
            await using (var scope = database.Scope())
            {
                var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
                context.LibraryEntries.Add(new LibraryEntryRow
                {
                    VideoId = video,
                    EntryDirectory = entryDirectory,
                    FiledAt = database.Time.GetUtcNow(),
                });
                context.VideoFiles.Add(new VideoFileRow
                {
                    Id = Guid.NewGuid(),
                    LibraryEntryVideoId = video,
                    FiledPath = filedPath,
                    QualityLabel = "1080p",
                    SizeBytes = 4,
                });
                await context.SaveChangesAsync(TestContext.Current.CancellationToken);

                var displaced = await context.VideoFiles.SingleAsync(TestContext.Current.CancellationToken);
                context.LibraryVerifications.Add(new LibraryVerificationRow
                {
                    VideoFileId = displaced.Id,
                    Outcome = LibraryVerification.Mismatched,
                });
                context.IdentificationFlags.Add(new IdentificationFlagRow
                {
                    VideoFileId = displaced.Id,
                    VideoId = video,
                    Reason = "About the displaced file",
                });
                await context.SaveChangesAsync(TestContext.Current.CancellationToken);

                var queued = await scope.ServiceProvider.GetRequiredService<ReviewDecisions>()
                    .ReplaceAsync(arrival.Id, TestContext.Current.CancellationToken);
                Assert.Equal(ReviewDecisionOutcome.QueuedForReplacement, queued.Outcome);
                Assert.True(File.Exists(sourcePath));
            }

            await using (var scope = database.Scope())
            {
                var routine = scope.ServiceProvider.GetRequiredService<FilingRoutine>();
                Assert.Equal(1, (await routine.RunAsync(null, TestContext.Current.CancellationToken)).ItemsHandled);
                Assert.Same(RunResult.NothingToDo, await routine.RunAsync(null, TestContext.Current.CancellationToken));
            }

            Assert.Equal([2, 2, 2, 2], await File.ReadAllBytesAsync(filedPath, TestContext.Current.CancellationToken));
            Assert.False(File.Exists(sourcePath));
            await using var check = database.Scope();
            var checkedContext = check.ServiceProvider.GetRequiredService<FabDbContext>();
            Assert.Empty(await checkedContext.ArrivingFiles.ToListAsync(TestContext.Current.CancellationToken));
            Assert.Equal("Replaced", (await checkedContext.OperationLogEntries.SingleAsync(TestContext.Current.CancellationToken)).Act);
            Assert.Empty(await checkedContext.LibraryVerifications.ToListAsync(TestContext.Current.CancellationToken));
            Assert.Empty(await checkedContext.IdentificationFlags.ToListAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_interrupted_replacement_is_finished_rather_than_deleted_or_dismissed(bool delete)
    {
        var token = TestContext.Current.CancellationToken;
        var root = TemporaryDirectory();
        try
        {
            await using var database = await TestDatabase.CreateAsync();
            var (id, filedPath, sourcePath) = await QueueReplacementAsync(database, root);
            // The process stopped after the new file was moved into place.
            File.Copy(sourcePath, filedPath, overwrite: true);

            await using (var scope = database.Scope())
            {
                var queue = scope.ServiceProvider.GetRequiredService<ReviewQueue>();
                var verdict = delete ? await queue.DeleteAsync([id], token) : await queue.DismissAsync([id], token);
                Assert.Equal(ReviewSelectionOutcome.SelectionChanged, verdict.Outcome);
                Assert.True(File.Exists(sourcePath));
                Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<FabDbContext>().ArrivingFiles.CountAsync(token));
            }

            await using (var scope = database.Scope())
                await scope.ServiceProvider.GetRequiredService<FilingRoutine>().RunAsync(null, token);

            await using var check = database.Scope();
            var context = check.ServiceProvider.GetRequiredService<FabDbContext>();
            Assert.Equal(6, (await context.VideoFiles.SingleAsync(token)).SizeBytes);
            Assert.Equal("Replaced", (await context.OperationLogEntries.SingleAsync(token)).Act);
            Assert.False(File.Exists(sourcePath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task A_replacement_that_has_not_started_can_still_be_dismissed()
    {
        var token = TestContext.Current.CancellationToken;
        var root = TemporaryDirectory();
        try
        {
            await using var database = await TestDatabase.CreateAsync();
            var (id, filedPath, sourcePath) = await QueueReplacementAsync(database, root);
            await using var scope = database.Scope();
            var verdict = await scope.ServiceProvider.GetRequiredService<ReviewQueue>().DismissAsync([id], token);
            Assert.Equal(ReviewSelectionOutcome.Dismissed, verdict.Outcome);
            Assert.True(File.Exists(sourcePath));
            Assert.Equal(4, new FileInfo(filedPath).Length);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_replacement_whose_filed_copy_left_the_Library_returns_to_ordinary_filing(bool alreadyPlaced)
    {
        var token = TestContext.Current.CancellationToken;
        var root = TemporaryDirectory();
        try
        {
            await using var database = await TestDatabase.CreateAsync();
            var (id, filedPath, sourcePath) = await QueueReplacementAsync(database, root);
            await using (var scope = database.Scope())
            {
                var file = await scope.ServiceProvider.GetRequiredService<FabDbContext>().VideoFiles.SingleAsync(token);
                var deleted = await scope.ServiceProvider.GetRequiredService<LibraryEntryDeletion>()
                    .DeleteAsync(file.LibraryEntryVideoId, [file.Id], token);
                Assert.Equal(LibraryEntryDeleteOutcome.Deleted, deleted!.Outcome);
            }

            if (alreadyPlaced)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(filedPath)!);
                File.Copy(sourcePath, filedPath);
            }

            await using (var scope = database.Scope())
                await scope.ServiceProvider.GetRequiredService<FilingRoutine>().RunAsync(null, token);

            Assert.True(File.Exists(sourcePath));
            await using var check = database.Scope();
            var arrival = await check.ServiceProvider.GetRequiredService<FabDbContext>().ArrivingFiles
                .SingleAsync(row => row.Id == id, token);
            Assert.Null(arrival.Reason);
            Assert.Equal(alreadyPlaced ? ArrivingFileState.Filing : ArrivingFileState.AwaitingFiling, arrival.State);
            Assert.Equal(alreadyPlaced ? filedPath : null, arrival.IntendedPath);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task File_as_only_copy_keeps_a_Library_record_whose_directory_is_back(bool present)
    {
        var token = TestContext.Current.CancellationToken;
        var root = TemporaryDirectory();
        try
        {
            await using var database = await TestDatabase.CreateAsync();
            var download = Guid.NewGuid();
            var video = Guid.NewGuid();
            var arrival = Arrival(Guid.NewGuid(), download, Path.Combine(root, "new.mkv"), 4);
            arrival.Reason = ArrivingFileReason.EntryMissing;
            arrival.State = ArrivingFileState.AwaitingFiling;
            arrival.VideoId = video;
            arrival.QualityLabel = "720p";
            await SeedDownloadAndArrivalsAsync(database, download, arrival);
            var entryDirectory = Path.Combine(root, "Entry");
            if (present) Directory.CreateDirectory(entryDirectory);
            await using var scope = database.Scope();
            var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
            context.LibraryEntries.Add(new LibraryEntryRow { VideoId = video, EntryDirectory = entryDirectory });
            context.VideoFiles.Add(new VideoFileRow
            {
                Id = Guid.NewGuid(),
                LibraryEntryVideoId = video,
                FiledPath = Path.Combine(entryDirectory, "Entry.mkv"),
                QualityLabel = "1080p",
                SizeBytes = 4,
            });
            await context.SaveChangesAsync(token);

            var verdict = await scope.ServiceProvider.GetRequiredService<ReviewDecisions>()
                .FileAsOnlyCopyAsync(arrival.Id, token);

            Assert.Equal(ReviewDecisionOutcome.QueuedForFiling, verdict.Outcome);
            Assert.Equal(present ? 1 : 0, await context.LibraryEntries.CountAsync(token));
            Assert.Equal(present ? 1 : 0, await context.VideoFiles.CountAsync(token));
            var queued = await context.ArrivingFiles.AsNoTracking().SingleAsync(token);
            Assert.Null(queued.Reason);
            Assert.Equal(ArrivingFileState.AwaitingFiling, queued.State);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task A_review_delete_whose_request_is_aborted_still_records_the_file_that_is_gone()
    {
        var token = TestContext.Current.CancellationToken;
        var root = TemporaryDirectory();
        try
        {
            var path = Path.Combine(root, "gone.mkv");
            await File.WriteAllBytesAsync(path, new byte[17], token);
            await using var database = await TestDatabase.CreateAsync();
            var download = Guid.NewGuid();
            var arrival = Arrival(Guid.NewGuid(), download, path, 17);
            await SeedDownloadAndArrivalsAsync(database, download, arrival);
            using var request = new CancellationTokenSource();
            await using (var scope = database.Scope())
            {
                var queue = ActivatorUtilities.CreateInstance<ReviewQueue>(
                    scope.ServiceProvider,
                    new LibraryEntryDeletionTests.AbortingTime(request));
                Assert.Equal(ReviewSelectionOutcome.Deleted, (await queue.DeleteAsync([arrival.Id], request.Token)).Outcome);
            }

            Assert.False(File.Exists(path));
            await using var check = database.Scope();
            var context = check.ServiceProvider.GetRequiredService<FabDbContext>();
            Assert.Empty(await context.ArrivingFiles.ToListAsync(token));
            Assert.Equal("Deleted", (await context.OperationLogEntries.SingleAsync(token)).Act);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A Duplicate a person chose to replace the filed copy with, waiting for the File lane.</summary>
    private static async Task<(Guid Id, string FiledPath, string SourcePath)> QueueReplacementAsync(
        TestDatabase database,
        string root)
    {
        var token = TestContext.Current.CancellationToken;
        var entryDirectory = Path.Combine(root, "Entry");
        Directory.CreateDirectory(entryDirectory);
        var filedPath = Path.Combine(entryDirectory, "Entry.mkv");
        var sourcePath = Path.Combine(root, "replacement.mkv");
        await File.WriteAllBytesAsync(filedPath, [1, 1, 1, 1], token);
        await File.WriteAllBytesAsync(sourcePath, [2, 2, 2, 2, 2, 2], token);
        var download = Guid.NewGuid();
        var video = Guid.NewGuid();
        var arrival = Arrival(Guid.NewGuid(), download, sourcePath, 6);
        arrival.Reason = ArrivingFileReason.Duplicate;
        arrival.VideoId = video;
        arrival.QualityLabel = "1080p";
        await SeedDownloadAndArrivalsAsync(database, download, arrival);
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        context.LibraryEntries.Add(new LibraryEntryRow { VideoId = video, EntryDirectory = entryDirectory });
        context.VideoFiles.Add(new VideoFileRow
        {
            Id = Guid.NewGuid(),
            LibraryEntryVideoId = video,
            FiledPath = filedPath,
            QualityLabel = "1080p",
            SizeBytes = 4,
        });
        await context.SaveChangesAsync(token);
        Assert.Equal(
            ReviewDecisionOutcome.QueuedForReplacement,
            (await scope.ServiceProvider.GetRequiredService<ReviewDecisions>().ReplaceAsync(arrival.Id, token)).Outcome);
        return (arrival.Id, filedPath, sourcePath);
    }

    private static ArrivingFileRow Arrival(Guid id, Guid download, string path, long size) => new()
    {
        Id = id,
        DownloadId = download,
        IndexerId = Guid.NewGuid(),
        DerivedReleaseId = "release",
        SourcePath = path,
        ArrivedName = Path.GetFileName(path),
        IsOnDisk = true,
        State = ArrivingFileState.AwaitingIdentification,
        Reason = ArrivingFileReason.Unidentified,
        SizeBytes = size,
        ProbeOutcome = ProbeOutcome.Read,
    };

    private static async Task SeedDownloadAndArrivalsAsync(
        TestDatabase database,
        Guid download,
        params ArrivingFileRow[] arrivals)
    {
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        context.Downloads.Add(new DownloadRow
        {
            Id = download,
            VideoId = Guid.NewGuid(),
            IndexerId = Guid.NewGuid(),
            DerivedReleaseId = "release",
            SubmittedName = "Download",
            State = DownloadState.Collected,
            Storage = "/sab/job",
            OutstandingSince = database.Time.GetUtcNow(),
            CreatedAt = database.Time.GetUtcNow(),
        });
        context.ArrivingFiles.AddRange(arrivals);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task ConfigureTidyAsync(
        TestDatabase database,
        string root,
        string storage = "/sab/job")
    {
        await using var scope = database.Scope();
        var context = scope.ServiceProvider.GetRequiredService<FabDbContext>();
        await context.Installation.ExecuteUpdateAsync(
            update => update
                .SetProperty(row => row.PathMappingFrom, "/sab")
                .SetProperty(row => row.PathMappingTo, root)
                .SetProperty(row => row.DeleteLeftovers, true),
            TestContext.Current.CancellationToken);
        await context.Downloads.ExecuteUpdateAsync(
            update => update.SetProperty(row => row.Storage, storage),
            TestContext.Current.CancellationToken);
    }

    private static string TemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "prdb-fab-review", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class RecordedContactSheetProcess(byte[] bytes) : IContactSheetProcess
    {
        public string? Path { get; private set; }
        public long? RuntimeSeconds { get; private set; }

        public Task<ContactSheetProcessResult> RunAsync(
            string path,
            long runtimeSeconds,
            CancellationToken cancellationToken)
        {
            Path = path;
            RuntimeSeconds = runtimeSeconds;
            return Task.FromResult(new ContactSheetProcessResult(0, bytes, false));
        }
    }
}
