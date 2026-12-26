namespace Prdb.Fab.Infrastructure.Acquisition;

/// <summary>
/// The last successful queue observation, keyed by fab Download. Percentages
/// are ephemeral display hints. They cannot change a Download's durable state.
/// </summary>
public sealed class DownloadProgress(TimeProvider time)
{
    private sealed record Observation(DateTimeOffset Until, IReadOnlyDictionary<Guid, int> Values);

    private Observation? latest;

    internal void Replace(Dictionary<Guid, int> values) =>
        Volatile.Write(ref latest, values.Count == 0 ? null : new Observation(time.GetUtcNow().AddSeconds(30), values));

    internal int? Percent(Guid id) =>
        Volatile.Read(ref latest) is { } observation
        && observation.Until > time.GetUtcNow()
        && observation.Values.TryGetValue(id, out var value) ? value : null;
}
