namespace Prdb.Fab.Core.Filing;

/// <summary>
/// What a person can do about an open Review Queue entry (ADR 0069), as opposed
/// to <see cref="ArrivingFileReason"/>, which says why the tool stopped.
/// </summary>
public enum ReviewQueueGroup
{
    /// <summary>prdb names one Video and the gate did not admit it. Confirm it.</summary>
    Proposed,

    /// <summary>Several Videos fit equally well. Choose one.</summary>
    Candidates,

    /// <summary>The file meets something the Library holds or recorded.</summary>
    Library,

    /// <summary>
    /// Nothing can be assigned: prdb named no Video, or the Quality could not
    /// be read. Kept, reachable and never counted as waiting for a person.
    /// </summary>
    NoMatch,
}

public static class ReviewQueueGroups
{
    public static ReviewQueueGroup Of(ArrivingFileReason reason, bool namesAVideo, bool hasCandidates) =>
        reason switch
        {
            ArrivingFileReason.UnreadableQuality => ReviewQueueGroup.NoMatch,
            ArrivingFileReason.Unidentified when namesAVideo => ReviewQueueGroup.Proposed,
            ArrivingFileReason.Unidentified when hasCandidates => ReviewQueueGroup.Candidates,
            ArrivingFileReason.Unidentified => ReviewQueueGroup.NoMatch,
            _ => ReviewQueueGroup.Library,
        };
}
