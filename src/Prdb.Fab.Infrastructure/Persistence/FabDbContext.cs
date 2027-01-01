using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using Prdb.Fab.Core.Access;
using Prdb.Fab.Core.Catalogue;
using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Filing;
using Prdb.Fab.Core.Reporting;
using Prdb.Fab.Core.Automation;

namespace Prdb.Fab.Infrastructure.Persistence;

/// <summary>
/// The physical glossary from ADR 0033, grown one writer at a time. Release
/// discovery, acquisition and arrival identification have their writers;
/// filing the bytes and the remaining tables arrive with theirs.
/// </summary>
public sealed class FabDbContext(DbContextOptions<FabDbContext> options) : DbContext(options)
{
    public DbSet<CollectionUndoRow> CollectionUndos => Set<CollectionUndoRow>();
    public DbSet<NotificationDeliveryRow> NotificationDeliveries => Set<NotificationDeliveryRow>();

    public DbSet<CollectionPreparationRow> CollectionPreparations => Set<CollectionPreparationRow>();
    public DbSet<CollectionRootRow> CollectionRoots => Set<CollectionRootRow>();
    public DbSet<CollectionWalkRow> CollectionWalks => Set<CollectionWalkRow>();
    public DbSet<CollectionFileRow> CollectionFiles => Set<CollectionFileRow>();
    public DbSet<AutopilotBaselineRow> AutopilotBaselines => Set<AutopilotBaselineRow>();
    public DbSet<AutopilotMembershipRow> AutopilotMemberships => Set<AutopilotMembershipRow>();

    public DbSet<RoutineRow> Routines => Set<RoutineRow>();

    public DbSet<RoutineRunRow> RoutineRuns => Set<RoutineRunRow>();

    /// <summary>The one row. See <see cref="InstallationRow"/>.</summary>
    public DbSet<InstallationRow> Installation => Set<InstallationRow>();

    public DbSet<SessionRow> Sessions => Set<SessionRow>();

    /// <summary>
    /// ADR 0033's exported half of an indexer. See <see cref="IndexerRow"/> for
    /// where the other half goes.
    /// </summary>
    public DbSet<IndexerRow> Indexers => Set<IndexerRow>();

    /// <summary>
    /// ADR 0013's catalogue: the part of prdb this installation has looked at.
    /// None of it is exported — every row refetches itself by running — and
    /// nothing in it identifies anything.
    /// </summary>
    public DbSet<CatalogueVideoRow> CatalogueVideos => Set<CatalogueVideoRow>();

    public DbSet<CatalogueVideoPreNameRow> CatalogueVideoPreNames => Set<CatalogueVideoPreNameRow>();

    public DbSet<CatalogueVideoActorRow> CatalogueVideoActors => Set<CatalogueVideoActorRow>();

    public DbSet<VideoChangeStateRow> VideoChangeState => Set<VideoChangeStateRow>();

    public DbSet<CatalogueSiteRow> CatalogueSites => Set<CatalogueSiteRow>();

    public DbSet<CatalogueActorRow> CatalogueActors => Set<CatalogueActorRow>();

    public DbSet<CatalogueActorAliasRow> CatalogueActorAliases => Set<CatalogueActorAliasRow>();

    public DbSet<CatalogueActorBioRow> CatalogueActorBios => Set<CatalogueActorBioRow>();

    public DbSet<CatalogueActorLinkRow> CatalogueActorLinks => Set<CatalogueActorLinkRow>();

    public DbSet<CatalogueActorImageRow> CatalogueActorImages => Set<CatalogueActorImageRow>();

    public DbSet<ActorVideoLoadStateRow> ActorVideoLoadStates => Set<ActorVideoLoadStateRow>();

    public DbSet<ActorVideoLoadVideoRow> ActorVideoLoadVideos => Set<ActorVideoLoadVideoRow>();

    public DbSet<SiteVideoLoadStateRow> SiteVideoLoadStates => Set<SiteVideoLoadStateRow>();

    public DbSet<SiteVideoLoadVideoRow> SiteVideoLoadVideos => Set<SiteVideoLoadVideoRow>();

    public DbSet<CatalogueImageRow> CatalogueImages => Set<CatalogueImageRow>();

    /// <summary>The user previews prdb publishes beside its own images (ADR 0061).</summary>
    public DbSet<UserPreviewRow> UserPreviews => Set<UserPreviewRow>();

    /// <summary>Which Videos' user previews this installation holds (ADR 0061).</summary>
    public DbSet<UserPreviewInterestRow> UserPreviewInterests => Set<UserPreviewInterestRow>();

    /// <summary>The previews this installation generates and sends (ADR 0064).</summary>
    public DbSet<PreviewPublicationRow> PreviewPublications => Set<PreviewPublicationRow>();

    /// <summary>
    /// The requests to publish previews of the Library this installation
    /// already holds (ADR 0064).
    /// </summary>
    public DbSet<PreviewBackfillRow> PreviewBackfills => Set<PreviewBackfillRow>();

    /// <summary>One row per feed. See <see cref="FeedCursorRow"/>.</summary>
    public DbSet<FeedCursorRow> FeedCursors => Set<FeedCursorRow>();

    public DbSet<RecentWindowStateRow> RecentWindowState => Set<RecentWindowStateRow>();

    /// <summary>The user's half, and the three tables a key change drops.</summary>
    public DbSet<WantedVideoRow> WantedVideos => Set<WantedVideoRow>();

    public DbSet<IgnoredSiteRow> IgnoredSites => Set<IgnoredSiteRow>();

    public DbSet<FavouriteSiteRow> FavouriteSites => Set<FavouriteSiteRow>();

    public DbSet<FavouriteActorRow> FavouriteActors => Set<FavouriteActorRow>();

    public DbSet<AccountPreferenceWriteRow> AccountPreferenceWrites => Set<AccountPreferenceWriteRow>();

    public DbSet<IndexerWalkStateRow> IndexerWalkStates => Set<IndexerWalkStateRow>();

    public DbSet<IndexerWindowRow> IndexerWindows => Set<IndexerWindowRow>();

    public DbSet<ReleaseRow> Releases => Set<ReleaseRow>();

    public DbSet<ReleaseCandidateRow> ReleaseCandidates => Set<ReleaseCandidateRow>();

    public DbSet<WantedVideoSweepStateRow> WantedVideoSweepStates => Set<WantedVideoSweepStateRow>();

    public DbSet<ManualSearchRow> ManualSearches => Set<ManualSearchRow>();

    public DbSet<ManualSearchIndexerRow> ManualSearchIndexers => Set<ManualSearchIndexerRow>();

