using System.Data.Common;
using System.Text.Json;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

using Prdb.Fab.Core.Access;
using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Backup;
using Prdb.Fab.Core.Catalogue;
using Prdb.Fab.Core.Connections;
using Prdb.Fab.Core.Filing;
using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Reporting;
using Prdb.Fab.Core.Sync;
using Prdb.Fab.Infrastructure.Backup;
using Prdb.Fab.Infrastructure.Persistence;

using Xunit;

namespace Prdb.Fab.Infrastructure.Tests.Backup;

/// <summary>
/// ADR 0009's document, and the three things ADR 0033 requires of it: the
/// boundary runs between tables, every reference out of it is an identifier
/// somebody outside owns, and the format is not the schema.
/// </summary>
public sealed class BackupTests
{

    /// <summary>
    /// The mechanical half of "generate or verify the table list from the
    /// model". A table that begins crossing the boundary fails here, and so does
    /// a section of the document that no table fills — which is the same mistake
    /// read from the other end.
    /// </summary>
    [Fact]
    public void Every_exported_table_has_a_section_and_every_section_a_table()
    {
        Assert.Empty(BackupSections.Unaccounted(TheModel()));
        Assert.Equal(23, BackupSections.Carried.Count);
    }

    /// <summary>
    /// And the check is not decoration: a Backup refuses to be built while the
    /// pairing and the model disagree, rather than writing a document with a
    /// hole where a table should be.
    /// </summary>
    [Fact]
    public void A_table_without_a_section_is_a_refusal_rather_than_a_gap()
    {
        var complaint = Assert.Throws<InvalidOperationException>(
            () => BackupSections.MustCover(WithoutASection()));

        Assert.Contains("session", complaint.Message, StringComparison.Ordinal);
        Assert.Contains("no section of the document carries it", complaint.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The same check one level down, and this is what says it is not vacuous:
    /// a table that stops holding a column the document still carries is a
    /// refusal too. ADR 0033 exports a table whole, so a column is not
    /// something the document may quietly disagree about.
    /// </summary>
    [Fact]
    public void A_column_the_document_cannot_place_is_a_refusal_too()
    {
        var builder = new ModelBuilder();

        builder.Entity<IndexerRow>().ToTable("indexer");
        builder.Entity<IndexerRow>().Ignore(row => row.DailyQueryBudget);
        builder.Entity<IndexerRow>().Declares(ExportClass.Exported);

        Assert.Contains(
            BackupSections.Unaccounted(builder.FinalizeModel()),
            complaint => complaint.Contains("Indexers.DailyQueryBudget", StringComparison.Ordinal)
                && complaint.Contains("does not hold", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Every_exported_table_is_in_the_document_and_no_other_table_is()
    {
        await using var database = await TestDatabase.CreateAsync();
        await APopulatedInstallation.SeedAsync(database);

        var document = await ReadAsync(database);

        Assert.Equal(BackupFormat.Version, document.FormatVersion);
        Assert.Equal(database.Time.GetUtcNow(), document.WrittenAt);
        Assert.False(string.IsNullOrWhiteSpace(document.ToolVersion));

        Assert.Equal("/library", document.Installation.LibraryRoot);
        Assert.Equal("hashed", document.Installation.PasswordHash);
        Assert.Equal("prdb-key", document.Installation.PrdbApiKey);
        Assert.Equal(OnboardingStep.Complete, document.Installation.OnboardingStep);

        // ADR 0006's admission sets ship as data, so the document carries them
        // without anything in this test writing one.
        Assert.NotEmpty(document.GateAdmissions);

        Assert.Equal("An Indexer", Assert.Single(document.Indexers).Name);
        Assert.Equal("indexer-key", Assert.Single(document.Indexers).ApiKey);
        Assert.Equal("A Rule", Assert.Single(document.AutomationRules).Name);
        Assert.Equal(
            new BackupAutomationRuleIndexer(APopulatedInstallation.Rule, APopulatedInstallation.Indexer),
            Assert.Single(document.AutomationRuleIndexers));
        Assert.Equal(APopulatedInstallation.Video, Assert.Single(document.LibraryEntries).VideoId);
        Assert.Equal("quality", Assert.Single(document.VideoFiles).QualityLabel);
        Assert.Equal("A.Release.1080p", Assert.Single(document.Downloads).SubmittedName);
        Assert.Equal("A Rule", Assert.Single(document.DownloadOriginRules).RuleName);
        Assert.Equal(ArrivingFileState.AwaitingFiling, Assert.Single(document.ArrivingFiles).State);
        Assert.Equal(
            new BackupArrivingFileCandidate(APopulatedInstallation.Arriving, APopulatedInstallation.OtherVideo),
            Assert.Single(document.ArrivingFileCandidates));
        Assert.Equal(FulfilmentQuality.P1080, Assert.Single(document.ReportedStates).Quality);
        Assert.Equal("os-hash", Assert.Single(document.ConfirmedAssignments).OsHash);
        Assert.Equal("Moved", Assert.Single(document.OperationLog).Act);
        Assert.Equal(AccountPreferenceKind.WantedVideo, Assert.Single(document.AccountPreferenceWrites).Kind);
        Assert.Equal(
            APopulatedInstallation.VideoFile,
            Assert.Single(document.IdentificationFlags).VideoFileId);
        Assert.Equal(
            PreviewPublicationState.Sent,
            Assert.Single(document.PreviewPublications).State);

        // Nothing from a cache table has a section of its own, which is the
        // other half of ADR 0033's boundary: the Catalogue, the APopulatedInstallation.Indexer Cache,
        // the Artwork Cache and the Routine history are all refetchable and all
        // absent.
        var written = JsonSerializer.Deserialize<JsonElement>(BackupJson.Write(document));
        var sections = written.EnumerateObject().Select(property => property.Name).ToArray();

        Assert.Equal(
            [
                "formatVersion",
                "toolVersion",
                "writtenAt",
                "installation",
                "gateAdmissions",
                "indexers",
                "automationRules",
                "automationRuleIndexers",
                "libraryEntries",
                "videoFiles",
                "downloads",
                "downloadOriginRules",
                "arrivingFiles",
                "arrivingFileCandidates",
                "reportedStates",
                "confirmedAssignments",
                "operationLog",
                "accountPreferenceWrites",
                "identificationFlags",
                "previewPublications",
                "collectionPreparations",
                "collectionRoots",
                "collectionFiles",
                "autopilotBaselines",
                "autopilotMemberships",
                "collectionUndos",
            ],
            sections);
    }

    /// <summary>
    /// ADR 0033: absolute in the database, root-relative in the document, and
    /// the root travels with the path because one Operation Log entry spans
    /// both of them.
    /// </summary>
    [Fact]
    public async Task Paths_are_carried_against_the_root_each_belongs_to()
    {
        await using var database = await TestDatabase.CreateAsync();
        await APopulatedInstallation.SeedAsync(database);

        var document = await ReadAsync(database);
        var roots = new BackupRoots("/library", "/downloads");

        Assert.Equal(
            new BackupPath(BackupRoot.Library, "A Site/An Entry"),
            Assert.Single(document.LibraryEntries).EntryDirectory);
        Assert.Equal(
            new BackupPath(BackupRoot.Library, "A Site/An Entry/video.mkv"),
            Assert.Single(document.VideoFiles).FiledPath);
        Assert.Equal(
            new BackupPath(BackupRoot.Downloads, "A.Release.1080p/video.mkv"),
            Assert.Single(document.ArrivingFiles).SourcePath);
        Assert.Equal(
            new BackupPath(BackupRoot.Library, "A Site/An Entry/video.mkv"),
            Assert.Single(document.ArrivingFiles).IntendedPath);

        var logged = Assert.Single(document.OperationLog);
        Assert.Equal(new BackupPath(BackupRoot.Downloads, "A.Release.1080p/video.mkv"), logged.PathBefore);
        Assert.Equal(new BackupPath(BackupRoot.Library, "A Site/An Entry/video.mkv"), logged.PathAfter);
        Assert.Null(logged.DisplacedPath);

        // The same roots put every one of them back where it came from, which
        // is what Restore will do with roots the user re-answers.
        Assert.Equal(Path.Combine("/downloads", "A.Release.1080p", "video.mkv"), roots.Absolute(logged.PathBefore!));
        Assert.Equal(Path.Combine("/library", "A Site", "An Entry", "video.mkv"), roots.Absolute(logged.PathAfter!));
    }

    /// <summary>
    /// ADR 0033's closure rule, at the one place in the schema where an exported
    /// row holds a local surrogate: the What's New marker points at a Catalogue
    /// row by its integer id, and the document carries prdb's own id instead.
    /// Without the translation a restored installation would point at whatever
    /// row happened to land on that integer.
    /// </summary>
    [Fact]
    public async Task The_whats_new_marker_crosses_the_boundary_as_prdbs_video_id()
    {
        await using var database = await TestDatabase.CreateAsync();
        var seeded = await APopulatedInstallation.SeedAsync(database);

        var document = await ReadAsync(database);

        Assert.Equal(APopulatedInstallation.Video, document.Installation.WhatsNewObservedVideo);
        Assert.Equal(database.Time.GetUtcNow(), document.Installation.WhatsNewObservedAt);

        // The local surrogate is the one thing that must not travel: the
        // integer means whatever the restored Catalogue happens to put on it.
        Assert.DoesNotContain(
            $"\"whatsNewObservedVideo\": {seeded.LocalVideoId}",
            BackupJson.Write(document),
            StringComparison.Ordinal);
    }

    /// <summary>
    /// ADR 0009: the format version is not the EF schema version, or every
    /// migration would be a format break. <c>Core</c> cannot see EF at all
    /// (ADR 0035, and <c>ArchitectureTests.Core_declares_no_dependencies</c>),
    /// so what is left to assert is that nothing about the schema leaked into
    /// the envelope.
    /// </summary>
    [Fact]
    public async Task The_format_version_says_nothing_about_the_schema()
    {
        await using var database = await TestDatabase.CreateAsync();
        await APopulatedInstallation.SeedAsync(database);

        var document = await ReadAsync(database);
        var written = BackupJson.Write(document);

        Assert.Equal(BackupFormat.Version, document.FormatVersion);

        await using var scope = database.Scope();
        var applied = await scope.ServiceProvider.GetRequiredService<FabDbContext>()
            .Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);

        foreach (var migration in applied)
        {
            Assert.DoesNotContain(migration, written, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The document survives being written and read again. Compared as text
    /// rather than as records, because a record holding lists compares its
    /// lists by reference — and text is what actually travels.
    /// </summary>
    [Fact]
    public async Task A_document_round_trips_through_its_file()
    {
        await using var database = await TestDatabase.CreateAsync();
        await APopulatedInstallation.SeedAsync(database);

        var written = BackupJson.Write(await ReadAsync(database));
        var read = BackupJson.Read(written);

        Assert.NotNull(read);
        Assert.Equal(written, BackupJson.Write(read));
        Assert.Equal(APopulatedInstallation.Video, Assert.Single(read.LibraryEntries).VideoId);
        Assert.Equal(
            new BackupPath(BackupRoot.Downloads, "A.Release.1080p/video.mkv"),
            Assert.Single(read.ArrivingFiles).SourcePath);
        Assert.Equal("[\"leftover.nfo\"]", Assert.Single(read.OperationLog).LeftoverNamesJson);
    }

    /// <summary>
    /// ADR 0009 wants a document a person can open and read. Two properties of
    /// that: an enumeration is its name rather than its ordinal, and a title
    /// nobody can spell in ASCII is not escaped into hexadecimal.
    /// </summary>
    [Fact]
    public async Task The_document_is_written_to_be_read()
    {
        await using var database = await TestDatabase.CreateAsync();
        await APopulatedInstallation.SeedAsync(database);

        var written = BackupJson.Write(await ReadAsync(database));

        Assert.Contains("\"onboardingStep\": \"Complete\"", written, StringComparison.Ordinal);
        Assert.Contains("Müller & Söhne", written, StringComparison.Ordinal);
        Assert.DoesNotContain("\\u00", written, StringComparison.Ordinal);
        Assert.Contains("\n", written, StringComparison.Ordinal);
    }

    /// <summary>
    /// Nothing prdb holds is in the file: not the Catalogue, not the APopulatedInstallation.Indexer
    /// Cache. A Backup of an installation that holds both carries neither.
    /// </summary>
    [Fact]
    public async Task Nothing_the_tool_can_fetch_again_is_in_the_document()
    {
        await using var database = await TestDatabase.CreateAsync();
        await APopulatedInstallation.SeedAsync(database);

        var written = BackupJson.Write(await ReadAsync(database));

        Assert.DoesNotContain("A Catalogue Title", written, StringComparison.Ordinal);
        Assert.DoesNotContain("A Cached Release", written, StringComparison.Ordinal);
    }

    /// <summary>
    /// ADR 0009: nothing has to be quiesced for an export, which is only true
    /// while its transaction is a reader's. What is written meanwhile is not in
    /// the document either, because the document is one view.
    /// </summary>
    [Fact]
    public async Task A_write_during_the_export_is_neither_blocked_nor_in_it()
    {
        var interleave = new AfterInstallationRead();
        await using var database = await TestDatabase.CreateAsync(also: services =>
            services.AddDbContext<FabDbContext>(options => options.AddInterceptors(interleave)));
        await APopulatedInstallation.SeedAsync(database);
        var written = 0;

        interleave.Next = async () =>
        {
            await using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder(database.Location.ConnectionString)
                {
                    DefaultTimeout = 1,
                    Pooling = false,
                }.ConnectionString);
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE indexer SET name = 'Renamed meanwhile'";
            written = await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        };

        var document = await ReadAsync(database);

        Assert.Equal(1, written);
        Assert.Equal("An Indexer", Assert.Single(document.Indexers).Name);
    }

    private static async Task<BackupDocument> ReadAsync(TestDatabase database)
    {
        await using var scope = database.Scope();

        return await scope.ServiceProvider.GetRequiredService<Backups>()
            .ReadAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// The model with one exported table the pairing does not know about. The
    /// <c>Session</c> row is the one table ADR 0010 keeps out of the Backup on
    /// purpose, which makes it the honest stand-in for a table somebody exports
    /// later and forgets to carry.
    /// </summary>
    private static IModel WithoutASection()
    {
        var builder = new ModelBuilder();

        builder.Entity<SessionRow>().ToTable("session");
        builder.Entity<SessionRow>().Declares(ExportClass.Exported);

        return builder.FinalizeModel();
    }

    private static IModel TheModel()
    {
        var options = new DbContextOptionsBuilder<FabDbContext>()
            .UseSqlite("Data Source=schema-only.db")
            .Options;

        using var context = new FabDbContext(options);

        return context.Model;
    }

    /// <summary>Runs something once the export has taken its snapshot.</summary>
    private sealed class AfterInstallationRead : DbCommandInterceptor
    {
        public Func<Task>? Next { get; set; }

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            if (Next is { } next && command.CommandText.Contains("FROM \"installation\"", StringComparison.Ordinal))
            {
                Next = null;
                await next();
            }

            return result;
        }
    }
}
