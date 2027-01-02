using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core;
using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Catalogue;
using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Sync;
using Prdb.Fab.Infrastructure.Acquisition;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.ReleaseDiscovery;

namespace Prdb.Fab.Infrastructure.Sync;

/// <summary>
/// What the browse surfaces read. ADR 0012 makes five of them artwork grids,
/// and this is the first.
/// </summary>
/// <remarks>
/// <para>
/// <strong>It reads the catalogue and nothing else.</strong> ADR 0027 has the
/// library grid never read the library; the counterpart here is that a browse
/// grid never reads prdb. The catalogue is what the sync routines keep current,
/// and a page of it is a query — so refreshing a grid costs no request, spends
/// no budget, and works with the network unplugged (ADR 0018).
/// </para>
/// <para>
/// <strong>No artwork is on the card.</strong> The grid asks
/// <c>/api/artwork/{videoId}</c> for a picture, which ADR 0030 answers from the
/// cache or fetches on sight — so nothing here has to know whether the bytes
/// are there, and a video whose image is missing costs this query nothing.
/// </para>
/// </remarks>
public sealed partial class CatalogueBrowse(
    FabDbContext context,
    FeedCursors cursors,
    UserPreviews userPreviews,
    ReleaseRankings rankings,
    DownloadProgress progress,
    TimeProvider time)
{
    /// <summary>
    /// How many videos a page of a grid holds.
    /// </summary>
    /// <remarks>
    /// Twenty-four, which divides by two, three, four and six — so every column
    /// count the grid falls into at a plausible window width ends on a full row
    /// rather than a ragged one, without making a one-column mobile page too long.
    /// </remarks>
    public const int APage = 24;

    /// <summary>
    /// One page of What's New: the catalogue newest first, as prdb created it.
    /// </summary>
    /// <param name="page">
    /// Counted from one, because it is in the address bar (ADR 0036) and a
    /// person reads it there.
    /// </param>
    public async Task<WhatsNewPage> WhatsNewAsync(int page, CancellationToken cancellationToken)
    {
        var wanted = Paging.Wanted(page);
        var offered = Offered(context.CatalogueVideos);

        var total = await offered.CountAsync(cancellationToken);

        var videos = await offered
            // The order prdb publishes in, with the id breaking the tie so that
            // two requests for one page cannot answer with the same video in two
            // places (ADR 0036: a page has to be linkable, and a page whose
            // order is unstable is not).
            .OrderByDescending(row => row.CreatedAtUtc)
            .ThenByDescending(row => row.Id)
            .Skip(Paging.Skip(wanted, APage))
            .Take(APage)
            .Select(row => new VideoCard(
                row.Id,
                row.PrdbId,
                row.Title,
                row.Site == null ? null : row.Site.Title,
                row.Site == null ? null : row.Site.PrdbId,
                row.ReleaseDate))
            .ToListAsync(cancellationToken);

        var observed = await context.Installation
            .Select(row => new { row.WhatsNewObservedAt, row.WhatsNewObservedVideoId })
            .SingleAsync(cancellationToken);
        var newCount = observed.WhatsNewObservedAt is null
            ? total
            : await NewSinceAsync(observed.WhatsNewObservedAt.Value, observed.WhatsNewObservedVideoId, cancellationToken);
        var checkpoint = page == 1
            ? videos.FirstOrDefault()
            : null;

        return new WhatsNewPage(
            await WithAvailabilityAsync(videos, cancellationToken),
            wanted,
            APage,
            total,
            newCount,
            checkpoint?.Id,
            checkpoint is null
                ? null
                : await context.CatalogueVideos
                    .Where(row => row.Id == checkpoint.Id)
                    .Select(row => (DateTimeOffset?)row.CreatedAtUtc)
                    .SingleAsync(cancellationToken));
    }

    /// <summary>
    /// How much the catalogue gained since What's New was last read whole, for
    /// the views of it that are filtered or ordered differently.
    /// </summary>
    /// <remarks>
    /// Those views leave Videos out, so reading one is not having seen what is
    /// new and must not move the checkpoint. They say the number and lead to
    /// the view that does. An installation that never opened that view has no
    /// checkpoint to count from: it is told so, along with the newest Video, so
    /// that counting can start from here rather than report the whole
    /// catalogue as news.
    /// </remarks>
    public async Task<WhatsNewArrivals> WhatsNewArrivalsAsync(CancellationToken cancellationToken)
    {
        var observed = await context.Installation
            .Select(row => new { row.WhatsNewObservedAt, row.WhatsNewObservedVideoId })
            .SingleAsync(cancellationToken);
        if (observed.WhatsNewObservedAt is not null)
        {
            return new(
                await NewSinceAsync(observed.WhatsNewObservedAt.Value, observed.WhatsNewObservedVideoId, cancellationToken),
                Started: true);
        }

        var newest = await Offered(context.CatalogueVideos)
            .OrderByDescending(row => row.CreatedAtUtc)
            .ThenByDescending(row => row.Id)
            .Select(row => new { row.Id, row.CreatedAtUtc })
            .FirstOrDefaultAsync(cancellationToken);

        return new(0, Started: false, newest?.Id, newest?.CreatedAtUtc);
    }

    private Task<int> NewSinceAsync(DateTimeOffset at, long? videoId, CancellationToken cancellationToken) =>
        Offered(context.CatalogueVideos).CountAsync(
            row => row.CreatedAtUtc > at || (row.CreatedAtUtc == at && row.Id > videoId),
            cancellationToken);

    /// <summary>
    /// The Videos a list that spans Sites offers: all of them but those of an
    /// Ignored Site, which prdb hides from the account in the same way (ADR 0070).
    /// </summary>
    /// <remarks>
    /// What the installation already has to do with stays. Ignoring a Site is
    /// about what a person wants to be shown next, and a file in the Library or
    /// a Download on its way is not a suggestion.
    /// </remarks>
    private IQueryable<CatalogueVideoRow> Offered(IQueryable<CatalogueVideoRow> query)
    {
        var ignored = IgnoredSites.LocalIds(context);

        return query.Where(video => video.SiteId == null
            || !ignored.Contains(video.SiteId.Value)
            || context.VideoFiles.Any(file => file.LibraryEntryVideoId == video.PrdbId)
            || ActiveDownloads.ForCards(context).Any(download => download.VideoId == video.PrdbId));
    }

    public async Task ObserveWhatsNewAsync(
        long videoId,
        DateTimeOffset createdAt,
        CancellationToken cancellationToken)
    {
        var exists = await context.CatalogueVideos.AnyAsync(
            row => row.Id == videoId && row.CreatedAtUtc == createdAt,
            cancellationToken);
        if (!exists) return;

        var installation = await context.Installation.AsTracking().SingleAsync(cancellationToken);
        if (installation.WhatsNewObservedAt is null
            || createdAt > installation.WhatsNewObservedAt
            || (createdAt == installation.WhatsNewObservedAt
                && videoId > installation.WhatsNewObservedVideoId))
        {
            installation.WhatsNewObservedAt = createdAt;
            installation.WhatsNewObservedVideoId = videoId;
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// One page of the wanted list: what the user has marked in prdb, most
    /// recently wanted first.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Projected from the connected account, including ADR 0048's durable
    /// pending state while a manual acquisition converges its prdb write.
    /// </para>
    /// <para>
    /// <strong>It reads the catalogue, not the feed's payload.</strong> ADR 0013
    /// observes that the feed carries enough to draw a card without a catalogue
    /// row; ADR 0033 then stores a wanted video as (video, since when) and makes
    /// it a pinning source. Read together, the payload is what <em>fills</em> a
    /// catalogue row that does not exist yet — which <see cref="WantedVideoFeed"/>
    /// already does — and the surface reads the row like every other surface.
    /// That keeps one card with one source, and it is what puts a wanted video
    /// under the repair pass and the artwork routine.
    /// </para>
    /// </remarks>
    public async Task<WantedList> WantedAsync(
        int page,
        CancellationToken cancellationToken,
        string? search = null,
        CatalogueVideoFilter filter = CatalogueVideoFilter.All,
        WantedVideoSort sort = WantedVideoSort.WantedDescending)
    {
        var wanted = Paging.Wanted(page);

        var rows = context.WantedVideos.AsNoTracking();
        if (filter != CatalogueVideoFilter.All)
        {
            var chosen = await FilteredAsync(context.CatalogueVideos.AsNoTracking(), filter, cancellationToken);
            rows = rows.Where(row => chosen.Any(video => video.Id == row.VideoId));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            rows = rows.Where(row => EF.Functions.Like(
                row.Video!.Title, SearchPattern.Containing(search), SearchPattern.Escape));
        }

        var total = await rows.CountAsync(cancellationToken);

        var videos = await Ordered(rows, sort)
            .Skip(Paging.Skip(wanted, APage))
            .Take(APage)
            .Select(row => new VideoCard(
                row.Video!.Id,
                row.Video.PrdbId,
                row.Video.Title,
                row.Video.Site == null ? null : row.Video.Site.Title,
                row.Video.Site == null ? null : row.Video.Site.PrdbId,
                row.Video.ReleaseDate))
            .ToListAsync(cancellationToken);

        return new WantedList(
            await WithAvailabilityAsync(videos, cancellationToken),
            wanted,
            APage,
            total,
            await cursors.StartedAsync(Feed.WantedVideos, cancellationToken),
            await RecentWindowIsFillingAsync(cancellationToken));
    }

    /// <summary>Searches and browses locally known Videos without causing a remote read.</summary>
    public async Task<VideoPage> VideosAsync(
        string? search,
        int page,
        CatalogueVideoFilter filter,
        CatalogueVideoSort sort,
        CancellationToken cancellationToken,
        bool favouritesOnly = false,
        CataloguePlatform platform = CataloguePlatform.All)
    {
        var query = OnPlatform(Offered(context.CatalogueVideos.AsNoTracking()), platform);
        if (favouritesOnly)
        {
            // Filter the complete local population before counting and paging.
            // A favourite Site OR a credited favourite Actor includes a Video.
            query = query.Where(video =>
                context.FavouriteSites.Any(favourite => favourite.SiteId == video.SiteId)
                || context.CatalogueVideoActors.Any(credit => credit.VideoId == video.Id
                    && context.FavouriteActors.Any(favourite => favourite.ActorId == credit.ActorId)));
        }
        query = await FilteredAsync(query, filter, cancellationToken);

        return await VideosAsync(query, search, page, sort, cancellationToken);
    }

    /// <summary>
    /// One population of Videos, chosen the way the card describes it: what a
    /// filter returns has to carry the state the filter is named after.
    /// </summary>
    private async Task<IQueryable<CatalogueVideoRow>> FilteredAsync(
        IQueryable<CatalogueVideoRow> query,
        CatalogueVideoFilter filter,
        CancellationToken cancellationToken)
    {
        var readyVideoIds = filter is CatalogueVideoFilter.DownloadReady or CatalogueVideoFilter.NeedsSearch
            ? ReadyVideoIds(await context.Installation
                .Select(row => row.RetryBudget)
                .SingleAsync(cancellationToken))
            : null;

        return filter switch
        {
            CatalogueVideoFilter.All => query,
            CatalogueVideoFilter.Available => Available(query),
            // A held or downloading Video may well have a usable Release left,
            // and its card offers no Download for it.
            CatalogueVideoFilter.DownloadReady => Available(query).Where(row => readyVideoIds!.Contains(row.Id)),
            CatalogueVideoFilter.NeedsSearch => Available(query).Where(row => !readyVideoIds!.Contains(row.Id)),
            CatalogueVideoFilter.Wanted => query.Where(row =>
                context.WantedVideos.Any(wanted => wanted.VideoId == row.Id)),
            CatalogueVideoFilter.Held => query.Where(row =>
                context.VideoFiles.Any(file => file.LibraryEntryVideoId == row.PrdbId)),
            CatalogueVideoFilter.Outstanding => query.Where(row =>
                ActiveDownloads.ForCards(context).Any(download => download.VideoId == row.PrdbId)),
            _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, null),
        };
    }

    /// <summary>Sites kept by the catalogue, the largest first, and searched locally.</summary>
    /// <remarks>
    /// The order is how many catalogue Videos the Site holds, descending, with
    /// the title and then the id as tiebreaks. A grid opened without a search is
    /// asked what is here, and a Site holding two hundred Videos answers that
    /// better than one holding a single Video that happens to start with an A.
    /// </remarks>
    public async Task<SitePage> SitesAsync(
        string? search,
        int page,
        CatalogueScope scope,
        bool heldOnly,
        CancellationToken cancellationToken,
        CatalogueVideoFilter filter = CatalogueVideoFilter.All)
    {
        var wanted = Paging.Wanted(page);
        var query = context.CatalogueSites.AsNoTracking();

        if (scope == CatalogueScope.Favourites)
        {
            query = query.Where(row => context.FavouriteSites.Any(favourite => favourite.SiteId == row.Id));
        }

        if (scope == CatalogueScope.Ignored)
        {
            query = query.Where(row => context.IgnoredSites.Any(ignored =>
                ignored.SitePrdbId == row.PrdbId && ignored.Ignored));
        }

        // Keep old held=true bookmarks working. Apply the same predicate to
        // membership, count and cover as to the Videos behind the card.
        if (heldOnly && filter == CatalogueVideoFilter.All)
        {
            filter = CatalogueVideoFilter.Held;
        }
        var matching = await FilteredAsync(context.CatalogueVideos, filter, cancellationToken);
        if (filter != CatalogueVideoFilter.All)
        {
            query = query.Where(row => matching.Any(video => video.SiteId == row.Id));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(row => EF.Functions.Like(
                row.Title, SearchPattern.Containing(search), SearchPattern.Escape));
        }

        var total = await query.CountAsync(cancellationToken);
        var sites = await query
            .OrderByDescending(row => matching.Count(video => video.SiteId == row.Id))
            .ThenBy(row => row.Title)
            .ThenBy(row => row.Id)
            .Skip(Paging.Skip(wanted, APage))
            .Take(APage)
            .Select(row => new SiteCard(
                row.PrdbId,
                row.Title,
                row.Network,
                matching.Count(video => video.SiteId == row.Id),
                matching.Count(video =>
                    video.SiteId == row.Id
                    && context.VideoFiles.Any(file => file.LibraryEntryVideoId == video.PrdbId)),
                context.FavouriteSites.Any(favourite => favourite.SiteId == row.Id),
                matching
                    .Where(video => video.SiteId == row.Id)
                    .OrderByDescending(video => video.CreatedAtUtc)
                    .ThenBy(video => video.Id)
                    .Select(video => (long?)video.Id)
                    .FirstOrDefault(),
                context.IgnoredSites.Any(ignored => ignored.SitePrdbId == row.PrdbId && ignored.Ignored)))
            .ToListAsync(cancellationToken);

        return new SitePage(sites, wanted, APage, total, scope);
    }

    /// <summary>Actors kept by the catalogue, the most credited first, and searched locally.</summary>
    /// <remarks>
    /// The order is how many catalogue credits the Actor carries, descending,
    /// with the name and then the id as tiebreaks — the same argument as
    /// <see cref="SitesAsync"/>, on the other grid.
    /// </remarks>
    public async Task<ActorPage> ActorsAsync(
        string? search,
        int page,
        CatalogueScope scope,
        CancellationToken cancellationToken,
        CatalogueVideoFilter filter = CatalogueVideoFilter.All)
    {
        var wanted = Paging.Wanted(page);
        var query = context.CatalogueActors.AsNoTracking();

        if (scope == CatalogueScope.Favourites)
        {
            query = query.Where(row => context.FavouriteActors.Any(favourite => favourite.ActorId == row.Id));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(row => EF.Functions.Like(
                row.Name, SearchPattern.Containing(search), SearchPattern.Escape)
                || context.CatalogueActorAliases.Any(alias => alias.ActorId == row.Id
                    && EF.Functions.Like(alias.Name, SearchPattern.Containing(search), SearchPattern.Escape)));
        }

        // The number on the card is the number behind it, which leaves out what
        // the Actor's own page leaves out.
        var offered = await FilteredAsync(Offered(context.CatalogueVideos), filter, cancellationToken);
        var matching = context.CatalogueVideoActors.Where(credit => offered.Any(video => video.Id == credit.VideoId));
        if (filter != CatalogueVideoFilter.All)
        {
            query = query.Where(row => matching.Any(credit => credit.ActorId == row.Id));
        }
        var ranked = filter == CatalogueVideoFilter.All ? context.CatalogueVideoActors : matching;
        var total = await query.CountAsync(cancellationToken);
        var actors = await query
            .OrderByDescending(row => ranked.Count(credit => credit.ActorId == row.Id))
            .ThenBy(row => row.Name)
            .ThenBy(row => row.Id)
            .Skip(Paging.Skip(wanted, APage))
            .Take(APage)
            .Select(row => new ActorCard(
                row.PrdbId,
                row.Name,
                matching.Count(credit => credit.ActorId == row.Id),
                context.FavouriteActors.Any(favourite => favourite.ActorId == row.Id),
                row.ProfileImageUrl != null))
            .ToListAsync(cancellationToken);

        return new ActorPage(actors, wanted, APage, total, scope);
    }

    /// <summary>One Site's Videos, newest releases first unless the person chooses date added.</summary>
    public async Task<SiteVideos?> SiteAsync(
        Guid prdbId,
        string? search,
        int page,
        CancellationToken cancellationToken,
        CatalogueVideoFilter filter = CatalogueVideoFilter.All,
        CataloguePlatform platform = CataloguePlatform.All,
        CatalogueDate date = CatalogueDate.Released,
        CataloguePeriod? period = null)
    {
        var profile = await context.CatalogueSites
            .AsNoTracking()
            .Where(row => row.PrdbId == prdbId)
            .Select(row => new
            {
                Site = row,
                Favourite = context.FavouriteSites.Any(favourite => favourite.SiteId == row.Id),
                Ignored = context.IgnoredSites.Any(ignored => ignored.SitePrdbId == row.PrdbId && ignored.Ignored),
                Load = context.SiteVideoLoadStates.SingleOrDefault(load => load.SiteId == row.Id),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (profile is null) return null;

        var site = new BrowseContext(prdbId, profile.Site.Title, profile.Favourite, profile.Ignored,
            SiteMetadata.Of(profile.Site), profile.Load is null ? null : CatalogueFills.View(profile.Load));
        var videos = context.CatalogueVideos.AsNoTracking().Where(row => row.SiteId == profile.Site.Id);
        return new SiteVideos(site, await ContextVideosAsync(
            videos, false, search, page, filter, platform, date, period, cancellationToken));
    }

    /// <summary>One Actor and the catalogue Videos carrying their credit, newest first.</summary>
    public async Task<ActorVideos?> ActorAsync(
        Guid prdbId,
        string? search,
        int page,
        CancellationToken cancellationToken,
        CatalogueVideoFilter filter = CatalogueVideoFilter.All,
        CataloguePlatform platform = CataloguePlatform.All,
        CatalogueDate date = CatalogueDate.Released,
        CataloguePeriod? period = null)
    {
        var actor = await context.CatalogueActors
            .AsNoTracking()
            .Where(row => row.PrdbId == prdbId)
            .Select(row => new ActorProfile(
                row.PrdbId,
                row.Name,
                context.FavouriteActors.Any(favourite => favourite.ActorId == row.Id),
                row.GenderLabel,
                row.Birthday,
                row.BirthdayTypeLabel,
                row.Deathday,
                row.Birthplace,
                row.HaircolorLabel,
                row.EyecolorLabel,
                row.BreastTypeLabel,
                row.Height,
                row.BraSizeLabel,
                row.WaistSize,
                row.HipSize,
                row.NationalityLabel,
                row.EthnicityLabel,
                row.CareerStart,
                row.CareerEnd,
                row.Tattoos,
                row.Piercings,
                row.CreatedAtUtc,
                row.UpdatedAtUtc,
                context.ActorVideoLoadStates
                    .Where(state => state.ActorId == row.Id)
                    .Select(state => new CatalogueFillView(
                        state.CompletedAt == null,
                        state.VideosSeen,
                        CatalogueFills.Limit,
                        state.RequestedAt,
                        state.CompletedAt))
                    .SingleOrDefault()))
            .SingleOrDefaultAsync(cancellationToken);

        if (actor is null)
        {
            return null;
        }

        var localActorId = await context.CatalogueActors
            .Where(row => row.PrdbId == prdbId)
            .Select(row => row.Id)
            .SingleAsync(cancellationToken);
        var aliases = await context.CatalogueActorAliases
            .Where(row => row.ActorId == localActorId)
            .OrderBy(row => row.Name)
            .Select(row => new ActorAlias(row.Name, row.SitePrdbId))
            .ToListAsync(cancellationToken);
        var bios = await context.CatalogueActorBios
            .Where(row => row.ActorId == localActorId)
            .OrderBy(row => row.Id)
            .Select(row => new ActorBio(row.PrdbId, row.Text))
            .ToListAsync(cancellationToken);
        var links = await context.CatalogueActorLinks
            .Where(row => row.ActorId == localActorId)
            .OrderBy(row => row.ExternalSiteLabel)
            .ThenBy(row => row.Url)
            .Select(row => new ActorLink(row.ExternalSiteLabel, row.Url))
            .ToListAsync(cancellationToken);

        var videos = context.CatalogueVideoActors
            .AsNoTracking()
            .Where(credit => credit.Actor != null && credit.Actor.PrdbId == prdbId)
            .Select(credit => credit.Video!);

        return new ActorVideos(
            actor with { Aliases = aliases, Bios = bios, Links = links },
            await ContextVideosAsync(videos, true, search, page, filter, platform, date, period, cancellationToken));
    }

    /// <summary>
    /// One Video for a Preview: the card, what the card has no room for, and
    /// the identity of every picture prdb publishes for it (ADR 0060).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every row of it is local, so opening a Preview spends no prdb request
    /// and ADR 0018's rule is intact without an argument. The Catalogue already
    /// holds the whole of <c>images[]</c> — ADR 0030 stores every entry as a row
    /// and only <em>chooses</em> one of them to hold bytes for — so what the
    /// gallery is missing is the bytes, which it asks the artwork route for one
    /// at a time.
    /// </para>
    /// <para>
    /// <strong>No image URL leaves this method.</strong> The browser asks the
    /// tool for a picture and never the CDN (ADR 0030), which is what makes the
    /// timeout, the size ceiling and the dead-URL mark enforceable at all.
    /// Sending the URL would turn that rule into a convention.
    /// </para>
    /// </remarks>
    public async Task<VideoPreview?> VideoAsync(Guid prdbId, CancellationToken cancellationToken)
    {
        var video = await context.CatalogueVideos
            .AsNoTracking()
            .Where(row => row.PrdbId == prdbId)
            .Select(row => new
            {
                Card = new VideoCard(
                    row.Id,
                    row.PrdbId,
                    row.Title,
                    row.Site == null ? null : row.Site.Title,
                    row.Site == null ? null : row.Site.PrdbId,
                    row.ReleaseDate),
                row.DurationMs,
                row.DurationSpreadMs,
                row.DurationFileCount,
                row.Description,
                row.StashdbSceneId,
                SiteRow = row.Site,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (video is null)
        {
            return null;
        }

        var cards = await WithAvailabilityAsync([video.Card], cancellationToken);

        var actors = cards[0].Actors ?? [];

        // The order prdb publishes the array in, which it documents as stable
        // and expressly not a ranking — so the gallery shows them oldest first
        // and says nothing about which is best. Which one is the Video's choice
        // is the clause ADR 0027 wrote rather than a column, so it is worked out
        // here the same way ChosenImages works it out: the first with a URL,
        // whether or not that URL has since been found dead.
        var images = await context.CatalogueImages
            .AsNoTracking()
            .Where(row => row.VideoId == video.Card.Id && row.Url != string.Empty)
            .OrderBy(row => row.Position)
            .ThenBy(row => row.PrdbId)
            .Select(row => new { row.PrdbId, row.FoundDead })
            .ToListAsync(cancellationToken);
        var chosen = images.Count > 0 ? images[0].PrdbId : (Guid?)null;

        // ADR 0060's one request, while it is outstanding. The routine row is
        // the record of it — a Preview that has asked has a row, and one that
        // has been answered has none — so there is no second place for it to be
        // true (ADR 0033).
        var target = PreviewPictures.Target(prdbId);
        var picturesComing = await context.Routines.AnyAsync(
            row => row.Name == PreviewPictureRoutine.RoutineName && row.Target == target,
            cancellationToken);

        // ADR 0061's second population, beside prdb's own pictures rather than
        // instead of them. A row that is not shown never reaches here, and a
        // kind this build does not know is left out rather than drawn as a
        // still — a sprite sheet presented as one picture is a contact sheet
        // somebody would take for a frame.
        var previews = await userPreviews.OfAsync(prdbId, cancellationToken);
        var previewsComing = await userPreviews.ComingAsync(prdbId, cancellationToken);

        return new VideoPreview(
            cards[0],
            video.DurationMs,
            video.DurationSpreadMs,
            video.DurationFileCount,
            picturesComing,
            actors,
            // A dead URL is left out rather than sent and drawn as a gap: the
            // route would answer 204 for it every time, and a gallery is a
            // strip of pictures rather than a census of image rows.
            [.. images
                .Where(image => !image.FoundDead)
                .Select(image => new PreviewImage(image.PrdbId, image.PrdbId == chosen))],
            [.. previews
                .Where(preview => UserPreviewAsset.IsKnown(preview.Kind))
                .Select(preview => new UserPreviewCard(
                    preview.PrdbId,
                    PreviewAssetCache.VersionOf(preview),
                    UserPreviewAsset.IsSprite(preview.Kind),
                    preview.Width,
                    preview.Height,
                    preview.TileWidth,
                    preview.TileHeight,
                    preview.TileCount))],
            previewsComing,
            video.Description,
            video.StashdbSceneId,
            video.SiteRow is null ? null : SiteMetadata.Of(video.SiteRow));
    }

    /// <summary>
    /// Whether the first Recent Window fill is unfinished or a later pass is active.
    /// </summary>
    /// <remarks>
    /// The recurring routine never retires, so progress belongs to its durable
    /// source position rather than the existence of its schedule row.
    /// </remarks>
    private Task<bool> RecentWindowIsFillingAsync(CancellationToken cancellationToken) =>
        context.RecentWindowState.AnyAsync(
            row => row.CatalogueCompletedAt == null || row.CataloguePassStartedAt != null,
            cancellationToken);

    private async Task<VideoPage> VideosAsync(
        IQueryable<CatalogueVideoRow> query,
        string? search,
        int page,
        CatalogueVideoSort sort,
        CancellationToken cancellationToken)
    {
        var wanted = Paging.Wanted(page);

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(row => EF.Functions.Like(
                row.Title, SearchPattern.Containing(search), SearchPattern.Escape));
        }

        var total = await query.CountAsync(cancellationToken);
        var videos = await Ordered(query, search, sort)
            .Skip(Paging.Skip(wanted, APage))
            .Take(APage)
            .Select(row => new VideoCard(
                row.Id,
                row.PrdbId,
                row.Title,
                row.Site == null ? null : row.Site.Title,
                row.Site == null ? null : row.Site.PrdbId,
                row.ReleaseDate))
            .ToListAsync(cancellationToken);

        return new VideoPage(
            await WithAvailabilityAsync(videos, cancellationToken),
            wanted,
            APage,
            total);
    }

    /// <summary>
    /// Neither held nor on the way. Completed counts as on the way: its card
    /// says Processing until Filing has collected it.
    /// </summary>
    private IQueryable<CatalogueVideoRow> Available(IQueryable<CatalogueVideoRow> query) =>
        query.Where(row =>
            !context.VideoFiles.Any(file => file.LibraryEntryVideoId == row.PrdbId)
            && !ActiveDownloads.ForCards(context).Any(download => download.VideoId == row.PrdbId));

    /// <summary>
    /// The SQL-sized counterpart of <see cref="ReleaseRankings.ReadyVideosAsync"/>.
    /// It identifies the population before paging; the ranking still computes
    /// each returned card's definitive state. Both read only Releases whose
    /// Identification still has current authority, because a page chosen from
    /// lapsed answers fills with cards that say they are not ready.
    /// </summary>
    private IQueryable<long> ReadyVideoIds(int retryBudget)
    {
        var releases = ReleaseIdentificationWork.WithCurrentAuthority(context, time.GetUtcNow());

        return context.CatalogueVideos
            .Where(video => context.Downloads.Count(download => download.VideoId == video.PrdbId) < retryBudget)
            .Where(video => releases.Any(release =>
                release.VideoId == video.Id
                && release.IdentificationState == IdentificationState.Matched
                && (release.Confidence == IdentificationConfidence.Exact
                    || release.Confidence == IdentificationConfidence.Strong
                    || release.Confidence == IdentificationConfidence.Probable)
                && (release.Password == null || release.Password == "0")
                && release.DownloadUrl.Trim() != string.Empty
                && !context.Downloads.Any(download =>
                    download.VideoId == video.PrdbId
                    && download.IndexerId == release.IndexerId
                    && download.DerivedReleaseId == release.DerivedReleaseId)))
            .Select(video => video.Id);
    }

    /// <summary>
    /// The orders of the Wanted list. When it was wanted is prdb's own stamp
    /// rather than when a feed read it, so a list restored onto a second
    /// installation comes back in the order the user built it. The others are
    /// <see cref="Ordered(IQueryable{CatalogueVideoRow}, string?, CatalogueVideoSort)"/>'s
    /// and read the same columns for the same reasons.
    /// </summary>
    private static IOrderedQueryable<WantedVideoRow> Ordered(
        IQueryable<WantedVideoRow> query,
        WantedVideoSort sort) => sort switch
        {
            WantedVideoSort.WantedDescending => query
                .OrderByDescending(row => row.SinceAt)
                .ThenByDescending(row => row.VideoId),
            WantedVideoSort.WantedAscending => query
                .OrderBy(row => row.SinceAt)
                .ThenBy(row => row.VideoId),
            WantedVideoSort.ReleaseDateDescending => query
                .OrderByDescending(row => row.Video!.ReleaseDate.HasValue)
                .ThenByDescending(row => row.Video!.ReleaseDate)
                .ThenByDescending(row => row.VideoId),
            WantedVideoSort.ReleaseDateAscending => query
                .OrderByDescending(row => row.Video!.ReleaseDate.HasValue)
                .ThenBy(row => row.Video!.ReleaseDate)
                .ThenBy(row => row.VideoId),
            WantedVideoSort.TitleAscending => query
                .OrderBy(row => row.Video!.NormalisedTitle)
                .ThenBy(row => row.VideoId),
            WantedVideoSort.TitleDescending => query
                .OrderByDescending(row => row.Video!.NormalisedTitle)
                .ThenByDescending(row => row.VideoId),
            _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, null),
        };

    /// <summary>
    /// The orders a Catalogue grid comes back in. Each one tiebreaks, because
    /// two Videos must not swap places between two requests for the same page.
    /// </summary>
    /// <remarks>
    /// Every title comparison here reads
    /// <see cref="CatalogueVideoRow.NormalisedTitle"/> rather than the title,
    /// the way <see cref="Filing.LibraryBrowse"/> does. SQLite's default
    /// collation is BINARY, which reads "Zebra" as coming before "apple";
    /// ADR 0025's comparison form is already on the row, already required, and
    /// lower cased, so ordering by it is one order on every provider. It leaves
    /// accents alone and so does this — there is no collation here that would
    /// fold them, and ADR 0055 weighed the `NOCASE` alternative and refused it
    /// for folding ASCII only.
    /// <para>
    /// The tiebreaks inside the release-date and relevance orders move with the
    /// title orders. A tiebreak only has to be deterministic, so they were not
    /// wrong before; they change so that one file does not read a title two
    /// ways.
    /// </para>
    /// <para>
    /// No index comes with this. ADR 0055 measured a
    /// <c>(NormalisedTitle, Id)</c> index on <c>catalogue_video</c> and rejected
    /// it, and <c>CatalogueSchemaTests.No_normalised_column_is_indexed</c> holds
    /// that line. Both columns are unindexed and both stay that way.
    /// </para>
    /// </remarks>
    private static IOrderedQueryable<CatalogueVideoRow> Ordered(
        IQueryable<CatalogueVideoRow> query,
        string? search,
        CatalogueVideoSort sort)
    {
        if (sort == CatalogueVideoSort.Relevance && !string.IsNullOrWhiteSpace(search))
        {
            return query
                .OrderBy(row => EF.Functions.Like(
                    row.Title, SearchPattern.Matching(search), SearchPattern.Escape) ? 0
                    : EF.Functions.Like(
                        row.Title, SearchPattern.Starting(search), SearchPattern.Escape) ? 1 : 2)
                .ThenByDescending(row => row.ReleaseDate.HasValue)
                .ThenByDescending(row => row.ReleaseDate)
                .ThenBy(row => row.NormalisedTitle)
                .ThenBy(row => row.Id);
        }

        return sort switch
        {
            CatalogueVideoSort.ReleaseDateDescending => query
                .OrderByDescending(row => row.ReleaseDate.HasValue)
                .ThenByDescending(row => row.ReleaseDate)
                .ThenByDescending(row => row.CreatedAtUtc)
                .ThenBy(row => row.NormalisedTitle)
                .ThenBy(row => row.Id),
            CatalogueVideoSort.ReleaseDateAscending => query
                .OrderByDescending(row => row.ReleaseDate.HasValue)
                .ThenBy(row => row.ReleaseDate)
                .ThenBy(row => row.NormalisedTitle)
                .ThenBy(row => row.Id),
            CatalogueVideoSort.CreatedDescending => query
                .OrderByDescending(row => row.CreatedAtUtc)
                .ThenByDescending(row => row.Id),
            CatalogueVideoSort.TitleDescending => query
                .OrderByDescending(row => row.NormalisedTitle)
                .ThenByDescending(row => row.Id),
            CatalogueVideoSort.Relevance or CatalogueVideoSort.TitleAscending => query
                .OrderBy(row => row.NormalisedTitle)
                .ThenBy(row => row.Id),
            _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, null),
        };
    }

    /// <summary>A bounded, local refresh for cards already on screen. No Catalogue count.</summary>
    public async Task<IReadOnlyList<VideoActivity>> ActivityAsync(
        Guid[] ids,
        CancellationToken cancellationToken)
    {
        // The action and the Quality beside it are one answer. Refreshing only
        // the mark would let it offer what the button does not.
        var ready = await rankings.ReadyVideosAsync(ids, cancellationToken);
        var matched = await context.Releases
            .Where(row => row.VideoId.HasValue
                && ids.Contains(row.Video!.PrdbId)
                && row.IdentificationState == IdentificationState.Matched)
            .Select(row => row.Video!.PrdbId)
            .Distinct()
            .ToHashSetAsync(cancellationToken);
        var downloads = await ActiveDownloads.ForVideosAsync(context, progress, ids, cancellationToken);
        // A manual Download also records Wanted intent. Refresh the bookmark
        // and any pending write with the badges, without re-reading the grid.
        var wanted = await context.WantedVideos
            .Where(row => ids.Contains(row.Video!.PrdbId))
            .Select(row => row.Video!.PrdbId)
            .ToListAsync(cancellationToken);
        var wantedSet = wanted.ToHashSet();
        var wantedWrites = await context.AccountPreferenceWrites
            .Where(row => row.Kind == AccountPreferenceKind.WantedVideo && ids.Contains(row.EntityId))
            .Select(row => new { row.EntityId, row.Blocked, row.LastFailure })
            .ToDictionaryAsync(row => row.EntityId, cancellationToken);
        var qualityRows = await context.VideoFiles
            .Where(row => ids.Contains(row.LibraryEntryVideoId))
            .Select(row => new { VideoId = row.LibraryEntryVideoId, row.QualityLabel })
            .Distinct()
            .ToListAsync(cancellationToken);
        var qualities = qualityRows
            .GroupBy(row => row.VideoId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)[.. group.Select(row => row.QualityLabel).Order()]);
        return [.. ids.Distinct().Select(id =>
        {
            var download = downloads.GetValueOrDefault(id);
            return new VideoActivity(id, wantedSet.Contains(id),
                wantedWrites.TryGetValue(id, out var write) && !write.Blocked, write?.LastFailure,
                qualities.GetValueOrDefault(id, []),
                download?.Id, download?.State, download?.SubmissionState, download?.Percent, download?.Problem,
                ready.ContainsKey(id),
                ready.ContainsKey(id)
                    ? VideoAvailability.Ready
                    : matched.Contains(id)
                        ? VideoAvailability.ReleasesNeedInspection
                        : VideoAvailability.NoIdentifiedRelease,
                PreferredReleaseSelection.LabelOf(ready.GetValueOrDefault(id)));
        })];
    }

    private async Task<IReadOnlyList<VideoCard>> WithAvailabilityAsync(
        IReadOnlyList<VideoCard> videos,
        CancellationToken cancellationToken)
    {
        var ids = videos.Select(video => video.PrdbId).ToArray();
        var localIds = videos.Select(video => video.Id).ToArray();
        var credits = await CardCreditsAsync(context, localIds, cancellationToken);
        var activity = (await ActivityAsync(ids, cancellationToken)).ToDictionary(row => row.PrdbId);
        var states = await context.CatalogueVideos.Where(v => ids.Contains(v.PrdbId))
            .Select(v => new
            {
                v.PrdbId, v.Available, v.MergedIntoId, v.DurationMs, v.CreatedAtUtc,
                Platform = v.Site == null ? null : v.Site.PlatformTitle ?? v.Site.PlatformKey,
            }).ToDictionaryAsync(v => v.PrdbId, cancellationToken);

        var ignoredSites = await context.IgnoredSites.Where(s => s.Ignored)
            .Select(s => s.SitePrdbId).ToHashSetAsync(cancellationToken);

        return [.. videos.Select(video => video with
        {
            DownloadReady = activity[video.PrdbId].DownloadReady,
            Wanted = activity[video.PrdbId].Wanted,
            WantedSyncPending = activity[video.PrdbId].WantedSyncPending,
            WantedSyncFailure = activity[video.PrdbId].WantedSyncFailure,
            Outstanding = activity[video.PrdbId].ActiveDownloadState == DownloadState.Outstanding,
            HeldQualities = activity[video.PrdbId].HeldQualities,
            Availability = activity[video.PrdbId].Availability,
            CatalogueNotice = states.TryGetValue(video.PrdbId, out var state) ? CatalogueAvailability.Notice(state.Available, state.MergedIntoId) : null,
            SiteIgnored = video.SitePrdbId is { } siteId && ignoredSites.Contains(siteId),
            ActiveDownloadId = activity[video.PrdbId].ActiveDownloadId,
            ActiveDownloadState = activity[video.PrdbId].ActiveDownloadState,
            ActiveSubmissionState = activity[video.PrdbId].ActiveSubmissionState,
            DownloadPercent = activity[video.PrdbId].DownloadPercent,
            DownloadProblem = activity[video.PrdbId].DownloadProblem,
            BestAvailableQuality = activity[video.PrdbId].BestAvailableQuality,
            DurationMs = state?.DurationMs,
            CreatedAtUtc = state?.CreatedAtUtc == default(DateTimeOffset) ? null : state?.CreatedAtUtc,
            Platform = state?.Platform,
            Actors = credits[video.Id].ToArray(),
        })];
    }

    // One local credit query per visible batch across the Catalogue, Library and Dashboard.
    internal static async Task<ILookup<long, PreviewActor>> CardCreditsAsync(
        FabDbContext context, long[] videoIds, CancellationToken cancellationToken)
    {
        var credits = await context.CatalogueVideoActors
            .Where(credit => videoIds.Contains(credit.VideoId) && credit.Actor != null)
            .OrderBy(credit => credit.Actor!.Name).ThenBy(credit => credit.ActorId)
            .Select(credit => new { credit.VideoId, credit.Actor!.PrdbId, credit.Actor.Name })
            .ToListAsync(cancellationToken);
        return credits.ToLookup(c => c.VideoId, c => new PreviewActor(c.PrdbId, c.Name));
    }
}

/// <summary>
/// One card of a grid. ADR 0012: the five surfaces differ in their source and
/// their actions, never in the card.
/// </summary>
/// <param name="Id">
/// The catalogue's own id, which is what the artwork route is addressed by and
/// what a later slice will link a detail page on.
/// </param>
/// <param name="PrdbId">
/// prdb's own id, which is how anything outside this tool names the video —
/// and the only thing a link back to prdb can be built out of. ADR 0033 makes
/// that the natural key for exactly this reason.
/// </param>
/// <param name="Site">
/// The site's title, or null while the site list has not reached it. ADR 0013
/// replaces that list wholesale from a request of its own, so a video read
/// before it is a video whose site is not known here yet rather than one that
/// is wrong.
/// </param>
/// <param name="DownloadReady">
/// Whether the Video has a ranked, unconsumed Release and retry budget for one
/// more submission. Computed by the acquisition ranking rather than inferred
/// from the presence of a cached Release.
/// </param>
/// <param name="WantedSyncFailure">
/// Why the last attempt to tell prdb about this Video did not succeed. On its
/// own it does not say the write is stuck: while <c>WantedSyncPending</c> is
/// true the attempt is repeated without anybody doing anything.
/// </param>
/// <param name="DurationMs">
/// ADR 0031's Consensus Runtime, or null while prdb has none. It is about the
/// Video and not about any file, held or offered.
/// </param>
/// <param name="BestAvailableQuality">
/// ADR 0077's highest Quality named by a Release that could be downloaded now,
/// whatever the Preferred Download Quality allows. Null when there is no such
/// Release or none of them names a Quality.
/// </param>
public sealed record VideoCard(
    long Id,
    Guid PrdbId,
    string Title,
    string? Site,
    Guid? SitePrdbId,
    DateOnly? ReleaseDate,
    bool DownloadReady = false,
    bool Wanted = false,
    bool WantedSyncPending = false,
    string? WantedSyncFailure = null,
    bool Outstanding = false,
    IReadOnlyList<string>? HeldQualities = null,
    VideoAvailability Availability = VideoAvailability.NoIdentifiedRelease,
    Guid? ActiveDownloadId = null,
    DownloadState? ActiveDownloadState = null,
    bool SiteIgnored = false,
    string? CatalogueNotice = null,
    long? DurationMs = null,
    DownloadSubmissionState? ActiveSubmissionState = null,
    int? DownloadPercent = null,
    DownloadProblem? DownloadProblem = null,
    DateTimeOffset? CreatedAtUtc = null,
    string? Platform = null,
    IReadOnlyList<PreviewActor>? Actors = null,
    string? BestAvailableQuality = null);

public sealed record VideoActivity(
    Guid PrdbId,
    bool Wanted,
    bool WantedSyncPending,
    string? WantedSyncFailure,
    IReadOnlyList<string> HeldQualities,
    Guid? ActiveDownloadId,
    DownloadState? ActiveDownloadState,
    DownloadSubmissionState? ActiveSubmissionState,
    int? DownloadPercent,
    DownloadProblem? DownloadProblem,
    bool DownloadReady,
    VideoAvailability Availability,
    string? BestAvailableQuality);

public enum VideoAvailability
{
    Ready,
    ReleasesNeedInspection,
    NoIdentifiedRelease,
}

/// <summary>The useful local populations exposed by the top-level Search surface.</summary>
public enum CatalogueVideoFilter
{
    Available,
    All,
    DownloadReady,
    NeedsSearch,
    Wanted,
    Held,
    Outstanding,
}

/// <summary>The stable orders a person can choose for the top-level Search surface.</summary>
public enum CatalogueVideoSort
{
    ReleaseDateDescending,
    ReleaseDateAscending,
    CreatedDescending,
    Relevance,
    TitleAscending,
    TitleDescending,
}

/// <summary>The stable orders a person can choose for the Wanted list.</summary>
public enum WantedVideoSort
{
    WantedDescending,
    WantedAscending,
    ReleaseDateDescending,
    ReleaseDateAscending,
    TitleAscending,
    TitleDescending,
}

/// <summary>One page of a grid, and where in the whole it sits.</summary>
public sealed record VideoPage(IReadOnlyList<VideoCard> Videos, int Page, int PageSize, int Total);

public sealed record WhatsNewPage(
    IReadOnlyList<VideoCard> Videos,
    int Page,
    int PageSize,
    int Total,
    int NewCount,
    long? CheckpointVideoId,
    DateTimeOffset? CheckpointCreatedAt);

/// <summary>What arrived since What's New was last read whole.</summary>
/// <param name="Started">Whether there is a checkpoint to count from at all.</param>
/// <param name="NewestVideoId">Where counting may start, only while it has not.</param>
public sealed record WhatsNewArrivals(
    int NewCount,
    bool Started,
    long? NewestVideoId = null,
    DateTimeOffset? NewestCreatedAt = null);

/// <summary>
/// One page of the wanted list, and the two facts about the sync that decide
/// what an empty one says.
/// </summary>
/// <param name="FeedHasRun">
/// Whether the wanted list has ever been read from prdb. An empty list before
/// the first run and an empty list after it are different sentences: one is a
/// page that has not arrived, the other is an account with nothing on it.
/// </param>
/// <param name="RecentWindowFilling">
/// Whether the first Recent Window Catalogue proof is incomplete or another
/// complete pass is in progress.
/// </param>
public sealed record WantedList(
    IReadOnlyList<VideoCard> Videos,
    int Page,
    int PageSize,
    int Total,
    bool FeedHasRun,
    bool RecentWindowFilling);

public sealed record BrowseContext(
    Guid PrdbId, string Title, bool Favourite, bool Ignored = false, SiteMetadata? Metadata = null,
    CatalogueFillView? VideoLoad = null);

public sealed record SiteCard(
    Guid PrdbId,
    string Title,
    string? Network,
    int VideoCount,
    int HeldVideoCount,
    bool Favourite,
    long? RepresentativeVideoId,
    bool Ignored = false);

public sealed record ActorCard(Guid PrdbId, string Name, int VideoCount, bool Favourite, bool HasArtwork);

public sealed record SitePage(
    IReadOnlyList<SiteCard> Sites,
    int Page,
    int PageSize,
    int Total,
    CatalogueScope Scope);

public sealed record ActorPage(
    IReadOnlyList<ActorCard> Actors,
    int Page,
    int PageSize,
    int Total,
    CatalogueScope Scope);

public enum CatalogueScope
{
    Favourites,
    All,

    /// <summary>The account's Ignored Sites (ADR 0070). No Actor is ever in it.</summary>
    Ignored,
}

public sealed record SiteVideos(BrowseContext Site, VideoPage Videos);

public sealed record ActorAlias(string Name, Guid? SitePrdbId);

public sealed record ActorBio(Guid PrdbId, string Text);

public sealed record ActorLink(string Site, string Url);

public sealed record ActorProfile(
    Guid PrdbId,
    string Title,
    bool Favourite,
    string? Gender,
    DateOnly? Birthday,
    string? BirthdayType,
    DateOnly? Deathday,
    string? Birthplace,
    string? Haircolor,
    string? Eyecolor,
    string? BreastType,
    int? HeightCm,
    string? BraSize,
    int? WaistSizeCm,
    int? HipSizeCm,
    string? Nationality,
    string? Ethnicity,
    int? CareerStart,
    int? CareerEnd,
    string? Tattoos,
    string? Piercings,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? UpdatedAt,
    CatalogueFillView? VideoLoad,
    IReadOnlyList<ActorAlias>? Aliases = null,
    IReadOnlyList<ActorBio>? Bios = null,
    IReadOnlyList<ActorLink>? Links = null);

public sealed record ActorVideos(ActorProfile Actor, VideoPage Videos);

/// <summary>
/// One Video opened over the grid it was found in (ADR 0060): the card it was
/// drawn from, what the card has no room for, and every picture prdb publishes
/// for it.
/// </summary>
/// <param name="Video">
/// The same card the grid rendered, so the sheet shows the same facts and
/// offers the same actions without a second read and without a second shape for
/// a person to learn.
/// </param>
/// <param name="DurationMs">
/// The Consensus Runtime, in prdb's spelling. ADR 0031 shows it beside a file's
/// own and lets it decide nothing; the card has no room for it and this does.
/// </param>
/// <param name="DurationSpreadMs">
/// How far the files disagree. Null exactly when <paramref name="DurationMs"/>
/// is, and unreadable without <paramref name="DurationFileCount"/>.
/// </param>
/// <param name="DurationFileCount">How many files the runtime was taken over.</param>
/// <param name="PicturesComing">
/// Whether a detail read asked for by a Preview is outstanding for this Video
/// (ADR 0060). True only between the ask and the answer, so a sheet showing an
/// empty gallery can say that something is being done about it.
/// </param>
/// <param name="Images">
/// The Video's pictures, oldest first — prdb's own order, which it documents as
/// stable and expressly not a ranking. Named by id and never by URL, because
/// the browser asks the tool for a picture and never the CDN (ADR 0030).
/// </param>
public sealed record VideoPreview(
    VideoCard Video,
    long? DurationMs,
    long? DurationSpreadMs,
    int? DurationFileCount,
    bool PicturesComing,
    IReadOnlyList<PreviewActor> Actors,
    IReadOnlyList<PreviewImage> Images,
    IReadOnlyList<UserPreviewCard> UserPreviews,
    bool UserPreviewsComing,
    string? Description = null,
    Guid? StashdbSceneId = null,
    SiteMetadata? SiteMetadata = null);

/// <summary>One credit on a Video card or Preview, and the Actor page it leads to.</summary>
public sealed record PreviewActor(Guid PrdbId, string Name);

/// <summary>
/// One picture in a Preview's gallery.
/// </summary>
/// <param name="PrdbId">
/// prdb's image id, which is what <c>/api/artwork/images/{imageId}</c> is
/// addressed by and what the cached file is named.
/// </param>
/// <param name="Chosen">
/// Whether this is the image ADR 0027 chose for the Video: the one the grids
/// draw, the one filing copies, and the one the gallery opens on. At most one
/// picture carries it, and none does where the chosen URL was found dead.
/// </param>
public sealed record PreviewImage(Guid PrdbId, bool Chosen);

/// <summary>
/// One user preview in a Preview's gallery (ADR 0061).
/// </summary>
/// <remarks>
/// Named by id <em>and version</em>, unlike an image: prdb may republish a
/// sprite at a different URL or a different grid under the same id, and a
/// browser holding an address that quietly means something else is the thing
/// the version exists to prevent. No URL prdb published crosses this boundary,
/// for ADR 0030's reason — the browser asks the tool and never the CDN — and
/// here it matters more, because a user preview's address is mutable and this
/// tool has to be able to stop serving one.
/// </remarks>
/// <param name="Sprite">
/// Whether this is a grid of timed tiles rather than one picture. A sprite is
/// never drawn as an ordinary still: it is a contact sheet, and shown as one it
/// would read as a frame of the Video that it is not.
/// </param>
/// <param name="TileCount">
/// How many tiles prdb says the sheet is cut into, where it says. What the
/// tiles actually are is the WebVTT's to say, and it is asked for separately —
/// the pair has to be in the cache before anybody can be told.
/// </param>
public sealed record UserPreviewCard(
    Guid PrdbId,
    string Version,
    bool Sprite,
    int Width,
    int Height,
    int? TileWidth,
    int? TileHeight,
    int? TileCount);