    public DbSet<ManualSearchResultRow> ManualSearchResults => Set<ManualSearchResultRow>();

    public DbSet<IdentificationOutcomeRow> IdentificationOutcomes => Set<IdentificationOutcomeRow>();

    public DbSet<DownloadRow> Downloads => Set<DownloadRow>();

    public DbSet<DownloadOriginRuleRow> DownloadOriginRules => Set<DownloadOriginRuleRow>();

    public DbSet<AutomationRuleRow> AutomationRules => Set<AutomationRuleRow>();

    public DbSet<AutomationRuleIndexerRow> AutomationRuleIndexers => Set<AutomationRuleIndexerRow>();

    public DbSet<ReleaseNotDownloadedRow> ReleasesNotDownloaded => Set<ReleaseNotDownloadedRow>();

    public DbSet<LibraryEntryRow> LibraryEntries => Set<LibraryEntryRow>();

    public DbSet<VideoFileRow> VideoFiles => Set<VideoFileRow>();

    /// <summary>What the background pass last found about each Video File (ADR 0009).</summary>
    public DbSet<LibraryVerificationRow> LibraryVerifications => Set<LibraryVerificationRow>();

    public DbSet<ArrivingFileRow> ArrivingFiles => Set<ArrivingFileRow>();

    public DbSet<ArrivingFileCandidateRow> ArrivingFileCandidates => Set<ArrivingFileCandidateRow>();

    public DbSet<UnmatchedFileRow> UnmatchedFiles => Set<UnmatchedFileRow>();

    public DbSet<ConfirmedAssignmentRow> ConfirmedAssignments => Set<ConfirmedAssignmentRow>();

    public DbSet<ReportedStateRow> ReportedStates => Set<ReportedStateRow>();

    public DbSet<OperationLogEntryRow> OperationLogEntries => Set<OperationLogEntryRow>();

    public DbSet<GateAdmissionRow> GateAdmissions => Set<GateAdmissionRow>();

    /// <summary>Filed Video Files whose evidence prdb has withdrawn (ADR 0062).</summary>
    public DbSet<IdentificationFlagRow> IdentificationFlags => Set<IdentificationFlagRow>();

    /// <summary>
    /// Stored as plain UTC rather than as an offset. SQLite has no date type,
    /// and the provider refuses a <see cref="DateTimeOffset"/> on either side of
    /// a comparison or in an ORDER BY — which is exactly what the schedule does
    /// with these: <em>what is due</em> is one indexed query per tick, not a
    /// table read into memory. Everything here is UTC anyway, so the offset
    /// carried no information. <c>prdb-ordeno</c> reached the same conclusion
    /// for the same reason.
    /// </summary>
    private static readonly ValueConverter<DateTimeOffset, DateTime> UtcTimestamp = new(
        value => value.UtcDateTime,
        stored => new DateTimeOffset(stored, TimeSpan.Zero));

    private static readonly ValueConverter<DateTimeOffset?, DateTime?> OptionalUtcTimestamp = new(
        value => value!.Value.UtcDateTime,
        stored => new DateTimeOffset(stored!.Value, TimeSpan.Zero));

    // One WAL snapshot across several related reads. EF's default transaction
    // reserves SQLite's writer slot even for a reader. Defer it so sync can
    // keep writing while a ranking and its day-by-day counts are read.
    internal async Task<T> ReadSnapshotAsync<T>(Func<Task<T>> read, CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is not null) return await read();

        await Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = (SqliteConnection)Database.GetDbConnection();
            await using var transaction = connection.BeginTransaction(deferred: true);
            await using var enlisted = await Database.UseTransactionAsync(transaction, cancellationToken);
            var result = await read();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        finally
        {
            await Database.CloseConnectionAsync();
        }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        foreach (var property in builder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            if (property.ClrType == typeof(DateTimeOffset))
            {
                property.SetValueConverter(UtcTimestamp);
            }
            else if (property.ClrType == typeof(DateTimeOffset?))
            {
                property.SetValueConverter(OptionalUtcTimestamp);
            }
        }

        builder.Entity<RoutineRow>(routine =>
        {
            routine.ToTable("routine");
            routine.HasKey(row => row.Id);
            routine.Declares(AccountClass.AccountFree);

            // A routine is one row per (name, target): twenty indexer rows share
            // one implementation, and nothing may create a second row for the
            // same pair, because then two lanes would both think it was theirs.
            routine.HasIndex(row => new { row.Name, row.Target }).IsUnique();

            // What every tick asks. ADR 0038 has the lane read this on every
            // tick rather than cache it, so it is worth an index from the start.
            routine.HasIndex(row => new { row.Lane, row.DueAt });

            routine.Property(row => row.Name).IsRequired();
            routine.Property(row => row.Lane).HasConversion<string>();
            routine.Property(row => row.LastRunNowOutcome).HasConversion<string>();
        });

        builder.Entity<RoutineRunRow>(run =>
        {
            run.ToTable("routine_run");
            run.HasKey(row => row.Id);
            run.Declares(AccountClass.AccountFree);

            run.HasOne(row => row.Routine)
                .WithMany()
                .HasForeignKey(row => row.RoutineId)
                .OnDelete(DeleteBehavior.Cascade);

            // Read newest-first per routine, and trimmed to fifty the same way.
            run.HasIndex(row => new { row.RoutineId, row.StartedAt });

            run.Property(row => row.Outcome).HasConversion<string>();
        });

        builder.Entity<InstallationRow>(installation =>
        {
            installation.ToTable("installation", table => table.HasCheckConstraint(
                "CK_installation_one_row",
                $"\"Id\" = {InstallationRow.TheOnlyRow}"));

            installation.HasKey(row => row.Id);

            // The prdb key is on this row and the row is not dropped with it:
            // what a key from another account takes is the three tables below
            // and three of the cursors, never the installation itself.
            installation.Declares(AccountClass.AccountFree);

            // Never generated: the key is the constant, so a second insert is
            // refused by the check constraint rather than quietly numbered 2.
            installation.Property(row => row.Id).ValueGeneratedNever();

            installation.Property(row => row.OnboardingStep).HasConversion<string>();
            installation.Property(row => row.RetryBudget).HasDefaultValue(3);
            installation.Property(row => row.PreferredDownloadQuality)
                .HasConversion<string>()
                .HasDefaultValue(PreferredDownloadQuality.P2160);
            installation.Property(row => row.AutomaticDownloadCap).HasDefaultValue(20);

            // The row exists from the first migration rather than being created
            // on demand, so nothing anywhere has to ask whether it is there.
            installation.HasData(new InstallationRow { Id = InstallationRow.TheOnlyRow });
        });

