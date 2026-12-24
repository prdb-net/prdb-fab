using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Sync;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.Sync;

namespace Prdb.Fab.Infrastructure.ReleaseDiscovery;

/// <summary>The durable work set used by scheduling and local Status counts.</summary>
public static class ReleaseIdentificationWork
{
    public static IQueryable<ReleaseRow> WithCurrentAuthority(FabDbContext context, DateTimeOffset now)
    {
        var before = now - RecentWindow.RevalidateAfter;
        return context.Releases.Where(row => !row.IdentificationDetailsPending
            && (row.IdentificationValidatedAt ?? row.LastIdentifiedAt) > before);
    }

    /// <summary>
    /// What prdb owes an answer about: details still to fetch, names never
    /// asked about, and answers old enough to be asked about again.
    /// </summary>
    /// <remarks>
    /// An answer that led to an Ignored Site is not asked about again (ADR
    /// 0070). Renewing it every day would spend the account's budget on
    /// Releases nothing offers. It is renewed again once the Site is unignored,
    /// and for a Video somebody searched the Indexers for, because that is how
    /// a person says they want this one after all. A name never asked about is
    /// always asked about: until prdb answers, nobody knows its Site.
    /// </remarks>
    public static IQueryable<ReleaseRow> Current(FabDbContext context, DateTimeOffset now, bool includeDelayed = false)
    {
        var since = now.AddDays(-IndexerWindowPolicy.InitialDays);
        var dueBefore = now - RecentWindow.RevalidateAfter;
        var ignored = IgnoredSites.LocalIds(context);
        return context.Releases.Where(row => row.IdentificationDetailsPending
                && (includeDelayed || row.DetailRetryAt == null || row.DetailRetryAt <= now)
            || !row.IdentificationDetailsPending && (row.IdentificationState == IdentificationState.Awaiting
                || (row.PostDate >= since
                        && (row.SiteId == null || !ignored.Contains(row.SiteId.Value))
                        && (row.Video == null || row.Video.SiteId == null
                            || !ignored.Contains(row.Video.SiteId.Value)
                            || context.ManualSearches.Any(search => search.VideoId == row.VideoId))
                    || row.VideoId != null && context.WantedVideos.Any(wanted => wanted.VideoId == row.VideoId))
                    && ((row.IdentificationValidatedAt ?? row.LastIdentifiedAt) == null
                        || (row.IdentificationValidatedAt ?? row.LastIdentifiedAt) <= dueBefore)));
    }
}
