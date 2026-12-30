using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Prdb.Fab.Core.Backup;
using Prdb.Fab.Core.Connections;
using Prdb.Fab.Infrastructure.Connections;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.ReleaseDiscovery;
using Prdb.Fab.Infrastructure.Sync;

namespace Prdb.Fab.Infrastructure.Backup;

/// <summary>
/// The two roots a Restore is answered with, as the person gave them.
/// </summary>
/// <remarks>
/// Null for the whole record means they have not been asked yet, which is what
/// makes a Restore two calls to one endpoint rather than two endpoints: the
/// first hands back what the file recorded, the second carries what the person
/// decided. Null <em>inside</em> it is an answer — "there is no download
/// directory here" — and is refused only where the document needs one.
/// </remarks>
public sealed record RestoreRoots(string? Library, string? Downloads);

/// <param name="Found">
/// What made the installation non-empty, one sentence each. ADR 0009 refuses by
/// naming, because "not empty" on its own is a dead end for whoever is holding
/// the file.
/// </param>
/// <param name="Refusal">Why a root was refused, where one was.</param>
/// <param name="RefusedRoot">Which root that was.</param>
public sealed record RestoreAct(
    RestoreOutcome Outcome,
    string Detail,
    BackupSummary? Summary = null,
    IReadOnlyList<string>? Found = null,
    RootRefusal? Refusal = null,
    BackupRoot? RefusedRoot = null,
    string? WrittenBy = null);

/// <param name="NeedsLibraryRoot">
/// Whether anything in the document is recorded under the Library — including
/// the Library root the Installation itself carries, which is the one an
/// installation that never filed anything still has.
/// </param>
/// <param name="RecordedLibraryRoot">
/// Where it was on the machine that wrote the file, so the question can be
/// prefilled rather than asked blind. ADR 0009 wants it re-answered, not
/// reused: the container reading this may mount its library somewhere else.
/// </param>
public sealed record BackupSummary(
    int FormatVersion,
    string ToolVersion,
    DateTimeOffset WrittenAt,
    bool NeedsLibraryRoot,
    bool NeedsDownloadDirectory,
    string? RecordedLibraryRoot,
    string? RecordedDownloadDirectory,
    int Indexers,
    int AutomationRules,
    int LibraryEntries,
    int VideoFiles,
    int Downloads,
    int ArrivingFiles);