        builder.Entity<SessionRow>(session =>
        {
            session.ToTable("session");
            session.HasKey(row => row.Id);

            // A session is the browser's, not the prdb account's.
            session.Declares(AccountClass.AccountFree);

            // Every authenticated request is this lookup.
            session.HasIndex(row => row.TokenHash).IsUnique();

            // ADR 0010: expiry is a property of the row, and sweeping the dead
            // ones is one delete over this.
            session.HasIndex(row => row.ExpiresAt);
        });

        builder.Entity<IndexerRow>(indexer =>
        {
            indexer.ToTable("indexer");
            indexer.HasKey(row => row.Id);
            indexer.Declares(AccountClass.AccountFree);

            indexer.Property(row => row.Name).IsRequired();
            indexer.Property(row => row.Url).IsRequired();
            indexer.Property(row => row.ApiKey).IsRequired();
            indexer.Property(row => row.LastVerdict).HasConversion<string>();
            indexer.Property(row => row.Enabled).HasDefaultValue(true);
            indexer.Property(row => row.DailyQueryBudget).HasDefaultValue(1000);

            // The same indexer added twice is a mistake rather than a
            // configuration: two rows would walk it twice, spend ADR 0024's
            // budget twice, and give the same package two release identities.
            indexer.HasIndex(row => row.Url).IsUnique();
        });

