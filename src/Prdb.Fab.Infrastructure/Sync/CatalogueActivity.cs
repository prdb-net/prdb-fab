using Microsoft.EntityFrameworkCore;

using Prdb.Fab.Core;
using Prdb.Fab.Core.Catalogue;
using Prdb.Fab.Infrastructure.Persistence;

namespace Prdb.Fab.Infrastructure.Sync;

public sealed partial class CatalogueBrowse
{
    // prdb's stable platform key is independent of the Site's display name,
    // network, handle, and any links of the credited Actors.
    private static IQueryable<CatalogueVideoRow> OnPlatform(IQueryable<CatalogueVideoRow> videos, CataloguePlatform platform)
    {
        if (platform == CataloguePlatform.All) return videos;

        var onlyFans = platform is CataloguePlatform.Fans or CataloguePlatform.OnlyFans;
        var fansly = platform is CataloguePlatform.Fans or CataloguePlatform.Fansly;
        return videos.Where(video => video.Site != null
            && ((onlyFans && EF.Functions.Collate(video.Site.PlatformKey!, "NOCASE") == "onlyfans")
                || (fansly && EF.Functions.Collate(video.Site.PlatformKey!, "NOCASE") == "fansly")));
    }

    // Both the ranking and the grid it opens use these bounds and the same
    // cross-Site visibility rules. The unfiltered Site page stays complete.
    private IQueryable<CatalogueVideoRow> During(
        IQueryable<CatalogueVideoRow> videos, CatalogueDate date, DateOnly start, DateOnly until)
    {
        videos = Offered(videos).Where(v => v.Available && (v.Site == null || v.Site.StillOffered));
        if (date == CatalogueDate.Released)
            return videos.Where(v => v.ReleaseDate >= start && v.ReleaseDate < until);

        var first = Midnight(start);
        var end = Midnight(until);
        return videos.Where(v => v.CreatedAtUtc >= first && v.CreatedAtUtc < end);
    }

