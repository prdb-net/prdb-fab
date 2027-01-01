namespace Prdb.Fab.Infrastructure.Persistence;

/// <summary>A Site Catalogue Fill can resume after the last completed page.</summary>
public sealed class SiteVideoLoadStateRow : CatalogueFillStateRow
{
    public long SiteId { get; set; }
    public CatalogueSiteRow? Site { get; set; }
}

/// <summary>Only the current bounded result pins Videos for this Site.</summary>
public sealed class SiteVideoLoadVideoRow
{
    public long SiteId { get; set; }
    public SiteVideoLoadStateRow? Load { get; set; }
    public long VideoId { get; set; }
    public CatalogueVideoRow? Video { get; set; }
    public DateTimeOffset LoadedAt { get; set; }
}
