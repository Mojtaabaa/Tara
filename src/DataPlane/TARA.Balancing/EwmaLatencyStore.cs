using System.Collections.Concurrent;

namespace TARA.Balancing;

public sealed class EwmaLatencyStore
{
    private const double Alpha = 0.2;
    private const double WarmupMs = 75;
    private readonly ConcurrentDictionary<string, double> _ewmaMs = new(StringComparer.Ordinal);

    public double GetOrWarmup(string destinationId) =>
        _ewmaMs.GetOrAdd(destinationId, static _ => WarmupMs);

    public void Record(string destinationId, double sampleMs)
    {
        _ewmaMs.AddOrUpdate(
            destinationId,
            sampleMs,
            (_, current) => Alpha * sampleMs + (1 - Alpha) * current);
    }
}