        // The catalogue. Integer surrogates throughout, because ADR 0033 spends
        // a UUIDv7 only where a row crosses the export boundary and none of
        // these do; prdb's own ids are the natural keys, unique because that is
        // what an upsert writes against and what everything outside the cache
        // names a row by.
        builder.Entity<CatalogueVideoRow>(video =>
        {
            video.ToTable("catalogue_video");
            video.HasKey(row => row.Id);
            video.Declares(AccountClass.AccountFree);

            video.HasIndex(row => row.PrdbId).IsUnique();

            video.Property(row => row.Title).IsRequired();
            video.Property(row => row.NormalisedTitle).IsRequired();

            // ADR 0032's work set for the backwards search. The routine has now
            // arrived, so its idle COUNT gets the index ADR 0033 names.
            video.Property(row => row.TitleSearchedBackwards).HasDefaultValue(false);
            video.HasIndex(row => row.TitleSearchedBackwards);
            video.HasIndex(row => row.SiteReleasesDueSince).HasFilter("\"SiteReleasesDueSince\" IS NOT NULL");

            // What's New's order, in both directions, so that the landing page
            // takes a page of it out of an index rather than by sorting the
            // catalogue. The id breaks the tie, because two videos created in
            // the same second must not swap places between two requests for
            // the same page.
            video.HasIndex(row => new { row.CreatedAtUtc, row.Id });
            video.HasIndex(row => row.ReleaseDate);

            video.HasOne(row => row.Site)
                .WithMany()
                .HasForeignKey(row => row.SiteId)
                // ADR 0013 never deletes a site row, so this is what should
                // happen if something ever tried: refuse, rather than take the
                // videos with it.
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<CatalogueVideoPreNameRow>(preName =>
        {
            preName.ToTable("catalogue_video_pre_name");
            preName.HasKey(row => row.Id);
            preName.Declares(AccountClass.AccountFree);

            preName.Property(row => row.PreName).IsRequired();
            preName.Property(row => row.NormalisedPreName).IsRequired();
            preName.Property(row => row.SearchedBackwards).HasDefaultValue(false);
            preName.HasIndex(row => row.SearchedBackwards);

            // The natural key. A video's detail read brings its pre-names whole
            // every time, so without this an upsert would append the same title
            // again on every repair pass — and each copy would be a needle of
            // its own for ADR 0025's pass.
            preName.HasIndex(row => new { row.VideoId, row.PreName }).IsUnique();

            preName.HasOne(row => row.Video)
                .WithMany()
                .HasForeignKey(row => row.VideoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CatalogueVideoActorRow>(credit =>
        {
            credit.ToTable("catalogue_video_actor");
            credit.HasKey(row => new { row.VideoId, row.ActorId });
            credit.Declares(AccountClass.AccountFree);

            credit.HasOne(row => row.Video)
                .WithMany()
                .HasForeignKey(row => row.VideoId)
                .OnDelete(DeleteBehavior.Cascade);

            credit.HasOne(row => row.Actor)
                .WithMany()
                .HasForeignKey(row => row.ActorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<VideoChangeStateRow>(state =>
        {
            state.ToTable("video_change_state");
            state.HasKey(row => row.Id);
            state.Declares(AccountClass.AccountFree);
        });

        builder.Entity<CatalogueSiteRow>(site =>
        {
            site.ToTable("catalogue_site");
            site.HasKey(row => row.Id);
            site.Declares(AccountClass.AccountFree);

            site.HasIndex(row => row.PrdbId).IsUnique();

            site.Property(row => row.Title).IsRequired();
            site.Property(row => row.StillOffered).HasDefaultValue(true);
        });

        builder.Entity<CatalogueActorRow>(actor =>
        {
            actor.ToTable("catalogue_actor");
            actor.HasKey(row => row.Id);
            actor.Declares(AccountClass.AccountFree);

            actor.HasIndex(row => row.PrdbId).IsUnique();

            actor.Property(row => row.Name).IsRequired();
            actor.HasIndex(row => row.ArtworkCacheKey).IsUnique();
        });

        builder.Entity<CatalogueActorAliasRow>(alias =>
        {
            alias.ToTable("catalogue_actor_alias");
            alias.HasKey(row => row.Id);
            alias.Declares(AccountClass.AccountFree);
            alias.Property(row => row.Name).IsRequired();
            alias.HasIndex(row => new { row.ActorId, row.Name, row.SitePrdbId }).IsUnique();
            alias.HasOne(row => row.Actor).WithMany().HasForeignKey(row => row.ActorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CatalogueActorBioRow>(bio =>
        {
            bio.ToTable("catalogue_actor_bio");
            bio.HasKey(row => row.Id);
            bio.Declares(AccountClass.AccountFree);
            bio.Property(row => row.Text).IsRequired();
            bio.HasIndex(row => row.PrdbId).IsUnique();
            bio.HasOne(row => row.Actor).WithMany().HasForeignKey(row => row.ActorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CatalogueActorLinkRow>(link =>
        {
            link.ToTable("catalogue_actor_link");
            link.HasKey(row => row.Id);
            link.Declares(AccountClass.AccountFree);
            link.Property(row => row.ExternalSiteLabel).IsRequired();
            link.Property(row => row.Url).IsRequired();
            link.HasIndex(row => new { row.ActorId, row.ExternalSite, row.Url }).IsUnique();
            link.HasOne(row => row.Actor).WithMany().HasForeignKey(row => row.ActorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CatalogueActorImageRow>(image =>
        {
            image.ToTable("catalogue_actor_image");
            image.HasKey(row => row.Id);
            image.Declares(AccountClass.AccountFree);
            image.Property(row => row.ImageTypeLabel).IsRequired();
            image.HasIndex(row => row.PrdbId).IsUnique();
            image.HasIndex(row => new { row.ActorId, row.Position });
            image.HasOne(row => row.Actor).WithMany().HasForeignKey(row => row.ActorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ActorVideoLoadStateRow>(state =>
        {
            state.ToTable("actor_video_load_state");
            state.HasKey(row => row.ActorId);
            state.Declares(AccountClass.AccountFree);
            state.Property(row => row.ResumePage).HasDefaultValue(1);
            state.HasOne(row => row.Actor).WithMany().HasForeignKey(row => row.ActorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ActorVideoLoadVideoRow>(loaded =>
        {
            loaded.ToTable("actor_video_load_video");
            loaded.HasKey(row => new { row.ActorId, row.VideoId });
            loaded.Declares(AccountClass.AccountFree);
            loaded.HasOne(row => row.Load).WithMany().HasForeignKey(row => row.ActorId)
                .OnDelete(DeleteBehavior.Cascade);
            loaded.HasOne(row => row.Video).WithMany().HasForeignKey(row => row.VideoId)
                .OnDelete(DeleteBehavior.Cascade);
            loaded.HasIndex(row => row.VideoId);
        });

        builder.Entity<SiteVideoLoadStateRow>(state =>
        {
            state.ToTable("site_video_load_state");
            state.HasKey(row => row.SiteId);
            state.Declares(AccountClass.AccountFree);
            state.Property(row => row.ResumePage).HasDefaultValue(1);
            state.HasOne(row => row.Site).WithMany().HasForeignKey(row => row.SiteId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SiteVideoLoadVideoRow>(loaded =>
        {
            loaded.ToTable("site_video_load_video");
            loaded.HasKey(row => new { row.SiteId, row.VideoId });
            loaded.Declares(AccountClass.AccountFree);
            loaded.HasOne(row => row.Load).WithMany().HasForeignKey(row => row.SiteId)
                .OnDelete(DeleteBehavior.Cascade);
            loaded.HasOne(row => row.Video).WithMany().HasForeignKey(row => row.VideoId)
                .OnDelete(DeleteBehavior.Cascade);
            loaded.HasIndex(row => row.VideoId);
        });

        builder.Entity<CatalogueImageRow>(image =>
        {
            image.ToTable("catalogue_image");
            image.HasKey(row => row.Id);
            image.Declares(AccountClass.AccountFree);

            image.HasIndex(row => row.PrdbId).IsUnique();

            image.Property(row => row.Url).IsRequired();
            image.Property(row => row.Position).HasDefaultValue(0);
            image.Property(row => row.Cached).HasDefaultValue(false);
            image.Property(row => row.FoundDead).HasDefaultValue(false);

            // ADR 0027's choice, as the order it is made in: the first entry of
            // the video's images[] carrying a URL. Indexed with the video
            // because that is how it is always asked — one video, its lowest
            // position — and the id is in the key so that the tie prdb breaks
            // by image id is broken the same way here.
            image.HasIndex(row => new { row.VideoId, row.Position, row.PrdbId });

            // ADR 0033 asks for this one filtered to pinned videos, which no
            // index can express — pinning is a query (ADR 0033) and SQLite has
            // no index over another table. What it can hold is the other half
            // of the same clause, and that is the selective half: an installed
            // cache has almost nothing uncached in it, so the routine's work
            // set is found in the index rather than by reading the table.
            image.HasIndex(row => row.Cached).HasFilter("\"Cached\" = 0");

            // ADR 0030's eviction order: least recently served first, over the
            // unpinned part only. One of the two indexes ADR 0033 asks for by
            // name.
            image.HasIndex(row => row.LastServedAt);

            image.HasOne(row => row.Video)
                .WithMany()
                .HasForeignKey(row => row.VideoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<IdentificationFlagRow>(flag =>
        {
            flag.ToTable("identification_flag");

            // The Video File is the key: what a person needs is the current
            // state of one file, not a history of what its evidence did.
            flag.HasKey(row => row.VideoFileId);

            // It says nothing about whose prdb account read the evidence — the
            // moderation it rests on is what prdb shows everybody.
            flag.Declares(AccountClass.AccountFree);

            flag.Property(row => row.Reason).IsRequired();

            // What the Library entry asks: is anything under this Video
            // flagged?
            flag.HasIndex(row => row.VideoId);
        });

        builder.Entity<UserPreviewRow>(preview =>
        {
            preview.ToTable("user_preview");
            preview.HasKey(row => row.Id);

            // Nothing here belongs to the prdb account: a user preview is what
            // prdb shows everybody, and the submitter's own id is not read.
            preview.Declares(AccountClass.AccountFree);

            preview.HasIndex(row => row.PrdbId).IsUnique();

            preview.Property(row => row.OsHash).IsRequired();
            preview.Property(row => row.Kind).IsRequired();
            preview.Property(row => row.Url).IsRequired();
            preview.Property(row => row.Shown).HasDefaultValue(false);
            preview.Property(row => row.Deleted).HasDefaultValue(false);

            // The gallery's question — this Video's previews, in prdb's own
            // order — and the Library's, which adds the hash. Both are served
            // from the front of this one index.
            preview.HasIndex(row => new { row.VideoPrdbId, row.OsHash, row.DisplayOrder, row.PrdbId });

            // The Identification evidence's question, asked of a hash with no
            // Video in hand (ADR 0062).
            preview.HasIndex(row => row.OsHash);

            // Eviction, least-recently-served first, over the half that has
            // bytes at all.
            preview.HasIndex(row => row.LastServedAt);
        });

        builder.Entity<UserPreviewInterestRow>(interest =>
        {
            interest.ToTable("user_preview_interest");

            // The Video is the key: a second row for one Video would be two
            // freshness stamps over one question.
            interest.HasKey(row => row.VideoPrdbId);
            interest.Declares(AccountClass.AccountFree);
            interest.Property(row => row.ForTheLibrary).HasDefaultValue(false);

            // What the expiry pass reads, and what says whether a read is due.
            interest.HasIndex(row => row.TouchedAt);
            interest.HasIndex(row => row.LastReadAt);
        });

        builder.Entity<PreviewPublicationRow>(publication =>
        {
            publication.ToTable("preview_publication");
            publication.HasKey(row => row.Id);

            // It carries the account it was made under and is never handed to
            // another one, which is what ADR 0019 and ADR 0022 need of anything
            // that leaves under a key.
            publication.Declares(AccountClass.AccountStamped);

            publication.Property(row => row.OsHash).IsRequired();
            publication.Property(row => row.UserHash).IsRequired();
            publication.Property(row => row.State).HasConversion<string>();
            publication.Property(row => row.Attempts).HasDefaultValue(0);

            // ADR 0064's one output per eligible file, hash and output version,
            // as a constraint rather than as a query anybody has to remember to
            // ask. Two Library entries holding the same bytes are one
            // publication.
            publication.HasIndex(row => new { row.UserHash, row.OsHash, row.OutputVersion }).IsUnique();

            // What the generating routine asks — the oldest thing still owed —
            // and what the delivery and the surfaces ask after it. The upload
            // reads it in the other order: the oldest thing generated, which is
            // the order the backlog has to drain in for the waiting ceiling to
            // mean anything.
            publication.HasIndex(row => new { row.State, row.IntendedAt });
            publication.HasIndex(row => new { row.State, row.GeneratedAt });

            // The Library's question, asked of one file.
            publication.HasIndex(row => row.VideoFileId);

            // What a backfill asks of its own rows — how far it has got, and
            // what it gives up when it is cancelled. Filed under the request
            // rather than under the state, because every one of those questions
            // begins with which request this is about.
            publication.HasIndex(row => new { row.BackfillId, row.State });
        });

        builder.Entity<PreviewBackfillRow>(backfill =>
        {
            backfill.ToTable("preview_backfill");
            backfill.HasKey(row => row.Id);

            // A request is a decision to publish this Library under one key,
            // which is what ADR 0019 and ADR 0022 need of anything that leaves
            // under one.
            backfill.Declares(AccountClass.AccountStamped);

            backfill.Property(row => row.UserHash).IsRequired();
            backfill.Property(row => row.State).HasConversion<string>();

            // The one question asked of this table on every run of the
            // generating routine: is anybody asking for the Library.
            backfill.HasIndex(row => new { row.State, row.RequestedAt });
        });

        builder.Entity<FeedCursorRow>(cursor =>
        {
            cursor.ToTable("feed_cursor");

            // The feed is the key: a second row for one feed would be two
            // positions over one stream with nothing to say which is behind.
            cursor.HasKey(row => row.Feed);
            cursor.Property(row => row.Feed).HasConversion<string>();
            cursor.Property(row => row.LastSyncedAt).HasConversion(UtcTimestamp);

            // The one table whose account class is a property of the row. What
            // makes that a declaration rather than a shrug is Feeds.AccountClassOf,
            // which answers for every feed there is.
            cursor.Declares(AccountClass.PerRow);
        });

        builder.Entity<RecentWindowStateRow>(state =>
        {
            state.ToTable("recent_window_state", table => table.HasCheckConstraint(
                "CK_recent_window_state_singleton",
                $"\"Id\" = {RecentWindowStateRow.TheOnlyRow}"));
            state.HasKey(row => row.Id);
            state.Declares(AccountClass.AccountFree);
            state.Property(row => row.CatalogueResumePage).HasDefaultValue(1);
            state.HasData(new RecentWindowStateRow());
        });

        // The user's half. Each of these is keyed by what it points at, which
        // is both the shape of the thing — one row per wanted video, per
        // followed site, per followed actor — and the index ADR 0033's pinning
        // anti-join reads.
        builder.Entity<WantedVideoRow>(wanted =>
        {
            wanted.ToTable("wanted_video");
            wanted.HasKey(row => row.VideoId);
            wanted.Declares(AccountClass.AccountScoped);

            wanted.HasOne(row => row.Video)
                .WithMany()
                .HasForeignKey(row => row.VideoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<IgnoredSiteRow>(ignored =>
        {
            ignored.ToTable("ignored_site");
            ignored.HasKey(row => row.SitePrdbId);
            ignored.Declares(AccountClass.AccountScoped);
        });

        builder.Entity<FavouriteSiteRow>(favourite =>
        {
            favourite.ToTable("favourite_site");
            favourite.HasKey(row => row.SiteId);
            favourite.Declares(AccountClass.AccountScoped);

            favourite.HasOne(row => row.Site)
                .WithMany()
                .HasForeignKey(row => row.SiteId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<FavouriteActorRow>(favourite =>
        {
            favourite.ToTable("favourite_actor");
            favourite.HasKey(row => row.ActorId);
            favourite.Declares(AccountClass.AccountScoped);

            favourite.HasOne(row => row.Actor)
                .WithMany()
                .HasForeignKey(row => row.ActorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AccountPreferenceWriteRow>(write =>
        {
            write.ToTable("account_preference_write");
            write.HasKey(row => row.Id);
            write.Declares(AccountClass.AccountScoped);
            write.HasIndex(row => new { row.Kind, row.EntityId }).IsUnique();
            write.HasIndex(row => new { row.Blocked, row.RequestedAt });
            write.Property(row => row.Kind).HasConversion<string>();
        });

        builder.Entity<IndexerWalkStateRow>(state =>
        {
            state.ToTable("indexer_walk_state");
            state.HasKey(row => row.IndexerId);
            state.Declares(AccountClass.AccountFree);
            state.Property(row => row.CapsTree).IsRequired();
            state.Property(row => row.ResolvedCategoryIds).IsRequired();
            state.Property(row => row.MissingCategoryNames).IsRequired();
            state.Property(row => row.RecentWindowResumePage).HasDefaultValue(0);
            state.HasOne(row => row.Indexer)
                .WithOne()
                .HasForeignKey<IndexerWalkStateRow>(row => row.IndexerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AutomationRuleRow>(rule =>
        {
            rule.ToTable("automation_rule");
            rule.HasKey(row => row.Id);
            rule.Declares(AccountClass.AccountFree);
            rule.Property(row => row.Name).IsRequired();
            rule.HasIndex(row => row.Name);
        });

        builder.Entity<AutomationRuleIndexerRow>(permission =>
        {
            permission.ToTable("automation_rule_indexer");
            permission.HasKey(row => new { row.AutomationRuleId, row.IndexerId });
            permission.Declares(AccountClass.AccountFree);
            permission.HasIndex(row => row.IndexerId);
            permission.HasOne(row => row.AutomationRule)
                .WithMany()
                .HasForeignKey(row => row.AutomationRuleId)
                .OnDelete(DeleteBehavior.Cascade);
            permission.HasOne(row => row.Indexer)
                .WithMany()
                .HasForeignKey(row => row.IndexerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<IndexerWindowRow>(window =>
        {
            window.ToTable("indexer_window", table => table.HasCheckConstraint("CK_indexer_window_days", "Days IN (14,30,90)"));
            window.HasKey(row => new { row.IndexerId, row.Days });
            window.Declares(AccountClass.AccountFree);
            window.HasOne(row => row.Indexer).WithMany().HasForeignKey(row => row.IndexerId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ReleaseRow>(release =>
        {
            release.ToTable("release", table => table.HasCheckConstraint(
                "CK_release_identification_state",
                $"\"IdentificationState\" IN ({string.Join(',', Enum.GetNames<IdentificationState>().Select(name => $"'{name}'"))})"));
            release.HasKey(row => row.Id);
            release.Declares(AccountClass.AccountFree);
            release.HasIndex(row => new { row.IndexerId, row.DerivedReleaseId }).IsUnique();
            release.HasIndex(row => row.IdentificationState);
            release.HasIndex(row => new { row.IdentificationDetailsPending, row.DetailRetryAt });
            release.HasIndex(row => new { row.IdentificationInputKey, row.LastIdentifiedAt });
            release.HasIndex(row => row.VideoId);
            release.HasIndex(row => row.FirstSeenAt);
            release.HasIndex(row => new { row.PostDate, row.LastIdentifiedAt });
            release.Property(row => row.DerivedReleaseId).IsRequired();
            release.Property(row => row.RawGuid).IsRequired();
            release.Property(row => row.Title).IsRequired().IsConcurrencyToken();
            release.Property(row => row.NormalisedTitle).IsRequired();
            release.Property(row => row.Categories).IsRequired();
            release.Property(row => row.DownloadUrl).IsRequired();
            release.Property(row => row.IdentificationState).HasConversion<string>();
            release.Property(row => row.Confidence).HasConversion<string>();
            release.Property(row => row.MatchedBy).HasConversion<string>();
            release.Property(row => row.AutomationPending).HasDefaultValue(false);
            release.Property(row => row.AutomationDecisionReason).HasConversion<string>();
            release.HasIndex(row => row.AutomationPending).HasFilter("\"AutomationPending\" = 1");
            release.HasOne(row => row.Indexer)
                .WithMany()
                .HasForeignKey(row => row.IndexerId)
                .OnDelete(DeleteBehavior.Cascade);
            release.HasOne(row => row.Video)
                .WithMany()
                .HasForeignKey(row => row.VideoId)
                .OnDelete(DeleteBehavior.SetNull);
            release.HasOne(row => row.Site)
                .WithMany()
                .HasForeignKey(row => row.SiteId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<ReleaseCandidateRow>(candidate =>
        {
            candidate.ToTable("release_candidate");
            candidate.HasKey(row => new { row.ReleaseId, row.VideoId });
            candidate.Declares(AccountClass.AccountFree);
            candidate.HasIndex(row => row.ReleaseId);
            candidate.HasIndex(row => row.VideoId);
            candidate.HasOne(row => row.Release)
                .WithMany()
                .HasForeignKey(row => row.ReleaseId)
                .OnDelete(DeleteBehavior.Cascade);
            candidate.HasOne(row => row.Video)
                .WithMany()
                .HasForeignKey(row => row.VideoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WantedVideoSweepStateRow>(state =>
        {
            state.ToTable("wanted_video_sweep_state");
            state.HasKey(row => new { row.VideoId, row.IndexerId });
            state.Declares(AccountClass.AccountScoped);
            state.HasOne(row => row.Video)
                .WithMany()
                .HasForeignKey(row => row.VideoId)
                .OnDelete(DeleteBehavior.Cascade);
            state.HasOne(row => row.Indexer)
                .WithMany()
                .HasForeignKey(row => row.IndexerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ManualSearchRow>(search =>
        {
            search.ToTable("manual_search");
            search.HasKey(row => row.Id);
            search.Declares(AccountClass.AccountFree);
            search.HasIndex(row => new { row.VideoId, row.RequestedAt });
            search.Property(row => row.Query).IsRequired();
            search.HasOne(row => row.Video)
                .WithMany()
                .HasForeignKey(row => row.VideoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ManualSearchIndexerRow>(part =>
        {
            part.ToTable("manual_search_indexer", table => table.HasCheckConstraint(
                "CK_manual_search_indexer_state",
                $"\"State\" IN ({string.Join(',', Enum.GetNames<ManualSearchIndexerState>().Select(name => $"'{name}'"))})"));
            part.HasKey(row => new { row.SearchId, row.IndexerId });
            part.Declares(AccountClass.AccountFree);
            part.HasIndex(row => row.IndexerId);
            part.Property(row => row.State).HasConversion<string>();
            part.HasOne(row => row.Search)
                .WithMany()
                .HasForeignKey(row => row.SearchId)
                .OnDelete(DeleteBehavior.Cascade);
            part.HasOne(row => row.Indexer)
                .WithMany()
                .HasForeignKey(row => row.IndexerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ManualSearchResultRow>(result =>
        {
            result.ToTable("manual_search_result");
            result.HasKey(row => new { row.SearchId, row.ReleaseId });
            result.Declares(AccountClass.AccountFree);
            result.HasIndex(row => row.ReleaseId);
            result.HasOne(row => row.Search)
                .WithMany()
                .HasForeignKey(row => row.SearchId)
                .OnDelete(DeleteBehavior.Cascade);
            result.HasOne(row => row.Release)
                .WithMany()
                .HasForeignKey(row => row.ReleaseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<IdentificationOutcomeRow>(outcome =>
        {
            outcome.ToTable("identification_outcome");
            outcome.HasKey(row => row.Id);
            outcome.Declares(AccountClass.AccountFree);
            outcome.HasIndex(row => row.At);
            outcome.Property(row => row.Gate).IsRequired();
            outcome.Property(row => row.Outcome).IsRequired();
        });

        builder.Entity<DownloadRow>(download =>
        {
            download.ToTable("download");
            download.HasKey(row => row.Id);
            download.Declares(AccountClass.AccountFree);
            download.HasIndex(row => new { row.VideoId, row.IndexerId, row.DerivedReleaseId }).IsUnique();
            download.HasIndex(row => row.VideoId);
            download.HasIndex(row => new { row.State, row.CreatedAt });
            download.Property(row => row.DerivedReleaseId).IsRequired();
            download.Property(row => row.SubmittedName).IsRequired();
            download.Property(row => row.State).HasConversion<string>();
            download.Property(row => row.SubmissionState)
                .HasConversion<string>()
                .HasDefaultValue(DownloadSubmissionState.Submitted);
            download.Property(row => row.Cause).HasConversion<string>();
            download.HasIndex(row => new { row.SubmissionState, row.CreatedAt });
        });

        builder.Entity<DownloadOriginRuleRow>(origin =>
        {
            origin.ToTable("download_origin_rule");
            origin.HasKey(row => row.Id);
            origin.Declares(AccountClass.AccountFree);
            origin.HasIndex(row => row.DownloadId);
            origin.HasIndex(row => row.AutomationRuleId);
            origin.Property(row => row.RuleName).IsRequired();
            origin.HasOne(row => row.Download)
                .WithMany()
                .HasForeignKey(row => row.DownloadId)
                .OnDelete(DeleteBehavior.Cascade);
            origin.HasOne(row => row.AutomationRule)
                .WithMany()
                .HasForeignKey(row => row.AutomationRuleId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<ReleaseNotDownloadedRow>(observation =>
        {
            observation.ToTable("release_not_downloaded");
            observation.HasKey(row => row.Id);
            observation.Declares(AccountClass.AccountFree);
            observation.HasIndex(row => row.At);
            observation.Property(row => row.Reason).IsRequired();
        });

        builder.Entity<LibraryEntryRow>(entry =>
        {
            entry.ToTable("library_entry");
            entry.HasKey(row => row.VideoId);
            entry.Declares(AccountClass.AccountFree);
            entry.Property(row => row.EntryDirectory).IsRequired();

            // ADR 0055's default order for the Library grid, which this index
            // covers: library_entry drives the join, and the sort disappears
            // from the plan rather than being done over the joined result.
            // Measured at 20,000 entries over a million Catalogue Videos:
            // 26.4 ms to 0.4 ms on the first page, for 1.25 MiB and no
            // measurable write cost — ADR 0026 writes one of these rows per
            // filing and never again. The Video id breaks the tie.
            entry.HasIndex(row => new { row.FiledAt, row.VideoId });
        });

        builder.Entity<VideoFileRow>(file =>
        {
            file.ToTable("video_file");
            file.HasKey(row => row.Id);
            file.Declares(AccountClass.AccountFree);
            file.HasIndex(row => row.LibraryEntryVideoId);
            file.HasIndex(row => row.OsHash);
            file.Property(row => row.FiledPath).IsRequired();
            file.Property(row => row.QualityLabel).IsRequired();
            file.HasOne<LibraryEntryRow>()
                .WithMany()
                .HasForeignKey(row => row.LibraryEntryVideoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<LibraryVerificationRow>(verification =>
        {
            verification.ToTable("library_verification");
            verification.HasKey(row => row.VideoFileId);
            verification.Declares(AccountClass.AccountFree);
            verification.Property(row => row.Outcome).HasConversion<string>();

            // What the status page counts and the Library filters by, so the
            // one query either of them makes does not walk the table.
            verification.HasIndex(row => row.Outcome);
            verification.HasOne<VideoFileRow>()
                .WithMany()
                .HasForeignKey(row => row.VideoFileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ArrivingFileRow>(file =>
        {
            file.ToTable("arriving_file", table =>
            {
                table.HasCheckConstraint(
                    "CK_arriving_file_state",
                    $"\"State\" IN ({string.Join(',', Enum.GetNames<ArrivingFileState>().Select(name => $"'{name}'"))})");
                table.HasCheckConstraint(
                    "CK_arriving_file_reason",
                    $"\"Reason\" IS NULL OR \"Reason\" IN ({string.Join(',', Enum.GetNames<ArrivingFileReason>().Select(name => $"'{name}'"))})");
            });
            file.HasKey(row => row.Id);
            file.Declares(AccountClass.AccountFree);
            file.HasIndex(row => new { row.DownloadId, row.SourcePath }).IsUnique();
            file.HasIndex(row => row.State);
            file.HasIndex(row => row.VideoId);
            file.HasIndex(row => row.Reason).HasFilter("\"Reason\" IS NOT NULL");
            file.Property(row => row.DerivedReleaseId).IsRequired();
            file.Property(row => row.SourcePath).IsRequired();
            file.Property(row => row.ArrivedName).IsRequired();
            file.Property(row => row.State).HasConversion<string>();
            file.Property(row => row.Reason).HasConversion<string>();
            file.Property(row => row.Confidence).HasConversion<string>();
            file.Property(row => row.MatchedBy).HasConversion<string>();
            file.Property(row => row.ProbeOutcome).HasConversion<string>();
        });

        builder.Entity<ArrivingFileCandidateRow>(candidate =>
        {
            candidate.ToTable("arriving_file_candidate");
            candidate.HasKey(row => new { row.ArrivingFileId, row.VideoId });
            candidate.Declares(AccountClass.AccountFree);
            candidate.HasIndex(row => row.VideoId);
            candidate.HasOne<ArrivingFileRow>()
                .WithMany()
                .HasForeignKey(row => row.ArrivingFileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<UnmatchedFileRow>(unmatched =>
        {
            unmatched.ToTable("unmatched_file");
            unmatched.HasKey(row => row.ArrivingFileId);
            unmatched.Declares(AccountClass.AccountFree);
            unmatched.HasOne<ArrivingFileRow>()
                .WithMany()
                .HasForeignKey(row => row.ArrivingFileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ConfirmedAssignmentRow>(assignment =>
        {
            assignment.ToTable("confirmed_assignment");
            assignment.HasKey(row => new { row.OsHash, row.VideoId, row.UserHash });
            assignment.Declares(AccountClass.AccountStamped);
            assignment.Property(row => row.OsHash).IsRequired();
            assignment.Property(row => row.UserHash).IsRequired();
            assignment.Property(row => row.ArrivalFileName).IsRequired();
            assignment.Property(row => row.ReleaseName).IsRequired();
        });

        builder.Entity<ReportedStateRow>(reported =>
        {
            reported.ToTable("reported_state");
            reported.HasKey(row => new { row.VideoId, row.UserHash });
            reported.Declares(AccountClass.AccountStamped);
            reported.Property(row => row.UserHash).IsRequired();
            reported.Property(row => row.Quality).HasConversion<string>();
            reported.Property(row => row.TerminalOutcome).HasConversion<string>();
        });

        builder.Entity<OperationLogEntryRow>(entry =>
        {
            entry.ToTable("operation_log_entry");
            entry.HasKey(row => row.Id);
            entry.Declares(AccountClass.AccountFree);
            entry.HasIndex(row => row.VideoId);
            entry.Property(row => row.Act).IsRequired();
            entry.Property(row => row.Actor).IsRequired();
            entry.Property(row => row.Reason).IsRequired();
        });

        builder.Entity<GateAdmissionRow>(admission =>
        {
            admission.ToTable("gate_admission");
            admission.HasKey(row => new { row.Gate, row.Confidence });
            admission.Declares(AccountClass.AccountFree);
            admission.Property(row => row.Gate).IsRequired();
            admission.Property(row => row.Confidence).HasConversion<string>();
            admission.HasData(
                new GateAdmissionRow { Gate = BeforeDownloadGate.Name, Confidence = IdentificationConfidence.Exact },
                new GateAdmissionRow { Gate = BeforeDownloadGate.Name, Confidence = IdentificationConfidence.Strong },
                new GateAdmissionRow { Gate = BeforeDownloadGate.Name, Confidence = IdentificationConfidence.Probable },
                new GateAdmissionRow { Gate = AfterDownloadGate.Name, Confidence = IdentificationConfidence.Exact },
                new GateAdmissionRow { Gate = AfterDownloadGate.Name, Confidence = IdentificationConfidence.Strong });
        });

        builder.Entity<CollectionPreparationRow>(entity =>
        {
            entity.ToTable("collection_preparation");
            entity.HasKey(row => row.Id);
            entity.Declares(AccountClass.AccountFree);
            entity.Property(row => row.StartedAt).HasConversion(UtcTimestamp);
        });

        builder.Entity<CollectionRootRow>(entity =>
        {
            entity.ToTable("collection_root");
            entity.HasKey(row => row.Id);
            entity.Declares(AccountClass.AccountFree);
            entity.HasIndex(row => row.Path).IsUnique();
        });

        builder.Entity<CollectionWalkRow>(entity =>
        {
            entity.ToTable("collection_walk");
            entity.Property(row => row.LastWriteAt).HasConversion(UtcTimestamp);
            entity.HasKey(row => row.Path);
            entity.Declares(AccountClass.AccountFree);
        });

        builder.Entity<CollectionFileRow>(entity =>
        {
            entity.ToTable("collection_file");
            entity.Property(row => row.ValidatedAt).HasConversion(UtcTimestamp);
            entity.HasKey(row => row.Id);
            entity.Declares(AccountClass.AccountFree);
            entity.Property(row => row.LastWriteAt).HasConversion(UtcTimestamp);
            entity.Property(row => row.ApprovedAt).HasConversion(UtcTimestamp);
            entity.Property(row => row.LeftAt).HasConversion(UtcTimestamp);
            entity.HasIndex(row => row.SourcePath).IsUnique();
            entity.HasIndex(row => new { row.Probed, row.LeftAt });
        });

        builder.Entity<AutopilotBaselineRow>(entity =>
        {
            entity.ToTable("autopilot_baseline");
            entity.HasKey(row => row.UserHash);
            entity.Declares(AccountClass.AccountStamped);
            entity.Property(row => row.BaselineAt).HasConversion(UtcTimestamp);
        });

        builder.Entity<AutopilotMembershipRow>(entity =>
        {
            entity.ToTable("autopilot_membership");
            entity.HasKey(row => new { row.UserHash, row.VideoId });
            entity.Declares(AccountClass.AccountStamped);
            entity.Property(row => row.WantedSinceAt).HasConversion(UtcTimestamp);
        });

        builder.Entity<CollectionUndoRow>(entity =>
        {
            entity.ToTable("collection_undo");
            entity.HasKey(row => row.Id);
            entity.Declares(AccountClass.AccountFree);
            entity.HasIndex(row => row.CollectionFileId).IsUnique();
            entity.HasIndex(row => new { row.CompletedAt, row.Approved, row.AttemptedAt });
            entity.Property(row => row.RequestedAt).HasConversion(UtcTimestamp);
            entity.Property(row => row.StartedAt).HasConversion(UtcTimestamp);
            entity.Property(row => row.AttemptedAt).HasConversion(UtcTimestamp);
            entity.Property(row => row.CompletedAt).HasConversion(UtcTimestamp);
        });

        builder.Entity<NotificationDeliveryRow>(entity =>
        {
            entity.ToTable("notification_delivery");
            entity.HasKey(row => row.Id);
            entity.Declares(AccountClass.AccountFree);
            entity.Property(row => row.DeliveredAt).HasConversion(UtcTimestamp);
        });

        // Exportability is table-wide. Cache is the safe default; the two
        // tables that contain irreplaceable configuration opt into the backup.
        foreach (var entity in builder.Model.GetEntityTypes())
        {
            entity.SetAnnotation(ExportClassDeclarations.Annotation, ExportClass.NotExported);
        }

        builder.Entity<CollectionUndoRow>().Declares(ExportClass.Exported);
        builder.Entity<CollectionPreparationRow>().Declares(ExportClass.Exported);
        builder.Entity<CollectionRootRow>().Declares(ExportClass.Exported);
        builder.Entity<CollectionFileRow>().Declares(ExportClass.Exported);
        builder.Entity<AutopilotBaselineRow>().Declares(ExportClass.Exported);
        builder.Entity<AutopilotMembershipRow>().Declares(ExportClass.Exported);
        builder.Entity<InstallationRow>().Declares(ExportClass.Exported);
        builder.Entity<IndexerRow>().Declares(ExportClass.Exported);
        builder.Entity<DownloadRow>().Declares(ExportClass.Exported);
        builder.Entity<DownloadOriginRuleRow>().Declares(ExportClass.Exported);
        builder.Entity<AutomationRuleRow>().Declares(ExportClass.Exported);
        builder.Entity<AutomationRuleIndexerRow>().Declares(ExportClass.Exported);
        builder.Entity<LibraryEntryRow>().Declares(ExportClass.Exported);
        builder.Entity<VideoFileRow>().Declares(ExportClass.Exported);
        builder.Entity<ArrivingFileRow>().Declares(ExportClass.Exported);
        builder.Entity<ArrivingFileCandidateRow>().Declares(ExportClass.Exported);
        builder.Entity<ConfirmedAssignmentRow>().Declares(ExportClass.Exported);
        builder.Entity<ReportedStateRow>().Declares(ExportClass.Exported);
        builder.Entity<OperationLogEntryRow>().Declares(ExportClass.Exported);
        builder.Entity<GateAdmissionRow>().Declares(ExportClass.Exported);
        builder.Entity<IdentificationFlagRow>().Declares(ExportClass.Exported);
        builder.Entity<AccountPreferenceWriteRow>().Declares(ExportClass.Exported);

        // ADR 0064: not the intent and not the bytes, both of which are
        // remakeable, but the submission — which cannot be fetched again while
        // moderation keeps it invisible, and without which a Restore would
        // publish the whole Library a second time.
        builder.Entity<PreviewPublicationRow>().Declares(ExportClass.Exported);
    }
}
