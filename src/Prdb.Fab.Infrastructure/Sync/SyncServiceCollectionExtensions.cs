using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Prdb.Fab.Core.Scheduling;
using Prdb.Fab.Infrastructure.Filing;

namespace Prdb.Fab.Infrastructure.Sync;

public static class SyncServiceCollectionExtensions
{
    /// <summary>
    /// The five change feeds, What's New and the Recent Window, the site list,
    /// repair, the remaining Actor bootstrap, and what
    /// they share — including ADR 0033's pinning, which is a query the repair
    /// pass and eviction both ask rather than a column either of them writes.
    /// </summary>
    /// <remarks>
    /// Registered apart from <c>AddFabScheduling</c> rather than inside it,
    /// because that method is the schedule — the row store, the registrar, the
    /// runner — and this is a feature that has routines. Every routine here is
    /// found by its name like any other, which is what ADR 0038 asked of a row
    /// that binds to code.
    /// </remarks>
    public static IServiceCollection AddFabSync(this IServiceCollection services)
    {
        services.AddScoped<FeedCursors>();
        services.AddScoped<RecentWindowState>();
        services.TryAddScoped<RecentWindowCoverage>();
        services.TryAddScoped<CatalogueRows>();

        // ADR 0033's pinning, as the query it is. Each owner contributes one
        // clause, which is what keeps adding a source from being a rewrite.
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ICataloguePin, WantedVideoPin>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ICataloguePin, ActorCatalogueFillVideoPin>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ICataloguePin, SiteCatalogueFillVideoPin>());
        services.TryAddScoped<CataloguePins>();
        services.AddScoped<CatalogueEviction>();

        // ADR 0030's cache: the files, the fetch that fills them and the sweep
        // that bounds them. The display path takes ArtworkCache directly, which
        // is the half of the cache no routine turns.
        services.TryAddScoped<ArtworkStore>();
        services.AddScoped<ArtworkCache>();
        services.AddScoped<ActorArtworkCache>();
        services.AddScoped<ArtworkEviction>();

        // What the browse surfaces read. Registered here because what it reads
        // is what the routines above write, and there is nothing else to it —
        // it holds no state and reaches nothing.
        services.AddScoped<CatalogueBrowse>();
        services.AddScoped<CatalogueSync>();
        services.AddScoped<AccountPreferences>();
        services.AddScoped<IgnoredSites>();
        services.AddScoped<IgnoredSiteFeed>();
        services.AddScoped<ActorDetails>();
        services.AddScoped<CatalogueFills>();
        services.AddScoped<PreviewPictures>();

        // ADR 0061's second population: who is interested, what is held, and
        // the two writers of it.
        services.TryAddScoped<UserPreviews>();
        services.TryAddScoped<UserPreviewWrites>();

        // ADR 0061's asset cache: the pairs on disk, the fetch that validates
        // them, and the sweep that bounds them. The display path takes
        // PreviewAssetCache directly.
        services.TryAddScoped<PreviewAssetStore>();
        services.AddScoped<PreviewAssetCache>();
        services.AddScoped<PreviewAssetEviction>();

        // ADR 0064's other direction: what this installation owes prdb, the
        // bytes it generates, and the decode that makes them. The process is
        // behind an interface so that a test can say what ffmpeg produced
        // without one being installed.
        services.TryAddScoped<PreviewPublications>();
        services.TryAddScoped<PublicationStore>();
        services.TryAddScoped<ISpriteSheetProcess, FfmpegSpriteSheetProcess>();

        // The explicit request for the existing Library, and the page that
        // makes the whole channel readable without the run log.
        services.TryAddScoped<PreviewBackfill>();
        services.TryAddScoped<PublicationProgress>();

        services.AddScoped<SiteFeed>();
        Routine<PrdbAccountRoutine>(services);
        Routine<SiteFeedRoutine>(services);
        services.AddScoped<ActorFeed>();
        services.AddScoped<UserPreviewFeed>();
        services.AddScoped<VideoImageFeed>();
        services.AddScoped<WantedVideoFeed>();
        services.AddScoped<FavouriteSiteFeed>();
        services.AddScoped<FavouriteActorFeed>();

        // Discovery beside the change feed, and the write every route into
        // the catalogue goes through.
        services.TryAddScoped<VideoDetails>();
        services.AddScoped<CatalogueAvailability>();
        services.AddScoped<VideoChangeCoverage>();
        services.AddSingleton<VideoSyncGate>();
        services.AddScoped<VideoFeed>();
        Routine<VideoFeedRoutine>(services);
        services.AddScoped<WhatsNew>();

        // The concrete type as well as the interface, so that a routine can be
        // asked for by name in a test without going through the whole set. The
        // schedule only ever sees IRoutine.
        Routine<ActorFeedRoutine>(services);
        Routine<ActorDrainRoutine>(services);
        Routine<ActorProfileRoutine>(services);
        Routine<ActorVideoLoadRoutine>(services);
        Routine<SiteVideoLoadRoutine>(services);
        Routine<PreviewPictureRoutine>(services);
        Routine<PreviewUserPreviewRoutine>(services);
        Routine<LibraryUserPreviewRoutine>(services);
        Routine<UserPreviewFeedRoutine>(services);
        Routine<VideoImageFeedRoutine>(services);
        Routine<IgnoredSiteFeedRoutine>(services);
        Routine<WantedVideoFeedRoutine>(services);
        Routine<FavouriteSiteFeedRoutine>(services);
        Routine<FavouriteActorFeedRoutine>(services);
        Routine<WhatsNewRoutine>(services);
        Routine<RecentCatalogueRoutine>(services);
        Routine<SiteListRoutine>(services);
        Routine<CatalogueRepairRoutine>(services);
        Routine<ArtworkRoutine>(services);
        Routine<PreviewGenerationRoutine>(services);
        Routine<PreviewUploadRoutine>(services);
        Routine<AccountPreferenceRoutine>(services);

        return services;
    }

    public static async Task PrepareFabRecentWindowAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<RecentWindowState>()
            .EnsureFoundationAsync(cancellationToken);
    }

    private static void Routine<TRoutine>(IServiceCollection services)
        where TRoutine : class, IRoutine
    {
        services.AddScoped<TRoutine>();
        services.AddScoped<IRoutine>(provider => provider.GetRequiredService<TRoutine>());
    }
}