/// <summary>
/// ADR 0009's Restore: a Backup becomes this installation, on an installation
/// that holds nothing yet, in one transaction.
/// </summary>
/// <remarks>
/// <para>
/// Every refusal happens before anything is written. That is not tidiness —
/// it is the ticket's requirement that a malformed, mis-rooted or non-empty
/// Restore changes nothing, and the cheapest way to hold it is to have written
/// nothing to change.
/// </para>
/// <para>
/// The order rows are written in is the order the foreign keys allow: an
/// Automation Rule before the Indexers it permits, a Download before the
/// Arriving File that came out of it. The references that leave the boundary —
/// a Video id, a Site id, ADR 0015's derived Release identity — are nobody's
/// foreign key here, which is exactly what ADR 0033 bought by insisting they be
/// identifiers an outside authority owns.
/// </para>
/// </remarks>
public sealed class Restores(
    FabDbContext context,
    DiscoveryState discovery,
    TimeProvider time,
    ILogger<Restores> logger)
{
    public async Task<RestoreAct> ApplyAsync(
        string text,
        RestoreRoots? answered,
        CancellationToken cancellationToken = default)
    {
        var installation = await context.Installation.SingleAsync(cancellationToken);

        // ADR 0010's window, asked of the installation rather than written into
        // the endpoint, because the other unauthenticated write asks the same
        // question and there must not be two notions of it.
        if (installation.PasswordHash is not null)
        {
            return Refused(RestoreOutcome.NotOffered);
        }

        var intake = BackupReader.Read(text);

        if (intake.Outcome is BackupIntakeOutcome.NotABackup)
        {
            return Refused(RestoreOutcome.NotABackup);
        }

        if (intake.Outcome is BackupIntakeOutcome.FromANewerTool)
        {
            return Refused(RestoreOutcome.FromANewerTool) with { WrittenBy = intake.ToolVersion };
        }

        var document = intake.Document!;

        if (await WhatIsAlreadyHereAsync(cancellationToken) is { Count: > 0 } found)
        {
            return Refused(RestoreOutcome.NotEmpty) with { Found = found };
        }

        var summary = Describe(document);

        if (answered is null)
        {
            return new RestoreAct(
                RestoreOutcome.RootsNeeded,
                Restore.Sentence(RestoreOutcome.RootsNeeded),
                summary);
        }

        var library = Trimmed(answered.Library);
        var downloads = Trimmed(answered.Downloads);

        if (RefuseRoot(library, downloads, summary.NeedsLibraryRoot, BackupRoot.Library) is { } libraryRefusal)
        {
            return Refused(RestoreOutcome.LibraryRootRefused) with
            {
                Summary = summary,
                Refusal = libraryRefusal,
                RefusedRoot = BackupRoot.Library,
                Detail = Restore.RootSentence(libraryRefusal, BackupRoot.Library),
            };
        }

        if (RefuseRoot(downloads, library, summary.NeedsDownloadDirectory, BackupRoot.Downloads) is { } downloadsRefusal)
        {
            return Refused(RestoreOutcome.DownloadDirectoryRefused) with
            {
                Summary = summary,
                Refusal = downloadsRefusal,
                RefusedRoot = BackupRoot.Downloads,
                Detail = Restore.RootSentence(downloadsRefusal, BackupRoot.Downloads),
            };
        }

        var roots = new BackupRoots(library, downloads);

        // The re-rooting refusal, and it runs over the whole document before
        // a row is written: a segment climbing out of its root would put a
        // restored path somewhere the person did not point at, and there is no
        // second chance to notice once the rows are in.
        if (Unplaceable(document, roots) is { Count: > 0 } stray)
        {
            return Refused(RestoreOutcome.PathOutsideItsRoot) with
            {
                Summary = summary,
                Found = stray,
            };
        }

        if (!await WriteAsync(installation, document, roots, cancellationToken))
        {
            return Refused(RestoreOutcome.NotOffered);
        }

        logger.LogInformation(
            "Restored a Backup written by {ToolVersion} at {WrittenAt}: {Indexers} indexer(s), "
            + "{Rules} automation rule(s), {Entries} library entry/entries, {Downloads} download(s), "
            + "{Arriving} arriving file(s).",
            document.ToolVersion,
            document.WrittenAt,
            summary.Indexers,
            summary.AutomationRules,
            summary.LibraryEntries,
            summary.Downloads,
            summary.ArrivingFiles);

        return new RestoreAct(
            RestoreOutcome.Restored,
            Restore.Sentence(RestoreOutcome.Restored),
            summary);
    }

    private static RestoreAct Refused(RestoreOutcome outcome) =>
        new(outcome, Restore.Sentence(outcome));

    private static string? Trimmed(string? path) =>
        string.IsNullOrWhiteSpace(path) ? null : path.Trim();

    /// <summary>
    /// What makes this installation non-empty, as ADR 0009 names it: an
    /// Indexer, an Automation Rule or a Library Entry.
    /// </summary>
    /// <remarks>
    /// Those three and not a fourth. They are the three a person recognises as
    /// <em>their</em> installation having been used, which is what the refusal
    /// is protecting; the Catalogue and the caches fill themselves on a fresh
    /// container within minutes and would make the window close on its own.
    /// </remarks>
    private async Task<List<string>> WhatIsAlreadyHereAsync(CancellationToken cancellationToken)
    {
        var found = new List<string>();
        var indexers = await context.Indexers.CountAsync(cancellationToken);
        var rules = await context.AutomationRules.CountAsync(cancellationToken);
        var entries = await context.LibraryEntries.CountAsync(cancellationToken);

        if (indexers > 0) found.Add($"{indexers} indexer(s) are configured.");
        if (rules > 0) found.Add($"{rules} automation rule(s) are configured.");
        if (entries > 0) found.Add($"{entries} library entry/entries are held.");

        return found;
    }

    private static BackupSummary Describe(BackupDocument document)
    {
        var used = Restore.RootsUsed(document);

        return new BackupSummary(
            document.FormatVersion,
            document.ToolVersion,
            document.WrittenAt,
            // The Installation's own Library root counts, so that an
            // installation which finished onboarding and filed nothing yet is
            // still asked where its library is.
            used.Contains(BackupRoot.Library) || document.Installation.LibraryRoot is { Length: > 0 },
            used.Contains(BackupRoot.Downloads) || document.Installation.PathMappingTo is { Length: > 0 },
            document.Installation.LibraryRoot,
            document.Installation.PathMappingTo,
            document.Indexers.Count,
            document.AutomationRules.Count,
            document.LibraryEntries.Count,
            document.VideoFiles.Count,
            document.Downloads.Count,
            document.ArrivingFiles.Count);
    }

    /// <summary>
    /// Whether a root the document needs can be used, asked by opening it.
    /// </summary>
    /// <param name="other">
    /// The other root, so that ADR 0010's overlap rule is checked here too — a
    /// Restore is the one moment both are answered at once, which makes it the
    /// only place the pair can be wrong together.
    /// </param>
    private static RootRefusal? RefuseRoot(string? path, string? other, bool needed, BackupRoot root)
    {
        if (path is null)
        {
            return needed ? RootRefusal.Unanswered : null;
        }

        if (!Path.IsPathRooted(path)) return RootRefusal.NotAbsolute;

        if (!Directories.Exists(path)) return RootRefusal.Missing;

        // The Library is written into; the Download Directory is only read, and
        // ADR 0009 is explicit that a Restore neither deletes content nor
        // invents a Filing. Asking for more than is used would refuse a
        // read-only downloads mount, which is a reasonable way to run this.
        if (root is BackupRoot.Library && !Directories.IsWritable(path)) return RootRefusal.NotWritable;

        if (root is BackupRoot.Downloads && !Directories.IsReadable(path)) return RootRefusal.NotReadable;

        if (other is null) return null;

        return LibraryRoot.Compare(path, other) switch
        {
            PathOverlap.Same => RootRefusal.TheSameAsTheOther,
            PathOverlap.Inside or PathOverlap.Contains => RootRefusal.OverlapsTheOther,
            _ => null,
        };
    }

    /// <summary>Every path the answered roots cannot place, as sentences.</summary>
    private static List<string> Unplaceable(BackupDocument document, BackupRoots roots) =>
        [.. Restore.Paths(document)
            .Where(found => roots.Absolute(found.Path) is null)
            .Select(found => $"{found.Where}: {found.Path.Root}/{found.Path.Path}")
            .Take(10)];

    /// <returns>
    /// False, with nothing written, where a password was set since the window
    /// was first checked.
    /// </returns>
    private async Task<bool> WriteAsync(
        InstallationRow installation,
        BackupDocument document,
        BackupRoots roots,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        // Asked again now that this holds the write lock: another request can
        // claim the installation while this one parses the file, and ADR 0010's
        // window closes for good the moment it does.
        if (await context.Installation.AnyAsync(row => row.PasswordHash != null, cancellationToken))
        {
            return false;
        }

        var carried = document.Installation;

        installation.NotificationsEnabled = carried.NotificationsEnabled;
        installation.NotificationWebhookUrl = carried.NotificationWebhookUrl;
        installation.PasswordHash = carried.PasswordHash;
        installation.PrdbApiKey = carried.PrdbApiKey;
        installation.PrdbUserHash = carried.PrdbUserHash;

        // The two answered roots replace what the file recorded. Everything
        // else about the mapping is SABnzbd's own view of its filesystem and is
        // no more ours to re-root than its category is.
        installation.LibraryRoot = carried.LibraryRoot is { Length: > 0 } ? roots.Library : null;
        installation.SabnzbdUrl = carried.SabnzbdUrl;
        installation.SabnzbdApiKey = carried.SabnzbdApiKey;
        installation.SabnzbdCategory = carried.SabnzbdCategory;
        installation.PathMappingFrom = carried.PathMappingFrom;
        installation.PathMappingTo = carried.PathMappingTo is { Length: > 0 } ? roots.Downloads : null;

        installation.OnboardingStep = carried.OnboardingStep;
        installation.SabnzbdSkipped = carried.SabnzbdSkipped;
        installation.IndexersSkipped = carried.IndexersSkipped;
        installation.PlanShortSince = carried.PlanShortSince;
        installation.RetryBudget = carried.RetryBudget;
        installation.PreferredDownloadQuality = carried.PreferredDownloadQuality;
        installation.AutomaticDownloadCap = carried.AutomaticDownloadCap;
        installation.DeleteLeftovers = carried.DeleteLeftovers;
        installation.ReportFulfilments = carried.ReportFulfilments;
        installation.ReportConfirmedAssignments = carried.ReportConfirmedAssignments;
        installation.PublishGeneratedPreviews = carried.PublishGeneratedPreviews;

        // ADR 0064: the person restoring is the person it was explained to, so
        // the stamp travels. A document from before the channel existed carries
        // null, which puts the restored installation exactly where an upgraded
        // one stands — explained before it publishes anything.
        installation.PreviewPublicationExplainedAt = carried.PreviewPublicationExplainedAt;

        installation.WhatsNewObservedAt = carried.WhatsNewObservedAt;
        installation.PrdbLastCheckedAt = carried.PrdbLastCheckedAt;
        installation.PrdbLastSuccessAt = carried.PrdbLastSuccessAt;
        installation.PrdbLastCheckOutcome = carried.PrdbLastCheckOutcome;
        installation.SabnzbdLastCheckedAt = carried.SabnzbdLastCheckedAt;
        installation.SabnzbdLastSuccessAt = carried.SabnzbdLastSuccessAt;
        installation.SabnzbdLastCheckOutcome = carried.SabnzbdLastCheckOutcome;

        // ADR 0033's translation, and there is nothing to translate back into:
        // the Catalogue is cache and this container has none yet. The time
        // restored above still separates new from seen; only the tie-break
        // between Videos created at exactly that moment is lost.
        installation.WhatsNewObservedVideoId = null;

        context.Installation.Update(installation);

        // The five seeded rows are this build's opinion about ADR 0006's gates,
        // and the document carries the person's. Replaced rather than merged:
        // the table is the setting, so a union of the two would be a third
        // answer nobody chose.
        await context.GateAdmissions.ExecuteDeleteAsync(cancellationToken);

        context.GateAdmissions.AddRange(document.GateAdmissions.Select(row => new GateAdmissionRow
        {
            Gate = row.Gate,
            Confidence = row.Confidence,
        }));

        context.Indexers.AddRange(document.Indexers.Select(row => new IndexerRow
        {
            Id = row.Id,
            Name = row.Name,
            Url = row.Url,
            ApiKey = row.ApiKey,
            Categories = row.Categories,
            LastVerdict = row.LastVerdict,
            LastCheckedAt = row.LastCheckedAt,
            LastSuccessAt = row.LastSuccessAt,
            Enabled = row.Enabled,
            Rank = row.Rank,
            DailyQueryBudget = row.DailyQueryBudget,
        }));

        context.AutomationRules.AddRange(document.AutomationRules.Select(row => new AutomationRuleRow
        {
            Id = row.Id,
            Name = row.Name,
            Enabled = row.Enabled,
            MinimumSize = row.MinimumSize,
            MaximumSize = row.MaximumSize,
            SuppliedWanted = row.SuppliedWanted,
        }));

        context.AutomationRuleIndexers.AddRange(
            document.AutomationRuleIndexers.Select(row => new AutomationRuleIndexerRow
            {
                AutomationRuleId = row.AutomationRuleId,
                IndexerId = row.IndexerId,
            }));

        context.LibraryEntries.AddRange(document.LibraryEntries.Select(row => new LibraryEntryRow
        {
            VideoId = row.VideoId,
            EntryDirectory = roots.Absolute(row.EntryDirectory)!,
            FiledAt = row.FiledAt,
        }));

        context.VideoFiles.AddRange(document.VideoFiles.Select(row => new VideoFileRow
        {
            Id = row.Id,
            LibraryEntryVideoId = row.LibraryEntryVideoId,
            FiledPath = roots.Absolute(row.FiledPath)!,
            QualityLabel = row.QualityLabel,
            SizeBytes = row.SizeBytes,
            RuntimeSeconds = row.RuntimeSeconds,
            Width = row.Width,
            Height = row.Height,
            VideoCodec = row.VideoCodec,
            OsHash = row.OsHash,
        }));

        context.Downloads.AddRange(document.Downloads.Select(row => new DownloadRow
        {
            Id = row.Id,
            VideoId = row.VideoId,
            IndexerId = row.IndexerId,
            DerivedReleaseId = row.DerivedReleaseId,
            SubmittedName = row.SubmittedName,
            NzoId = row.NzoId,
            SubmissionState = row.SubmissionState,
            State = row.State,
            Cause = row.Cause,
            LastSabnzbdStatus = row.LastSabnzbdStatus,
            FailMessage = row.FailMessage,
            StageLog = row.StageLog,
            Storage = row.Storage,
            ConsecutiveAbsences = row.ConsecutiveAbsences,
            OutstandingSince = row.OutstandingSince,
            TidiedAt = row.TidiedAt,
            OriginIsPerson = row.OriginIsPerson,
            CreatedAt = row.CreatedAt,
        }));

        context.DownloadOriginRules.AddRange(
            document.DownloadOriginRules.Select(row => new DownloadOriginRuleRow
            {
                Id = row.Id,
                DownloadId = row.DownloadId,
                AutomationRuleId = row.AutomationRuleId,
                RuleName = row.RuleName,
            }));

        context.CollectionUndos.AddRange((document.CollectionUndos ?? []).Select(row => new CollectionUndoRow
        {
            Id = row.Id, CollectionFileId = row.CollectionFileId, VideoFileId = row.VideoFileId, VideoId = row.VideoId,
            SourcePath = roots.Absolute(row.SourcePath)!, DestinationPath = roots.Absolute(row.DestinationPath)!,
            SourceRoot = roots.Absolute(row.SourceRoot)!, DestinationRoot = roots.Absolute(row.DestinationRoot)!,
            SizeBytes = row.SizeBytes, OsHash = row.OsHash, ContentHash = row.ContentHash,
            Approved = false, RequestedAt = row.RequestedAt, StartedAt = row.StartedAt,
            AttemptedAt = null, CompletedAt = row.CompletedAt, Error = row.Error,
        }));
        context.CollectionPreparations.AddRange((document.CollectionPreparations ?? []).Select(row => new CollectionPreparationRow
        {
            Id = row.Id,
            Phase = (document.CollectionUndos ?? []).Any(undo => undo.CompletedAt == null) ? "Undoing"
                : row.Phase == "UndoComplete" ? "UndoComplete" : "Inventory",
            Revision = row.Revision + 1,
            StartedAt = row.StartedAt,
            Error = row.Error,
        }));

        context.CollectionRoots.AddRange((document.CollectionRoots ?? []).Select(row => new CollectionRootRow
        {
            Id = row.Id,
            Path = roots.Absolute(row.Path)!,
            IsLibrary = row.IsLibrary,
        }));

        context.CollectionFiles.AddRange((document.CollectionFiles ?? []).Select(row => new CollectionFileRow
        {
            Id = row.Id,
            RootId = row.RootId,
            SourcePath = roots.Absolute(row.SourcePath)!,
            SizeBytes = row.SizeBytes,
            LastWriteAt = row.LastWriteAt,
            Probed = row.Probed,
            ApprovedAt = row.ApprovedAt,
            LeftAt = row.LeftAt,
            PlannedPath = row.PlannedPath is null ? null : roots.Absolute(row.PlannedPath),
            ApprovedEvidence = row.ApprovedEvidence,
            PreviewEvidence = row.PreviewEvidence,
            PreviewDetail = row.PreviewDetail,
            ValidatedAt = null,
        }));

        context.AutopilotBaselines.AddRange((document.AutopilotBaselines ?? []).Select(row => new AutopilotBaselineRow
        {
            UserHash = row.UserHash,
            BaselineAt = row.BaselineAt,
        }));

        context.AutopilotMemberships.AddRange((document.AutopilotMemberships ?? []).Select(row => new AutopilotMembershipRow
        {
            UserHash = row.UserHash,
            VideoId = row.VideoId,
            WantedSinceAt = row.WantedSinceAt,
            Admitted = row.Admitted,
            InitialBatch = row.InitialBatch,
        }));

        context.ArrivingFiles.AddRange(document.ArrivingFiles.Select(row => new ArrivingFileRow
        {
            Id = row.Id,
            DownloadId = row.DownloadId,
            IndexerId = row.IndexerId,
            DerivedReleaseId = row.DerivedReleaseId,
            SourcePath = roots.Absolute(row.SourcePath)!,
            ArrivedName = row.ArrivedName,
            IsOnDisk = row.IsOnDisk,
            State = row.State,
            Reason = row.Reason,
            VideoId = row.VideoId,
            SiteId = row.SiteId,
            SizeBytes = row.SizeBytes,
            RuntimeSeconds = row.RuntimeSeconds,
            Width = row.Width,
            Height = row.Height,
            VideoCodec = row.VideoCodec,
            QualityLabel = row.QualityLabel,
            OsHash = row.OsHash,
            IntendedPath = row.IntendedPath is null ? null : roots.Absolute(row.IntendedPath),
            LastAttemptedAt = row.LastAttemptedAt,
            Confidence = row.Confidence,
            MatchedBy = row.MatchedBy,
            ProbeOutcome = row.ProbeOutcome,
            ProbeError = row.ProbeError,
        }));

        context.ArrivingFileCandidates.AddRange(
            document.ArrivingFileCandidates.Select(row => new ArrivingFileCandidateRow
            {
                ArrivingFileId = row.ArrivingFileId,
                VideoId = row.VideoId,
            }));

        context.ReportedStates.AddRange(document.ReportedStates.Select(row => new ReportedStateRow
        {
            VideoId = row.VideoId,
            UserHash = row.UserHash,
            IsFulfilled = row.IsFulfilled,
            Quality = row.Quality,
            FulfilledAt = row.FulfilledAt,
            TerminalOutcome = row.TerminalOutcome,
        }));

        context.ConfirmedAssignments.AddRange(
            document.ConfirmedAssignments.Select(row => new ConfirmedAssignmentRow
            {
                OsHash = row.OsHash,
                VideoId = row.VideoId,
                UserHash = row.UserHash,
                SizeBytes = row.SizeBytes,
                ArrivalFileName = row.ArrivalFileName,
                ReleaseName = row.ReleaseName,
                RuntimeSeconds = row.RuntimeSeconds,
                Width = row.Width,
                Height = row.Height,
                VideoCodec = row.VideoCodec,
                PrdbAnswer = row.PrdbAnswer,
                SentAt = row.SentAt,
            }));

        context.OperationLogEntries.AddRange(
            document.OperationLog.Select(row => new OperationLogEntryRow
            {
                Id = row.Id,
                Act = row.Act,
                VideoFileId = row.VideoFileId,
                LibraryEntryVideoId = row.LibraryEntryVideoId,
                VideoId = row.VideoId,
                DownloadId = row.DownloadId,
                PathBefore = row.PathBefore is null ? null : roots.Absolute(row.PathBefore),
                PathAfter = row.PathAfter is null ? null : roots.Absolute(row.PathAfter),
                DisplacedPath = row.DisplacedPath is null ? null : roots.Absolute(row.DisplacedPath),
                LeftoverNamesJson = row.LeftoverNamesJson,
                Actor = row.Actor,
                Reason = row.Reason,
                At = row.At,
            }));

        context.AccountPreferenceWrites.AddRange(
            document.AccountPreferenceWrites.Select(row => new AccountPreferenceWriteRow
            {
                Id = row.Id,
                Kind = row.Kind,
                EntityId = row.EntityId,
                Desired = row.Desired,
                RequestedAt = row.RequestedAt,
                LastFailure = row.LastFailure,
                Blocked = row.Blocked,
            }));

        context.IdentificationFlags.AddRange(
            // Absent from a format-1 document, which is the same state as an
            // installation that has never flagged anything.
            (document.IdentificationFlags ?? []).Select(row => new IdentificationFlagRow
            {
                VideoFileId = row.VideoFileId,
                VideoId = row.VideoId,
                NowNamesVideoId = row.NowNamesVideoId,
                Reason = row.Reason,
                At = row.At,
            }));

        context.PreviewPublications.AddRange(
            // ADR 0064's history, and the section whose absence is not a
            // shrug: without it a Restore would publish every filed file a
            // second time, and a duplicate in a public gallery cannot be
            // withdrawn. Absent from a format-3 document, which is an
            // installation that had submitted nothing.
            //
            // The states arrive as they were written, including the two that
            // describe bytes this document does not carry. The uploading
            // routine settles both: a row saying Ready finds nothing on disk
            // and goes back to its intent, and one saying Sending is an
            // unanswered request and becomes uncertain. Neither is decided
            // here, because a Restore is not the only way to arrive at them.
            (document.PreviewPublications ?? []).Select(row => new PreviewPublicationRow
            {
                Id = row.Id,
                VideoFileId = row.VideoFileId,
                VideoPrdbId = row.VideoPrdbId,
                OsHash = row.OsHash,
                UserHash = row.UserHash,
                OutputVersion = row.OutputVersion,
                State = row.State,
                Note = row.Note,
                IntendedAt = row.IntendedAt,
                SettledAt = row.SettledAt,
                PrdbImageId = row.PrdbImageId,
                ModerationTargetId = row.ModerationTargetId,
                SubmittedUnder = row.SubmittedUnder,
            }));

        await context.SaveChangesAsync(cancellationToken);

        // The walk state and the routine rows of the restored Indexers are
        // cache, so the document has none, and a routine without a row never
        // runs (ADR 0038). This is what a restart would do for them.
        await discovery.EnsureFoundationAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(carried.PrdbApiKey))
        {
            // As when a first key is saved: these have already taken an empty
            // turn without one, and would otherwise wait out their cadence.
            string[] feeds =
            [
                PrdbAccountRoutine.RoutineName,
                WantedVideoFeedRoutine.RoutineName,
                FavouriteSiteFeedRoutine.RoutineName,
                FavouriteActorFeedRoutine.RoutineName,
                IgnoredSiteFeedRoutine.RoutineName,
            ];
            var now = time.GetUtcNow();

            await context.Routines
                .Where(row => feeds.Contains(row.Name))
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.DueAt, now), cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return true;
    }
}