    private static DateTimeOffset Midnight(DateOnly day) =>
        new(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

    private async Task<VideoPage> ContextVideosAsync(
        IQueryable<CatalogueVideoRow> videos, bool actor, string? search, int page, CatalogueVideoFilter filter,
        CataloguePlatform platform, CatalogueDate date, CataloguePeriod? period, CancellationToken cancellationToken)
    {
        if (period is { } range)
            videos = During(videos, date, range.Start, range.Until);
        else if (actor)
            videos = Offered(videos);

        videos = await FilteredAsync(OnPlatform(videos, platform), filter, cancellationToken);
        var sort = date == CatalogueDate.Added ? CatalogueVideoSort.CreatedDescending : CatalogueVideoSort.ReleaseDateDescending;
        return await VideosAsync(videos, search, page, sort, cancellationToken);
    }

    /// <summary>Rank Sites or Actors by distinct Videos, then prepare daily totals for this page only.</summary>
    public Task<CatalogueActivityPage> ActiveAsync(
        bool actors, CataloguePeriod period, CatalogueDate date, int page, CatalogueVideoFilter filter,
        CataloguePlatform platform, bool favouritesOnly, bool trending, CancellationToken cancellationToken) =>
        context.ReadSnapshotAsync(() => RankAsync(actors, period, date, page, filter, platform,
            favouritesOnly, trending, cancellationToken), cancellationToken);

    private async Task<CatalogueActivityPage> RankAsync(
        bool actors, CataloguePeriod period, CatalogueDate date, int page, CatalogueVideoFilter filter,
        CataloguePlatform platform, bool favouritesOnly, bool trending, CancellationToken cancellationToken)
    {
        var wanted = Paging.Wanted(page);
        var videos = During(context.CatalogueVideos.AsNoTracking(), date, period.PreviousStart, period.Until);
        videos = await FilteredAsync(OnPlatform(videos, platform), filter, cancellationToken);

        // A Video has one Site and one row per (Video, Actor) credit. No joins
        // to Releases, files or Favourites may multiply either population.
        var credits = actors
            ? from video in videos
              join credit in context.CatalogueVideoActors on video.Id equals credit.VideoId
              select new { Owner = credit.ActorId, video.Id, video.CreatedAtUtc, video.ReleaseDate }
            : from video in videos
              where video.SiteId != null
              select new { Owner = video.SiteId!.Value, video.Id, video.CreatedAtUtc, video.ReleaseDate };

        if (favouritesOnly)
            credits = actors
                ? credits.Where(c => context.FavouriteActors.Any(f => f.ActorId == c.Owner))
                : credits.Where(c => context.FavouriteSites.Any(f => f.SiteId == c.Owner));

        var start = period.Start;
        var since = Midnight(start);
        var added = date == CatalogueDate.Added;
        // Most videos only needs the current period for ranking. Count the
        // previous period for those owners when reading their daily buckets.
        var current = added ? credits.Where(c => c.CreatedAtUtc >= since) : credits.Where(c => c.ReleaseDate >= start);
        var population = trending ? credits : current;
        var counts = population.GroupBy(c => c.Owner).Select(group => new
        {
            Owner = group.Key,
            Current = group.Count(c => !trending || (added ? c.CreatedAtUtc >= since : c.ReleaseDate >= start)),
            Total = group.Count(),
            Added = group.Max(c => c.CreatedAtUtc),
            Released = group.Max(c => c.ReleaseDate),
        }).Where(g => g.Current > 0);
        if (trending) counts = counts.Where(g => g.Current > g.Total - g.Current);

        var total = trending
            ? await counts.CountAsync(cancellationToken)
            : await current.Select(c => c.Owner).Distinct().CountAsync(cancellationToken);
        var ranked = counts
            .OrderByDescending(g => trending ? g.Current - (g.Total - g.Current) : g.Current)
            .ThenByDescending(g => g.Current);
        var ordered = added ? ranked.ThenByDescending(g => g.Added) : ranked.ThenByDescending(g => g.Released);
        var batch = await ordered.ThenBy(g => g.Owner)
            .Skip(Paging.Skip(wanted, APage)).Take(APage).ToListAsync(cancellationToken);
        var ids = batch.Select(g => g.Owner).ToArray();

        if (ids.Length == 0)
            return new CatalogueActivityPage([], wanted, APage, total, period.Through,
                await RecentWindowIsFillingAsync(cancellationToken));

        var names = actors
            ? await context.CatalogueActors.Where(a => ids.Contains(a.Id))
                .Select(a => new { a.Id, a.PrdbId, Title = a.Name, Platform = (string?)null })
                .ToDictionaryAsync(a => a.Id, cancellationToken)
            : await context.CatalogueSites.Where(s => ids.Contains(s.Id))
                .Select(s => new { s.Id, s.PrdbId, s.Title, Platform = s.PlatformTitle ?? s.PlatformKey })
                .ToDictionaryAsync(s => s.Id, cancellationToken);

        // Stream only the selected groups' ids and dates, keeping one counter
        // per day. The newest matching Video supplies the Site's picture.
        var daily = ids.ToDictionary(id => id, _ => new int[period.Days]);
        var covers = new Dictionary<long, long>();
        var previous = ids.ToDictionary(id => id, _ => 0);
        var selected = credits.Where(c => ids.Contains(c.Owner));
        var newest = added ? selected.OrderByDescending(c => c.CreatedAtUtc) : selected.OrderByDescending(c => c.ReleaseDate);
        await foreach (var credit in newest.ThenByDescending(c => c.Id).AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            var day = added ? DateOnly.FromDateTime(credit.CreatedAtUtc.UtcDateTime) : credit.ReleaseDate!.Value;
            if (day < start)
            {
                previous[credit.Owner]++;
                continue;
            }
            daily[credit.Owner][day.DayNumber - start.DayNumber]++;
            covers.TryAdd(credit.Owner, credit.Id);
        }

        var items = new List<CatalogueActivityCard>(batch.Count);
        foreach (var group in batch)
        {
            if (!names.TryGetValue(group.Owner, out var owner) || !covers.TryGetValue(group.Owner, out var cover)) continue;
            items.Add(new CatalogueActivityCard(owner.PrdbId, owner.Title, owner.Platform, actors ? null : cover,
                group.Current, previous[group.Owner], daily[group.Owner],
                added ? group.Added : null, added ? null : group.Released));
        }
        return new CatalogueActivityPage(items, wanted, APage, total, period.Through,
            await RecentWindowIsFillingAsync(cancellationToken));
    }
}

public sealed record CatalogueActivityPage(
    IReadOnlyList<CatalogueActivityCard> Items, int Page, int PageSize, int Total, DateOnly Through, bool RecentWindowFilling);

public sealed record CatalogueActivityCard(
    Guid PrdbId, string Title, string? Platform, long? RepresentativeVideoId,
    int VideoCount, int PreviousCount, IReadOnlyList<int> DailyCounts,
    DateTimeOffset? LatestAddedAt, DateOnly? LatestReleaseDate);
