using Prdb.Fab.Core.Filing;
using Prdb.Fab.Core.Automation;
using Prdb.Fab.Infrastructure.Filing;

using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http.HttpResults;

using Prdb.Fab.Infrastructure.Persistence;

namespace Prdb.Fab.Host.Filing;

public static class FilingEndpoints
{
    public static void MapFiling(this IEndpointRouteBuilder routes)
    {
        var collection = routes.MapGroup("/api/collection").WithTags("Filing");
        collection.MapGet("/undo", async (CollectionUndo undo, CancellationToken cancellationToken, int page = 1) =>
            TypedResults.Ok(await undo.ReadAsync(page, cancellationToken)));
        collection.MapPost("/undo", async (CollectionUndoRequest request, CollectionUndo undo, CancellationToken cancellationToken) =>
            TypedResults.Ok(await undo.RequestAsync(request.Revision, request.Evidence, request.Ids, request.All, cancellationToken)));
        collection.MapPost("/undo/resume", async (CollectionUndoResumeRequest request, CollectionUndo undo, CancellationToken cancellationToken) =>
            TypedResults.Ok(await undo.ResumeAsync(request.ConfirmRestoredReturns, cancellationToken)));
        collection.MapGet("/", async (CollectionPreview preview, CancellationToken cancellationToken, int page = 1) =>
            TypedResults.Ok(await preview.ReadAsync(page, cancellationToken)));
        collection.MapPost("/retry", (CollectionPreparation preparation, CancellationToken cancellationToken) => preparation.RetryAsync(cancellationToken));
        collection.MapPost("/start", async (CollectionStartRequest request, CollectionPreparation preparation, CancellationToken cancellationToken) =>
            TypedResults.Ok(await preparation.StartAsync(request.Directories, cancellationToken)));
        collection.MapPost("/approve", async (CollectionApprovalRequest request, CollectionPreview preview, CancellationToken cancellationToken) =>
            TypedResults.Ok(await preview.ApproveAsync(request.Revision, request.MoveIds, request.LeaveIds,
                request.AllReady, request.LeaveUnresolved, cancellationToken)));

        var group = routes.MapGroup("/api/settings/identification").WithTags("Filing");

        group.MapGet("/", async (
            IdentificationSettings settings,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await settings.ReadAsync(cancellationToken)));

        group.MapPost("/", async (
            IdentificationSettingsRequest request,
            IdentificationSettings settings,
            CancellationToken cancellationToken) =>
        {
            var reconsidered = await settings.SaveAsync(
                request.BeforeDownload,
                request.AfterDownload,
                cancellationToken);
            return TypedResults.Ok(new IdentificationSettingsVerdict(
                request.BeforeDownload,
                request.AfterDownload,
                reconsidered.ArrivingFilesReconsidered,
                reconsidered.ReleasesReconsidered));
        });

        var library = routes.MapGroup("/api/settings/library").WithTags("Filing");
        library.MapGet("/", async (
            LibrarySettings settings,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await settings.ReadAsync(cancellationToken)));
        library.MapPost("/", async (
            LibrarySettingsRequest request,
            LibrarySettings settings,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await settings.SaveAsync(request.DeleteLeftovers, cancellationToken)));

        var review = routes.MapGroup("/api/review-queue").WithTags("Filing");
        review.MapGet("/", async (
            ReviewQueue queue,
            CancellationToken cancellationToken,
            ReviewQueueGroup? group = null,
            Guid? download = null,
            int page = 1,
            Guid? file = null) =>
            TypedResults.Ok(await queue.ReadAsync(group, download, page, cancellationToken, file)));
        review.MapGet("/count", async (
            FabDbContext context,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(new ReviewQueueCount(
                await context.ReviewWaiting().CountAsync(cancellationToken))));
        review.MapGet("/videos", async (
            ReviewVideoSearch searcher,
            CancellationToken cancellationToken,
            string? search = null,
            Guid? site = null,
            int page = 1) =>
            TypedResults.Ok(await searcher.SearchAsync(search, site, page, cancellationToken)));
        review.MapGet("/{arrivingFileId:guid}/contact-sheet", ReadReviewContactSheetAsync)
            .Produces<byte[]>(StatusCodes.Status200OK, "image/jpeg");
        review.MapPost("/delete/preview", async (
            ReviewSelectionRequest request,
            ReviewQueue queue,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await queue.PreviewAsync(request.ArrivingFileIds, cancellationToken)));
        review.MapPost("/delete", async (
            ReviewSelectionRequest request,
            ReviewQueue queue,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await queue.DeleteAsync(request.ArrivingFileIds, cancellationToken)));
        review.MapPost("/dismiss", async (
            ReviewSelectionRequest request,
            ReviewQueue queue,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await queue.DismissAsync(request.ArrivingFileIds, cancellationToken)));
        review.MapPost("/confirm", async (
            ReviewConfirmRequest request,
            ReviewDecisions decisions,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await decisions.ConfirmAsync(request.Proposals, cancellationToken)));
        review.MapPost("/{arrivingFileId:guid}/file-as", async (
            Guid arrivingFileId,
            FileAsRequest request,
            ReviewDecisions decisions,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await decisions.FileAsAsync(arrivingFileId, request.VideoId, cancellationToken)));
        review.MapPost("/{arrivingFileId:guid}/replace", async (
            Guid arrivingFileId,
            ReviewDecisions decisions,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await decisions.ReplaceAsync(arrivingFileId, cancellationToken)));
        review.MapPost("/{arrivingFileId:guid}/file-as-only-copy", async (
            Guid arrivingFileId,
            ReviewDecisions decisions,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await decisions.FileAsOnlyCopyAsync(arrivingFileId, cancellationToken)));

        var libraryEntries = routes.MapGroup("/api/library").WithTags("Filing");
        libraryEntries.MapGet("/", async (
            LibraryBrowse browse,
            CancellationToken cancellationToken,
            string? search = null,
            Guid? site = null,
            Guid? actor = null,
            string? quality = null,
            int page = 1,
            LibraryEntrySort sort = LibraryEntrySort.FiledAtDescending,
            bool? confirmed = null,
            bool inProgress = false) =>
            TypedResults.Ok(await browse.ReadAsync(
                search, site, actor, quality, page, sort, confirmed, cancellationToken, inProgress)));
        libraryEntries.MapGet("/verification", async (LibraryVerificationRequests requests, CancellationToken cancellationToken) =>
            TypedResults.Ok(await requests.ReadAsync(cancellationToken)));
        libraryEntries.MapPost("/verification", async (LibraryVerificationRequest request, LibraryVerificationRequests requests, CancellationToken cancellationToken) =>
            TypedResults.Ok(await requests.RequestAsync(request.OnlyUnconfirmed, cancellationToken)));
        libraryEntries.MapGet("/{videoId:guid}", ReadLibraryEntryAsync);
        libraryEntries.MapPost("/{videoId:guid}/delete/preview", PreviewLibraryEntryDeleteAsync);
        libraryEntries.MapPost("/{videoId:guid}/delete", DeleteLibraryEntryAsync);

        routes.MapGet("/api/operation-log", async (
            OperationLogBrowse log,
            CancellationToken cancellationToken,
            string? act = null,
            string? search = null,
            int page = 1) =>
            TypedResults.Ok(await log.ReadAsync(act, search, null, page, cancellationToken)))
            .WithTags("Filing");
    }

    private static async Task<Results<Ok<LibraryEntry>, NotFound>> ReadLibraryEntryAsync(
        Guid videoId,
        LibraryBrowse browse,
        CancellationToken cancellationToken)
    {
        var entry = await browse.EntryAsync(videoId, cancellationToken);
        return entry is null ? TypedResults.NotFound() : TypedResults.Ok(entry);
    }

    private static async Task<Results<FileContentHttpResult, NotFound>> ReadReviewContactSheetAsync(
        Guid arrivingFileId,
        ReviewFileContactSheet contactSheet,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        var bytes = await contactSheet.ReadAsync(arrivingFileId, cancellationToken);
        if (bytes is null)
        {
            return TypedResults.NotFound();
        }

        http.Response.Headers.CacheControl = "private, max-age=300";
        return TypedResults.Bytes(bytes, "image/jpeg");
    }

    private static async Task<Results<Ok<LibraryEntryDeletePreview>, NotFound>> PreviewLibraryEntryDeleteAsync(
        Guid videoId,
        LibraryEntryDeletion deletion,
        CancellationToken cancellationToken)
    {
        var preview = await deletion.PreviewAsync(videoId, cancellationToken);
        return preview is null ? TypedResults.NotFound() : TypedResults.Ok(preview);
    }

    private static async Task<Results<Ok<LibraryEntryDeleteVerdict>, NotFound>> DeleteLibraryEntryAsync(
        Guid videoId,
        LibraryEntryDeleteRequest request,
        LibraryEntryDeletion deletion,
        CancellationToken cancellationToken)
    {
        var verdict = await deletion.DeleteAsync(videoId, request.VideoFileIds, cancellationToken);
        return verdict is null ? TypedResults.NotFound() : TypedResults.Ok(verdict);
    }
}

public sealed record IdentificationSettingsRequest(
    BeforeDownloadGateChoice BeforeDownload,
    AfterDownloadGateChoice AfterDownload);

public sealed record IdentificationSettingsVerdict(
    BeforeDownloadGateChoice BeforeDownload,
    AfterDownloadGateChoice AfterDownload,
    int ArrivingFilesReconsidered,
    int ReleasesReconsidered);

public sealed record LibrarySettingsRequest(bool DeleteLeftovers);
public sealed record LibraryEntryDeleteRequest(IReadOnlyList<Guid> VideoFileIds);
public sealed record ReviewSelectionRequest(IReadOnlyList<Guid> ArrivingFileIds);
public sealed record ReviewConfirmRequest(IReadOnlyList<ReviewProposal> Proposals);
public sealed record FileAsRequest(Guid VideoId);
public sealed record ReviewQueueCount(int Open);

public sealed record CollectionStartRequest(IReadOnlyList<string> Directories);
public sealed record CollectionApprovalRequest(long Revision, IReadOnlyList<Guid> MoveIds,
    IReadOnlyList<Guid> LeaveIds, bool AllReady, bool LeaveUnresolved);

public sealed record LibraryVerificationRequest(bool OnlyUnconfirmed);

public sealed record CollectionUndoRequest(long Revision, string Evidence, IReadOnlyList<Guid> Ids, bool All);
public sealed record CollectionUndoResumeRequest(bool ConfirmRestoredReturns);
