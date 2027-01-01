using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Infrastructure.Persistence;

namespace Prdb.Fab.Infrastructure.Sync;

public enum CatalogueOwner { Site, Actor }

/// <summary>Only an explicit request starts or replaces a bounded Catalogue Fill.</summary>
public sealed class CatalogueFills(FabDbContext context, TimeProvider time)
{
    public const int Limit = 500;

    public async Task<CatalogueFillStart> StartAsync(
        CatalogueOwner owner, Guid prdbId, CancellationToken cancellationToken)
    {
        // Keep the old pins until the new request and its Routine can commit.
        // Two clicks racing for the same target must see a single active fill.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var site = owner == CatalogueOwner.Site;
        var id = site
            ? await context.CatalogueSites.Where(row => row.PrdbId == prdbId)
                .Select(row => (long?)row.Id).SingleOrDefaultAsync(cancellationToken)
            : await context.CatalogueActors.Where(row => row.PrdbId == prdbId)
                .Select(row => (long?)row.Id).SingleOrDefaultAsync(cancellationToken);
        if (!id.HasValue) return new(CatalogueFillOutcome.NotFound, null);

        CatalogueFillStateRow? state = site
            ? await context.SiteVideoLoadStates.AsTracking().SingleOrDefaultAsync(row => row.SiteId == id, cancellationToken)
            : await context.ActorVideoLoadStates.AsTracking().SingleOrDefaultAsync(row => row.ActorId == id, cancellationToken);
        if (state is { CompletedAt: null })
            return new(CatalogueFillOutcome.AlreadyRunning, View(state));

        var now = time.GetUtcNow();
        if (state is null)
        {
            state = site ? new SiteVideoLoadStateRow { SiteId = id.Value } : new ActorVideoLoadStateRow { ActorId = id.Value };
            context.Add(state);
        }
        else if (site)
        {
            await context.SiteVideoLoadVideos.Where(row => row.SiteId == id).ExecuteDeleteAsync(cancellationToken);
        }
        else
        {
            await context.ActorVideoLoadVideos.Where(row => row.ActorId == id).ExecuteDeleteAsync(cancellationToken);
        }

        state.ResumePage = 1;
        state.VideosSeen = 0;
        state.RequestedAt = now;
        state.CompletedAt = null;

        var target = prdbId.ToString("D");
        var name = site ? SiteVideoLoadRoutine.RoutineName : ActorVideoLoadRoutine.RoutineName;
        var routine = await context.Routines.AsTracking()
            .SingleOrDefaultAsync(row => row.Name == name && row.Target == target, cancellationToken);
        if (routine is null)
            context.Routines.Add(new RoutineRow { Name = name, Target = target, Lane = Lane.Bulk, DueAt = now });
        else
            routine.DueAt = now;

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(CatalogueFillOutcome.Started, View(state));
    }

    internal static CatalogueFillView View(CatalogueFillStateRow state) =>
        new(state.CompletedAt is null, state.VideosSeen, Limit, state.RequestedAt, state.CompletedAt);
}

public enum CatalogueFillOutcome
{
    Started,
    AlreadyRunning,
    NotFound,
}

public sealed record CatalogueFillStart(CatalogueFillOutcome Outcome, CatalogueFillView? Load);

public sealed record CatalogueFillView(
    bool Active,
    int VideosSeen,
    int Limit,
    DateTimeOffset RequestedAt,
    DateTimeOffset? CompletedAt);
