using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Core.Sync;
using Prdb.Fab.Infrastructure.Connections;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Sdk.Generated.Models;
using Prdb.Sdk.Generated.Videos;

namespace Prdb.Fab.Infrastructure.Sync;

public sealed class ActorVideoLoadRoutine(
    FabDbContext context, PrdbGateway prdb, VideoDetails details, IRoutineStore routines, TimeProvider time)
    : CatalogueFillRoutine(context, prdb, details, routines, time, CatalogueOwner.Actor)
{
    public const string RoutineName = "prdb.actor-videos";
    public override string Name => RoutineName;
}

public sealed class SiteVideoLoadRoutine(
    FabDbContext context, PrdbGateway prdb, VideoDetails details, IRoutineStore routines, TimeProvider time)
    : CatalogueFillRoutine(context, prdb, details, routines, time, CatalogueOwner.Site)
{
    public const string RoutineName = "prdb.site-videos";
    public override string Name => RoutineName;
}

/// <summary>One governed page per turn. Only full Video documents supply Site and Actor credits.</summary>
public abstract class CatalogueFillRoutine(
    FabDbContext context, PrdbGateway prdb, VideoDetails details, IRoutineStore routines, TimeProvider time,
    CatalogueOwner owner) : IRoutine, ITargetedRoutine, IOneShot
{
    private const int PageSize = 100;
    private const int LastPage = CatalogueFills.Limit / PageSize;

    public abstract string Name { get; }
    public Lane Lane => Lane.Bulk;
    public TimeSpan Cadence => TimeSpan.FromSeconds(30);

    private IQueryable<Guid> Pending => owner == CatalogueOwner.Site
        ? context.SiteVideoLoadStates.Where(row => row.CompletedAt == null).Select(row => row.Site!.PrdbId)
        : context.ActorVideoLoadStates.Where(row => row.CompletedAt == null).Select(row => row.Actor!.PrdbId);

    public async Task<IReadOnlyList<string>> TargetsAsync(CancellationToken cancellationToken) =>
        (await Pending.ToListAsync(cancellationToken)).Select(id => id.ToString("D")).ToList();

    public Task<bool> StartsAsync(CancellationToken cancellationToken) => Pending.AnyAsync(cancellationToken);

    public async Task<RunResult> RunAsync(string? target, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(target, out var prdbId)) return RunResult.NothingToDo;
        CatalogueFillStateRow? state = owner == CatalogueOwner.Site
            ? await context.SiteVideoLoadStates.AsTracking()
                .SingleOrDefaultAsync(row => row.Site!.PrdbId == prdbId, cancellationToken)
            : await context.ActorVideoLoadStates.AsTracking()
                .SingleOrDefaultAsync(row => row.Actor!.PrdbId == prdbId, cancellationToken);
        if (state is null || state.CompletedAt is not null)
        {
            await routines.RetireAsync(Name, target, cancellationToken);
            return RunResult.NothingToDo;
        }

        var apiKey = await context.Installation.Select(row => row.PrdbApiKey).SingleAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(apiKey)) return RunResult.NothingToDo;
        var answer = await prdb.AskAsync(
            apiKey, PrdbWork.WhatsNew,
            (client, token) => client.Videos.GetAsync(request =>
            {
                if (owner == CatalogueOwner.Site) request.QueryParameters.SiteId = prdbId;
                else request.QueryParameters.ActorId = prdbId;
                request.QueryParameters.SortBy = GetSortByQueryParameterType.ReleaseDate;
                request.QueryParameters.SortDirection = GetSortDirectionQueryParameterType.Desc;
                request.QueryParameters.Page = state.ResumePage;
                request.QueryParameters.PageSize = PageSize;
            }, token), cancellationToken);

        var items = answer?.Items ?? throw new InvalidDataException("The Catalogue Fill response was missing its Videos.");
        var ids = items.Take(PageSize).Where(v => v.Id.HasValue).Select(v => v.Id!.Value).Distinct().ToList();
        var written = 0;
        foreach (var batch in ids.Chunk(50))
        {
            var documents = await prdb.AskAsync(
                apiKey, PrdbWork.WhatsNew,
                (client, token) => client.Videos.Batch.PostAsync(
                    new GetVideosByIdsRequest { Ids = [.. batch.Select(id => (Guid?)id)] },
                    cancellationToken: token),
                cancellationToken);
            foreach (var video in documents ?? [])
            {
                if (video.Id is not { } id || !batch.Contains(id)) continue;
                await details.WriteAsync(video, cancellationToken);
                written++;
            }
        }

        // Only the bounded result and its progress commit together. Detail
        // writes are idempotent if a later batch has to wait for the Governor.
        await PinAsync(state, ids, cancellationToken);
        state.VideosSeen += ids.Count;
        var completed = items.Count < PageSize || state.ResumePage >= LastPage;
        if (completed) state.CompletedAt = time.GetUtcNow();
        else state.ResumePage++;
        await context.SaveChangesAsync(cancellationToken);

        if (completed) await routines.RetireAsync(Name, target, cancellationToken);
        return RunResult.Discovered(ids.Count, written, completed ? Cadence : TimeSpan.Zero);
    }

    private async Task PinAsync(CatalogueFillStateRow state, List<Guid> ids, CancellationToken token)
    {
        var videos = context.CatalogueVideos.Where(video => ids.Contains(video.PrdbId));
        if (state is SiteVideoLoadStateRow site)
        {
            var fresh = await videos.Where(v => v.SiteId == site.SiteId &&
                    !context.SiteVideoLoadVideos.Any(pin => pin.SiteId == site.SiteId && pin.VideoId == v.Id))
                .Select(v => v.Id).ToListAsync(token);
            context.SiteVideoLoadVideos.AddRange(fresh.Select(id => new SiteVideoLoadVideoRow
            {
                SiteId = site.SiteId, VideoId = id, LoadedAt = state.RequestedAt,
            }));
        }
        else if (state is ActorVideoLoadStateRow actor)
        {
            var fresh = await videos.Where(v =>
                    !context.ActorVideoLoadVideos.Any(pin => pin.ActorId == actor.ActorId && pin.VideoId == v.Id))
                .Select(v => v.Id).ToListAsync(token);
            context.ActorVideoLoadVideos.AddRange(fresh.Select(id => new ActorVideoLoadVideoRow
            {
                ActorId = actor.ActorId, VideoId = id, LoadedAt = state.RequestedAt,
            }));
        }
    }
}
