namespace Prdb.Fab.Core.Catalogue;

/// <summary>The publishing platforms selected on a Video list. A credit says nothing about the platform.</summary>
public enum CataloguePlatform
{
    All,
    Fans,
    OnlyFans,
    Fansly,
}

public enum CatalogueDate
{
    Added,
    Released,
}

/// <summary>
/// Activity compares UTC calendar dates, including today, with the preceding
/// equally long interval. Carry the last date into the grid so following a
/// link just after midnight still opens the dates the person chose.
/// </summary>
public readonly record struct CataloguePeriod(int Days, DateOnly Through)
{
    public DateOnly Start => Through.AddDays(1 - Days);
    public DateOnly PreviousStart => Start.AddDays(-Days);
    public DateOnly Until => Through.AddDays(1);

    public static bool IsValid(int days, DateOnly? through) =>
        days is 1 or 7 or 30
        && (through is null || (through.Value.DayNumber >= 2 * days && through < DateOnly.MaxValue));
}
