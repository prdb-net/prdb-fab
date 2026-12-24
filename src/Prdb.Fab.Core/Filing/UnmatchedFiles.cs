namespace Prdb.Fab.Core.Filing;

/// <summary>
/// When prdb is asked again about a file it named nothing for, or named a Video
/// for at a confidence the gate does not act on (ADR 0069).
/// </summary>
/// <remarks>
/// A file that is recognised at all is usually recognised within days of its
/// release, so the first questions come soon and the later ones weekly. They
/// never stop: two hundred files travel in one request, and a file nobody has
/// decided is still lying there.
/// </remarks>
public static class UnmatchedFiles
{
    /// <param name="asks">How often prdb has given the same answer so far.</param>
    public static TimeSpan NextAskAfter(int asks) => TimeSpan.FromDays(asks switch
    {
        <= 1 => 1,
        2 => 2,
        3 => 4,
        _ => 7,
    });
}
