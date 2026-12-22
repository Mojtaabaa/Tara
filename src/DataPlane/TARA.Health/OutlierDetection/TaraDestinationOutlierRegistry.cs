using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace TARA.Health.OutlierDetection;

public sealed class TaraDestinationOutlierRegistry(IOptions<TaraOutlierDetectionOptions> options)
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public bool IsEjected(string destinationId)
    {
        if (!options.Value.Enabled)
        {
            return false;
        }

        if (!_entries.TryGetValue(destinationId, out var entry))
        {
            return false;
        }

        lock (entry.Sync)
        {
            if (entry.EjectedUntilUtc is null)
            {
                return false;
            }

            if (DateTime.UtcNow >= entry.EjectedUntilUtc.Value)
            {
                entry.EjectedUntilUtc = null;
                return false;
            }

            return true;
        }
    }

    public bool RecordOutcome(string destinationId, bool success, long latencyMs)
    {
        if (!options.Value.Enabled)
        {
            return false;
        }

        var cfg = options.Value;
        var entry = _entries.GetOrAdd(destinationId, _ => new Entry());
        var ejectionChanged = false;

        lock (entry.Sync)
        {
            var wasEjected = entry.EjectedUntilUtc is not null && DateTime.UtcNow < entry.EjectedUntilUtc.Value;

            entry.Window.Enqueue((success, Math.Max(0, latencyMs)));
            while (entry.Window.Count > Math.Max(1, cfg.WindowSize))
            {
                entry.Window.Dequeue();
            }

            if (!wasEjected && ShouldEject(entry.Window, cfg))
            {
                entry.EjectedUntilUtc = DateTime.UtcNow.AddSeconds(Math.Max(1, cfg.EjectionSeconds));
                ejectionChanged = true;
            }
            else if (wasEjected && (entry.EjectedUntilUtc is null || DateTime.UtcNow >= entry.EjectedUntilUtc.Value))
            {
                ejectionChanged = true;
            }
        }

        return ejectionChanged;
    }

    public static bool ShouldEject(Queue<(bool Success, long LatencyMs)> window, TaraOutlierDetectionOptions cfg)
    {
        if (window.Count < Math.Max(1, cfg.MinRequestCount))
        {
            return false;
        }

        var failures = 0;
        long latencySum = 0;
        foreach (var sample in window)
        {
            if (!sample.Success)
            {
                failures++;
            }

            latencySum += sample.LatencyMs;
        }

        var errorRate = failures / (double)window.Count;
        if (errorRate >= cfg.ErrorRateThreshold)
        {
            return true;
        }

        if (cfg.MaxAverageLatencyMs > 0)
        {
            var averageLatency = latencySum / window.Count;
            if (averageLatency >= cfg.MaxAverageLatencyMs)
            {
                return true;
            }
        }

        return false;
    }

    private sealed class Entry
    {
        public object Sync { get; } = new();
        public Queue<(bool Success, long LatencyMs)> Window { get; } = new();
        public DateTime? EjectedUntilUtc { get; set; }
    }
}