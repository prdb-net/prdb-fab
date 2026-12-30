using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core.Filing;
using Prdb.Fab.Core.Sync;
using Prdb.Fab.Infrastructure.Connections;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.Sync;

namespace Prdb.Fab.Infrastructure.Filing;

/// <summary>The reason-bound Review Queue actions, and the confirmation that spans several entries.</summary>
public sealed class ReviewDecisions(
    FabDbContext context,
    PrdbGateway prdb,
    VideoDetails details)
{
    public async Task<ReviewDecisionVerdict> FileAsAsync(
        Guid arrivingFileId,
        Guid videoId,
        CancellationToken cancellationToken = default)
    {
        var arrival = await OpenAsync(arrivingFileId, ArrivingFileReason.Unidentified, cancellationToken);
        if (arrival is null) return Changed();

        var installation = await context.Installation
            .AsNoTracking()
            .Select(row => new { row.PrdbApiKey, row.PrdbUserHash })
            .SingleAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(installation.PrdbApiKey)
            || string.IsNullOrWhiteSpace(installation.PrdbUserHash)
            || string.IsNullOrWhiteSpace(arrival.OsHash))
        {
            return new ReviewDecisionVerdict(
                ReviewDecisionOutcome.CannotAct,
                "The selected file cannot create the required Confirmed Assignment.");
        }

        var detail = await prdb.AskAsync(
            installation.PrdbApiKey,
            PrdbWork.Identification,
            (client, token) => client.Videos[videoId].GetAsync(cancellationToken: token),
            cancellationToken);
        if (detail?.Id != videoId)
        {
            return new ReviewDecisionVerdict(
                ReviewDecisionOutcome.VideoNotFound,
                "prdb no longer returns the selected Video.");
        }

        await details.WriteAsync(detail, cancellationToken);
        await AssignAsync(arrival, videoId, installation.PrdbUserHash, cancellationToken);

        return new ReviewDecisionVerdict(
            ReviewDecisionOutcome.QueuedForFiling,
            "The Confirmed Assignment was recorded and the file returned to ordinary Filing checks.");
    }

    /// <summary>
    /// Confirms that each file is the Video prdb proposed for it (ADR 0069).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each pair names the Video the person was looking at. An entry whose
    /// proposal has changed since is refused rather than confirmed as something
    /// nobody saw, and one refusal does not hold up the others.
    /// </para>
    /// <para>
    /// <strong>No prdb request.</strong> The proposal arrived with its details,
    /// so the Catalogue already holds what Filing needs. An entry it does not
    /// hold enough of, or whose Video prdb has withdrawn, is refused here and
    /// decided on its own, where <see cref="FileAsAsync"/> asks prdb again.
    /// </para>
    /// </remarks>
    public async Task<ReviewConfirmVerdict> ConfirmAsync(
        IReadOnlyCollection<ReviewProposal> proposals,
        CancellationToken cancellationToken = default)
    {
        var userHash = await context.Installation
            .AsNoTracking()
            .Select(row => row.PrdbUserHash)
            .SingleAsync(cancellationToken);
        var refused = new List<ReviewConfirmRefusal>();
        var confirmed = 0;

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        foreach (var (arrivingFileId, videoId) in proposals.DistinctBy(proposal => proposal.ArrivingFileId))
        {
            var arrival = await OpenAsync(arrivingFileId, ArrivingFileReason.Unidentified, cancellationToken);
            var refusal = arrival?.VideoId != videoId
                ? "It changed since this page was read."
                : string.IsNullOrWhiteSpace(userHash) || string.IsNullOrWhiteSpace(arrival.OsHash)
                    ? "It cannot create the required Confirmed Assignment."
                    : !await context.CatalogueVideos.AnyAsync(
                        row => row.PrdbId == videoId && row.Available && row.SiteId != null,
                        cancellationToken)
                        ? "The Catalogue does not hold this Video completely. Open the file to decide it on its own."
                        : null;
            if (refusal is not null)
            {
                refused.Add(new ReviewConfirmRefusal(arrivingFileId, arrival?.ArrivedName, refusal));
                continue;
            }

            await AssignAsync(arrival!, videoId, userHash!, cancellationToken);
            confirmed++;
        }

        await transaction.CommitAsync(cancellationToken);
        return new ReviewConfirmVerdict(confirmed, refused);
    }

    /// <summary>Records what a person said, and puts the file back through the ordinary Filing checks.</summary>
    private async Task AssignAsync(
        ArrivingFileRow arrival,
        Guid videoId,
        string userHash,
        CancellationToken cancellationToken)
    {
        var osHash = arrival.OsHash!;
        var releaseName = await context.Releases
            .AsNoTracking()
            .Where(row => row.IndexerId == arrival.IndexerId
                && row.DerivedReleaseId == arrival.DerivedReleaseId)
            .Select(row => row.Title)
            .SingleOrDefaultAsync(cancellationToken)
            ?? await context.Downloads
                .Where(row => row.Id == arrival.DownloadId)
                .Select(row => row.SubmittedName)
                .SingleOrDefaultAsync(cancellationToken) ?? arrival.ArrivedName;
        var assignment = await context.ConfirmedAssignments
            .AsTracking()
            .SingleOrDefaultAsync(row => row.OsHash == osHash
                && row.VideoId == videoId
                && row.UserHash == userHash,
                cancellationToken);
        if (assignment is null)
        {
            context.ConfirmedAssignments.Add(new ConfirmedAssignmentRow
            {
                OsHash = osHash,
                VideoId = videoId,
                UserHash = userHash,
                SizeBytes = arrival.SizeBytes,
                ArrivalFileName = arrival.ArrivedName,
                ReleaseName = releaseName,
                RuntimeSeconds = arrival.RuntimeSeconds,
                Width = arrival.Width,
                Height = arrival.Height,
                VideoCodec = arrival.VideoCodec,
            });
        }

        await context.ArrivingFileCandidates
            .Where(row => row.ArrivingFileId == arrival.Id)
            .ExecuteDeleteAsync(cancellationToken);
        arrival.VideoId = videoId;
        arrival.SiteId = null;
        // The person's answer replaces the automatic one, and its provenance
        // goes with it: neither a changed gate nor the preview-hash sweep may
        // take back what a person decided (ADR 0062).
        arrival.Confidence = null;
        arrival.MatchedBy = null;
        arrival.Reason = null;
        arrival.State = ArrivingFileState.AwaitingFiling;
        arrival.IntendedPath = null;
        var collectionFile = await context.CollectionFiles.AsTracking().SingleOrDefaultAsync(file => file.Id == arrival.Id, cancellationToken);
        if (collectionFile is not null)
            await CollectionChanges.ReplanAsync(context, collectionFile, "Review the confirmed Identification and its destination.", cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<ReviewDecisionVerdict> FileAsOnlyCopyAsync(
        Guid arrivingFileId,
        CancellationToken cancellationToken = default)
    {
        var arrival = await OpenAsync(arrivingFileId, ArrivingFileReason.EntryMissing, cancellationToken);
        if (arrival?.VideoId is not { } videoId) return Changed();

        var entry = await context.LibraryEntries
            .AsTracking()
            .SingleOrDefaultAsync(row => row.VideoId == videoId, cancellationToken);
        if (entry is null) return Changed();

        // The reason was recorded earlier, and a mount may have come back since.
        // Only a directory that is still gone is corrected in the record.
        var missing = !Directory.Exists(entry.EntryDirectory);
        if (missing) context.LibraryEntries.Remove(entry);
        arrival.Reason = null;
        arrival.State = ArrivingFileState.AwaitingFiling;
        arrival.IntendedPath = null;
        var collectionFile = await context.CollectionFiles.AsTracking().SingleOrDefaultAsync(file => file.Id == arrival.Id, cancellationToken);
        if (collectionFile is not null)
            await CollectionChanges.ReplanAsync(context, collectionFile, "Review the confirmed Identification and its destination.", cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return new ReviewDecisionVerdict(
            ReviewDecisionOutcome.QueuedForFiling,
            missing
                ? "The missing Library Entry record was cleared and the arriving file will be filed as the only copy."
                : "The Entry Directory is present again. The file was returned to ordinary Filing checks.");
    }

    public async Task<ReviewDecisionVerdict> ReplaceAsync(
        Guid arrivingFileId,
        CancellationToken cancellationToken = default)
    {
        var arrival = await OpenAsync(arrivingFileId, ArrivingFileReason.Duplicate, cancellationToken);
        if (arrival?.VideoId is not { } videoId || arrival.QualityLabel is not { } quality)
        {
            return Changed();
        }

        if (arrival.DownloadId is null)
            return new(ReviewDecisionOutcome.CannotAct, "Leave this duplicate in the collection preview, or keep the existing Library copy. Collection import does not replace held files.");
        var filed = await context.VideoFiles
            .AsNoTracking()
            .Where(row => row.LibraryEntryVideoId == videoId && row.QualityLabel == quality)
            .OrderBy(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (filed is null || !File.Exists(filed.FiledPath))
        {
            return Changed("The filed Video File is no longer present; nothing was replaced.");
        }

        var entryDirectory = Path.GetDirectoryName(filed.FiledPath)!;
        var name = EntryPath.At(entryDirectory, Path.GetExtension(arrival.SourcePath));
        var labelled = Path.GetFileNameWithoutExtension(filed.FiledPath)
            .EndsWith($" - [{quality}]", StringComparison.Ordinal);
        var intended = Path.Combine(
            entryDirectory,
            labelled ? name.VideoFileNameFor(quality) : name.VideoFileName);
        if (!string.Equals(intended, filed.FiledPath, StringComparison.Ordinal)
            && File.Exists(intended))
        {
            return new ReviewDecisionVerdict(
                ReviewDecisionOutcome.CannotAct,
                "The replacement path is occupied by different content; nothing was replaced.");
        }

        // Durable permission. The serial file lane performs and resumes the
        // copy, so a browser request never owns an hour-long filesystem act.
        arrival.State = ArrivingFileState.Filing;
        arrival.IntendedPath = intended;
        await context.SaveChangesAsync(cancellationToken);
        return new ReviewDecisionVerdict(
            ReviewDecisionOutcome.QueuedForReplacement,
            "Replacement was confirmed and queued in the serial File lane.");
    }

    private Task<ArrivingFileRow?> OpenAsync(
        Guid id,
        ArrivingFileReason reason,
        CancellationToken cancellationToken) =>
        context.ArrivingFiles
            .AsTracking()
            .SingleOrDefaultAsync(row => row.Id == id && row.Reason == reason, cancellationToken);

    private static ReviewDecisionVerdict Changed(string? detail = null) => new(
        ReviewDecisionOutcome.SelectionChanged,
        detail ?? "The Review Queue entry changed; nothing was changed.");
}

public enum ReviewDecisionOutcome
{
    SelectionChanged,
    CannotAct,
    VideoNotFound,
    QueuedForFiling,
    QueuedForReplacement,
}

public sealed record ReviewDecisionVerdict(ReviewDecisionOutcome Outcome, string Detail);

/// <summary>One file and the Video a person saw proposed for it.</summary>
public sealed record ReviewProposal(Guid ArrivingFileId, Guid VideoId);

/// <summary>One file that was not confirmed, and why. No name where the entry is gone.</summary>
public sealed record ReviewConfirmRefusal(Guid ArrivingFileId, string? FileName, string Detail);

public sealed record ReviewConfirmVerdict(int Confirmed, IReadOnlyList<ReviewConfirmRefusal> Refused);
