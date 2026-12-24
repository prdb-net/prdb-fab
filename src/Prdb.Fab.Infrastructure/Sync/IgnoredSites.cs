using Microsoft.EntityFrameworkCore;
using Prdb.Fab.Core.Acquisition;
using Prdb.Fab.Core.Automation;
using Prdb.Fab.Core.Catalogue;
using Prdb.Fab.Infrastructure.Persistence;

namespace Prdb.Fab.Infrastructure.Sync;

/// <summary>
/// The account's Ignored Sites as they are known here: read from prdb's change
/// feed, and projected from a person's own act once prdb accepted it (ADR 0070).
/// </summary>
public sealed class IgnoredSites(FabDbContext context)
{
    public const string Explanation = "This Site is ignored in your prdb account. Unignore it before adding a Favourite or Wanted Video.";

    /// <summary>
    /// The Ignored Sites by the id the Catalogue has for them, to be composed
    /// into a query over what belongs to a Site.
    /// </summary>
    public static IQueryable<long> LocalIds(FabDbContext context) =>
        context.IgnoredSites
            .Where(row => row.Ignored)
            .Join(context.CatalogueSites, row => row.SitePrdbId, site => site.PrdbId, (_, site) => site.Id);

    public async Task<bool> RestrictsAsync(AccountPreferenceKind kind, Guid entityId, CancellationToken token)
    {
        Guid? siteId = kind switch
        {
            AccountPreferenceKind.FavouriteSite => entityId,
            AccountPreferenceKind.WantedVideo => await context.CatalogueVideos.Where(v => v.PrdbId == entityId)
                .Select(v => v.Site == null ? (Guid?)null : v.Site.PrdbId).SingleOrDefaultAsync(token),
            _ => null,
        };
        return siteId is { } id && await context.IgnoredSites.AnyAsync(s => s.SitePrdbId == id && s.Ignored, token);
    }

    public Task<bool> RejectsSiteFeedAsync(Guid siteId, DateTimeOffset stamp, CancellationToken token) =>
        context.IgnoredSites.AnyAsync(s => s.SitePrdbId == siteId && (s.Ignored || s.UpdatedAtUtc >= stamp), token);

    public async Task<bool> RejectsWantedFeedAsync(Guid videoId, DateTimeOffset stamp, CancellationToken token)
    {
        var siteId = await context.CatalogueVideos.Where(v => v.PrdbId == videoId)
            .Select(v => v.Site == null ? (Guid?)null : v.Site.PrdbId).SingleOrDefaultAsync(token);
        return siteId is { } id && await RejectsSiteFeedAsync(id, stamp, token);
    }

    /// <summary>What a person just told prdb, and prdb accepted.</summary>
    /// <remarks>
    /// It keeps the stamp already held rather than taking one off this
    /// machine's clock. prdb answers this write without saying when it
    /// happened, and a stamp from a clock running ahead would make the feed's
    /// next, true answer look like a stale one.
    /// </remarks>
    public async Task AcceptAsync(Guid siteId, bool ignored, CancellationToken token)
    {
        var stamp = await context.IgnoredSites
            .Where(s => s.SitePrdbId == siteId)
            .Select(s => (DateTimeOffset?)s.UpdatedAtUtc)
            .SingleOrDefaultAsync(token);
        await ApplyAsync(siteId, ignored, stamp ?? DateTimeOffset.UnixEpoch, token);
    }

    public async Task ApplyAsync(Guid siteId, bool ignored, DateTimeOffset stamp, CancellationToken token)
    {
        var row = await context.IgnoredSites.AsTracking().SingleOrDefaultAsync(s => s.SitePrdbId == siteId, token);
        if (row is not null && row.UpdatedAtUtc > stamp) return;
        if (row is null)
        {
            row = new IgnoredSiteRow { SitePrdbId = siteId };
            context.IgnoredSites.Add(row);
        }
        var lifted = row.Ignored && !ignored;
        row.Ignored = ignored;
        row.UpdatedAtUtc = stamp;
        await context.SaveChangesAsync(token);
        if (ignored) await ReconcileAsync(siteId, token);
        else if (lifted) await ForgetRefusedIntentAsync(siteId, token);
    }

    /// <summary>
    /// Drops the intent the restriction refused. It is not taken up again, so
    /// all it would do is go on saying that a Site is ignored which is not.
    /// </summary>
    private async Task ForgetRefusedIntentAsync(Guid siteId, CancellationToken token)
    {
        var videos = context.CatalogueVideos
            .Where(v => v.Site != null && v.Site.PrdbId == siteId)
            .Select(v => v.PrdbId);
        await context.AccountPreferenceWrites.Where(w => w.Desired && w.Blocked &&
            ((w.Kind == AccountPreferenceKind.FavouriteSite && w.EntityId == siteId) ||
             (w.Kind == AccountPreferenceKind.WantedVideo && videos.Contains(w.EntityId))))
            .ExecuteDeleteAsync(token);
    }

    /// <summary>Idempotent removal of intent; held content and manual Downloads survive.</summary>
    public async Task ReconcileAsync(Guid siteId, CancellationToken token)
    {
        var videos = context.CatalogueVideos.Where(v => v.Site != null && v.Site.PrdbId == siteId);
        var ids = await videos.Select(v => v.PrdbId).ToListAsync(token);
        var localIds = await videos.Select(v => v.Id).ToListAsync(token);
        await context.AccountPreferenceWrites.Where(w => w.Desired &&
            ((w.Kind == AccountPreferenceKind.FavouriteSite && w.EntityId == siteId) ||
             (w.Kind == AccountPreferenceKind.WantedVideo && ids.Contains(w.EntityId))))
            .ExecuteUpdateAsync(u => u.SetProperty(w => w.Blocked, true).SetProperty(w => w.LastFailure, Explanation), token);
        await context.FavouriteSites.Where(f => f.Site != null && f.Site.PrdbId == siteId).ExecuteDeleteAsync(token);
        await context.WantedVideos.Where(w => localIds.Contains(w.VideoId)).ExecuteDeleteAsync(token);
        await context.Downloads.Where(d => ids.Contains(d.VideoId) && !d.OriginIsPerson &&
            (d.State == DownloadState.Outstanding || d.State == DownloadState.Completed))
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.State, DownloadState.Abandoned)
                .SetProperty(d => d.Cause, (DownloadCause?)null), token);
        await context.Releases.Where(r => r.VideoId != null && localIds.Contains(r.VideoId.Value))
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.AutomationPending, false)
                .SetProperty(r => r.AutomationDecisionReason, AutomationDecisionReason.SiteIgnored), token);
    }
}
