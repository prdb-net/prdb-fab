using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core;
using Prdb.Fab.Core.Filing;
using Prdb.Fab.Infrastructure.Persistence;

namespace Prdb.Fab.Infrastructure.Filing;

/// <summary>The Review Queue and the two universal exits from it.</summary>
public sealed class ReviewQueue(
    FabDbContext context,
    PreviewHashEvidence evidence,
    VideoFileMover mover,
    ContentMutationLock content,
    TimeProvider time)
{
    public const int APage = 50;

    /// <param name="group">
    /// One of ADR 0069's groups. Without one, everything waiting for a person —
    /// or, for one Download, everything it left open, because whoever follows a
    /// Download here is asking about that Download and not about the queue.
    /// </param>
    public async Task<ReviewQueuePage> ReadAsync(
        ReviewQueueGroup? group,
        Guid? downloadId,
        int page,
        CancellationToken cancellationToken = default,
        Guid? fileId = null)
    {
        var wanted = Paging.Wanted(page);
        IQueryable<ArrivingFileRow> InScope(IQueryable<ArrivingFileRow> rows)
        {
            if (downloadId is not null)
            {
                rows = rows.Where(row => row.DownloadId == downloadId);
            }
            return fileId is null ? rows : rows.Where(row => row.Id == fileId);
        }

        var open = InScope(group is { } one ? context.ReviewGroup(one)
            : downloadId is null && fileId is null ? context.ReviewWaiting()
            : context.ArrivingFiles.Where(row => row.Reason != null)).AsNoTracking();

        var counts = new ReviewQueueCounts(
            await InScope(context.ReviewGroup(ReviewQueueGroup.Proposed)).CountAsync(cancellationToken),
            await InScope(context.ReviewGroup(ReviewQueueGroup.Candidates)).CountAsync(cancellationToken),
            await InScope(context.ReviewGroup(ReviewQueueGroup.Library)).CountAsync(cancellationToken),
            await InScope(context.ReviewGroup(ReviewQueueGroup.NoMatch)).CountAsync(cancellationToken));
        var total = await open.CountAsync(cancellationToken);
        // What prdb names comes first: it is the ordinary entry, it is decided
        // at a glance, and it is what is confirmed together. The rest follow in
        // the order the groups are offered.
        //
        // Within that, newest first, and the id is the only key that can say so: an
        // ArrivingFile carries no timestamp. It works because every one of them
        // is created with Guid.CreateVersion7, whose leading bits are the
        // creation instant, so the descending id order is the arrival order and
        // is total — two files arriving in the same tick still cannot swap
        // places between two reads. Anything that stops minting these ids that
        // way has to give this query a time column instead.
        var arrivals = await open
            .OrderBy(row =>
                row.Reason == ArrivingFileReason.Unidentified && row.VideoId != null ? 0
                : row.Reason == ArrivingFileReason.Unidentified
                    && context.ArrivingFileCandidates.Any(candidate => candidate.ArrivingFileId == row.Id) ? 1
                : row.Reason == ArrivingFileReason.Unidentified
                    || row.Reason == ArrivingFileReason.UnreadableQuality ? 3
                : 2)
            .ThenByDescending(row => row.Id)
            .Skip(Paging.Skip(wanted, APage))
            .Take(APage)
            .ToListAsync(cancellationToken);

        var entries = new List<ReviewQueueEntry>(arrivals.Count);
        foreach (var arrival in arrivals)
        {
            entries.Add(await EntryAsync(arrival, cancellationToken));
        }

        return new ReviewQueuePage(entries, wanted, APage, total, counts);
    }

    public async Task<ReviewSelectionPreview> PreviewAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        var distinct = ids.Distinct().ToArray();
        var rows = await context.ArrivingFiles
            .AsNoTracking()
            .Where(row => distinct.Contains(row.Id) && row.Reason != null)
            .OrderBy(row => row.ArrivedName)
            .Select(row => new ReviewSelectionFile(
                row.Id,
                row.ArrivedName,
                row.SourcePath,
                row.SizeBytes,
                row.Reason!.Value,
                row.IsOnDisk))
            .ToListAsync(cancellationToken);
        var ready = distinct.Length > 0 && rows.Count == distinct.Length;

        return new ReviewSelectionPreview(
            ready ? ReviewSelectionOutcome.Ready : ReviewSelectionOutcome.SelectionChanged,
            rows,
            ready
                ? "Every selected Video File is still open in the Review Queue."
                : "The Review Queue selection changed; nothing was changed.");
    }

    public async Task<ReviewSelectionVerdict> DeleteAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        using var lease = await EnterForReplacementsAsync(ids, cancellationToken);
        var preview = await PreviewAsync(ids, cancellationToken);
        if (preview.Outcome != ReviewSelectionOutcome.Ready)
        {
            return new ReviewSelectionVerdict(preview.Outcome, 0, preview.Detail);
        }

        var selected = preview.Files.Select(file => file.Id).ToArray();
        var rows = await context.ArrivingFiles
            .AsTracking()
            .Where(row => selected.Contains(row.Id) && row.Reason != null)
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken);
        if (rows.Count != selected.Length
            || (lease is null && rows.Any(row => row.State == ArrivingFileState.Filing)))
        {
            return Changed();
        }

        if (await ReplacementInPlaceAsync(selected, cancellationToken))
        {
            return Changed(FinishingReplacement);
        }

        foreach (var row in rows)
        {
            if (!File.Exists(row.SourcePath)
                || new FileInfo(row.SourcePath).Length != row.SizeBytes)
            {
                row.IsOnDisk = false;
                await context.SaveChangesAsync(cancellationToken);
                return Changed("A selected Video File is no longer present at the confirmed size; nothing else was deleted.");
            }
        }

        foreach (var row in rows)
        {
            // Between two files is the only place to stop. Once one is gone its
            // record has to follow, whether or not the browser is still there.
            cancellationToken.ThrowIfCancellationRequested();
            File.Delete(row.SourcePath);
            var now = time.GetUtcNow();
            context.OperationLogEntries.Add(new OperationLogEntryRow
            {
                Id = Guid.CreateVersion7(now),
                Act = "Deleted",
                VideoId = row.VideoId,
                DownloadId = row.DownloadId,
                PathBefore = row.SourcePath,
                Actor = "Person",
                Reason = $"Review Queue: {row.Reason}",
                At = now,
            });
            var collectionFile = await context.CollectionFiles.AsTracking().SingleOrDefaultAsync(file => file.Id == row.Id, CancellationToken.None);
            if (collectionFile is not null) collectionFile.LeftAt = now;
            context.ArrivingFiles.Remove(row);
            await context.SaveChangesAsync(CancellationToken.None);
        }

        return new ReviewSelectionVerdict(
            ReviewSelectionOutcome.Deleted,
            rows.Count,
            $"Deleted {rows.Count} confirmed Video File(s).");
    }

    public async Task<ReviewSelectionVerdict> DismissAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        using var lease = await EnterForReplacementsAsync(ids, cancellationToken);
        var preview = await PreviewAsync(ids, cancellationToken);
        if (preview.Outcome != ReviewSelectionOutcome.Ready)
        {
            return new ReviewSelectionVerdict(preview.Outcome, 0, preview.Detail);
        }

        var selected = preview.Files.Select(file => file.Id).ToArray();
        if (await ReplacementInPlaceAsync(selected, cancellationToken))
        {
            return Changed(FinishingReplacement);
        }

        var held = lease is not null;
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var removed = await context.ArrivingFiles
            .Where(row => selected.Contains(row.Id)
                && row.Reason != null
                && context.ArrivingFiles.Count(candidate =>
                    selected.Contains(candidate.Id) && candidate.Reason != null
                    && (held || candidate.State != ArrivingFileState.Filing)) == selected.Length)
            .ExecuteDeleteAsync(cancellationToken);

        if (removed == selected.Length)
        {
            await context.CollectionFiles.Where(file => selected.Contains(file.Id))
                .ExecuteUpdateAsync(update => update.SetProperty(file => file.LeftAt, time.GetUtcNow()), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        return removed == selected.Length
            ? new ReviewSelectionVerdict(
                ReviewSelectionOutcome.Dismissed,
                removed,
                "The entries were dismissed. Their Video Files were left exactly where they were.")
            : Changed();
    }

    private const string FinishingReplacement =
        "The confirmed replacement is already in the Library and is being finished; nothing was changed.";

    /// <summary>
    /// Waits for the File lane where a selected entry is a confirmed replacement.
    /// </summary>
    /// <remarks>
    /// Its row is what Filing finishes and recovers the replacement from. Every
    /// other entry is out of that lane's reach, so deciding about it does not
    /// wait for a copy that can take an hour.
    /// </remarks>
    private async Task<IDisposable?> EnterForReplacementsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken) =>
        await context.ArrivingFiles.AnyAsync(
            row => ids.Contains(row.Id) && row.State == ArrivingFileState.Filing,
            cancellationToken)
            ? await content.EnterAsync(cancellationToken)
            : null;

    /// <summary>
    /// Whether an interrupted replacement has already put its file in the
    /// Library, so that only its row can still correct the record.
    /// </summary>
    private async Task<bool> ReplacementInPlaceAsync(
        IReadOnlyCollection<Guid> selected,
        CancellationToken cancellationToken)
    {
        var replacements = await context.ArrivingFiles
            .AsNoTracking()
            .Where(row => selected.Contains(row.Id)
                && row.State == ArrivingFileState.Filing
                && row.IntendedPath != null)
            .ToListAsync(cancellationToken);
        foreach (var row in replacements)
        {
            // Filing's own test for a replacement that only has to be finished.
            if (File.Exists(row.IntendedPath)
                && mover.Matches(row.IntendedPath!, row.SizeBytes, row.OsHash)
                && (row.OsHash is not null
                    || !File.Exists(row.SourcePath)
                    || await mover.SameBytesAsync(row.SourcePath, row.IntendedPath!, cancellationToken)))
            {
                return true;
            }
        }

        return false;
    }

    private async Task<ReviewQueueEntry> EntryAsync(
        ArrivingFileRow arrival,
        CancellationToken cancellationToken)
    {
        var download = await context.Downloads
            .AsNoTracking()
            .Where(row => row.Id == arrival.DownloadId)
            .Select(row => new ReviewDownload(row.Id, row.SubmittedName))
            .SingleOrDefaultAsync(cancellationToken);
        var indexer = await context.Indexers
            .AsNoTracking()
            .Where(row => row.Id == arrival.IndexerId)
            .Select(row => row.Name)
            .SingleOrDefaultAsync(cancellationToken) ?? "Unknown Indexer";
        var release = await context.Releases
            .AsNoTracking()
            .Where(row => row.IndexerId == arrival.IndexerId
                && row.DerivedReleaseId == arrival.DerivedReleaseId)
            .Select(row => row.Title)
            .SingleOrDefaultAsync(cancellationToken) ?? download?.Name ?? arrival.ArrivedName;
        var video = await VideoAsync(arrival.VideoId, cancellationToken);
        var candidates = await context.ArrivingFileCandidates
            .AsNoTracking()
            .Where(row => row.ArrivingFileId == arrival.Id)
            .Join(
                context.CatalogueVideos,
                candidate => candidate.VideoId,
                candidate => candidate.PrdbId,
                (_, candidate) => candidate)
            .OrderBy(row => row.Title)
            .Select(row => new ReviewVideo(
                row.PrdbId,
                row.Title,
                row.Site == null ? null : row.Site.Title,
                row.ReleaseDate,
                row.DurationMs,
                row.DurationFileCount,
                row.Id))
            .ToListAsync(cancellationToken);
        var filed = await FiledComparisonAsync(arrival, cancellationToken);

        // ADR 0062, from the reading side: what the evidence said about this
        // file, and the pictures a person may be shown while they decide. The
        // reason is worked out from the same rows the sweep reads rather than
        // stored beside the file, so the queue cannot show one account of it
        // while the sweep acts on another.
        var named = (await evidence.EvidenceForAsync([arrival.OsHash], cancellationToken))
            .Values.FirstOrDefault() ?? [];
        var automatic = PreviewHashEvidence.OutcomeOf(
            named,
            [.. candidates.Select(row => row.Id)],
            arrival.VideoId,
            arrival.MatchedBy);
        var pictures = await PicturesAsync(arrival.OsHash, cancellationToken);

        return new ReviewQueueEntry(
            arrival.Id,
            arrival.Reason!.Value,
            ReviewQueueGroups.Of(arrival.Reason.Value, arrival.VideoId is not null, candidates.Count > 0),
            ReviewQueueActions.For(arrival.Reason.Value),
            arrival.ArrivedName,
            arrival.SourcePath,
            arrival.IsOnDisk,
            arrival.SizeBytes,
            arrival.RuntimeSeconds,
            arrival.QualityLabel,
            arrival.Width,
            arrival.Height,
            arrival.VideoCodec,
            arrival.ProbeError,
            arrival.Confidence,
            arrival.MatchedBy,
            video,
            candidates,
            filed,
            download,
            release,
            indexer,
            automatic,
            pictures);
    }

    /// <summary>
    /// The user previews made from this exact file, which is the image context
    /// a person deciding may be shown.
    /// </summary>
    /// <remarks>
    /// <strong>Selecting one of these is not a decision.</strong> They are
    /// pictures of the file in front of the person, and looking at one says
    /// nothing about which Video it is — that is still an act they take
    /// deliberately, and it is still what becomes a Confirmed Assignment.
    /// Withdrawn previews are not among them, because the row is not shown and
    /// the bytes would not be served.
    /// </remarks>
    private async Task<IReadOnlyList<ReviewPicture>> PicturesAsync(
        string? osHash,
        CancellationToken cancellationToken)
    {
        if (Core.Sync.UserPreviewHash.Normalise(osHash) is not { } hash)
        {
            return [];
        }

        var rows = await context.UserPreviews
            .AsNoTracking()
            .Where(row => row.OsHash == hash && row.Shown)
            .OrderBy(row => row.DisplayOrder)
            .ThenBy(row => row.CreatedAtUtc)
            .ThenBy(row => row.PrdbId)
            .Take(12)
            .ToListAsync(cancellationToken);

        return
        [
            .. rows
                .Where(row => Core.Sync.UserPreviewAsset.IsKnown(row.Kind))
                .Select(row => new ReviewPicture(
                    row.PrdbId,
                    Sync.PreviewAssetCache.VersionOf(row),
                    Core.Sync.UserPreviewAsset.IsSprite(row.Kind))),
        ];
    }

    private async Task<ReviewVideo?> VideoAsync(Guid? videoId, CancellationToken cancellationToken)
    {
        if (videoId is null) return null;

        return await context.CatalogueVideos
            .AsNoTracking()
            .Where(row => row.PrdbId == videoId)
            .Select(row => new ReviewVideo(
                row.PrdbId,
                row.Title,
                row.Site == null ? null : row.Site.Title,
                row.ReleaseDate,
                row.DurationMs,
                row.DurationFileCount,
                row.Id,
                Sync.CatalogueAvailability.Notice(row.Available, row.MergedIntoId)))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private async Task<ReviewFiledFile?> FiledComparisonAsync(
        ArrivingFileRow arrival,
        CancellationToken cancellationToken)
    {
        IQueryable<VideoFileRow> files = context.VideoFiles.AsNoTracking();
        if (arrival.Reason == ArrivingFileReason.IdenticalFile && arrival.OsHash is { } hash)
        {
            files = files.Where(row => row.OsHash == hash);
        }
        else if (arrival.VideoId is { } videoId && arrival.QualityLabel is { } quality)
        {
            files = files.Where(row => row.LibraryEntryVideoId == videoId && row.QualityLabel == quality);
        }
        else
        {
            return null;
        }

        return await files
            .OrderBy(row => row.Id)
            .Select(row => new ReviewFiledFile(row.FiledPath, row.QualityLabel, row.SizeBytes))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static ReviewSelectionVerdict Changed(string? detail = null) => new(
        ReviewSelectionOutcome.SelectionChanged,
        0,
        detail ?? "The Review Queue selection changed; nothing was changed.");
}

public enum ReviewSelectionOutcome { Ready, SelectionChanged, Deleted, Dismissed }

public sealed record ReviewSelectionFile(
    Guid Id,
    string FileName,
    string Path,
    long SizeBytes,
    ArrivingFileReason Reason,
    bool IsOnDisk);

public sealed record ReviewSelectionPreview(
    ReviewSelectionOutcome Outcome,
    IReadOnlyList<ReviewSelectionFile> Files,
    string Detail);

public sealed record ReviewSelectionVerdict(ReviewSelectionOutcome Outcome, int Changed, string Detail);

public sealed record ReviewDownload(Guid Id, string Name);
public sealed record ReviewFiledFile(string Path, string Quality, long SizeBytes);
public sealed record ReviewVideo(
    Guid Id,
    string Title,
    string? Site,
    DateOnly? ReleaseDate,
    long? ConsensusRuntimeMs = null,
    int? ConsensusRuntimeFileCount = null,
    long? ArtworkId = null,
    string? CatalogueNotice = null);

public sealed record ReviewQueueEntry(
    Guid Id,
    ArrivingFileReason Reason,
    ReviewQueueGroup Group,
    ReviewQueueAction? ActingAction,
    string FileName,
    string Path,
    bool IsOnDisk,
    long SizeBytes,
    long? RuntimeSeconds,
    string? Quality,
    int? Width,
    int? Height,
    string? VideoCodec,
    string? ProbeError,
    Core.ReleaseDiscovery.IdentificationConfidence? Confidence,
    Core.ReleaseDiscovery.IdentificationRung? MatchedBy,
    ReviewVideo? Video,
    IReadOnlyList<ReviewVideo> Candidates,
    ReviewFiledFile? FiledFile,
    ReviewDownload? Download,
    string Release,
    string Indexer,
    /// <summary>
    /// What ADR 0062's evidence made of this file, and therefore the reason
    /// automatic Identification did not proceed where it did not.
    /// </summary>
    Core.Filing.PreviewHashOutcome AutomaticIdentification,
    /// <summary>
    /// The user previews made from this exact file. Context for a person, and
    /// never a control: selecting one is not a Confirmed Assignment.
    /// </summary>
    IReadOnlyList<ReviewPicture> Pictures);

/// <summary>One picture of the file under review, addressed the way ADR 0061 addresses them.</summary>
public sealed record ReviewPicture(Guid PrdbId, string Version, bool Sprite);

public sealed record ReviewQueuePage(
    IReadOnlyList<ReviewQueueEntry> Entries,
    int Page,
    int PageSize,
    int Total,
    ReviewQueueCounts Counts);

/// <summary>How many open entries each of ADR 0069's groups holds.</summary>
public sealed record ReviewQueueCounts(int Proposed, int Candidates, int Library, int NoMatch);
