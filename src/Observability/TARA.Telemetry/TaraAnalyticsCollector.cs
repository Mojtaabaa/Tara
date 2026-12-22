using System.Collections.Concurrent;
using TARA.Contracts.Release;

namespace TARA.Telemetry;

public sealed class TaraAnalyticsCollector
{
    private readonly ConcurrentQueue<double> _latenciesMs = new();
    private long _requestCount;
    private long _serverErrorCount;
    private const int MaxSamples = 4096;

    public void Record(int statusCode, double elapsedMs)
    {
        Interlocked.Increment(ref _requestCount);
        if (statusCode >= 500)
        {
            Interlocked.Increment(ref _serverErrorCount);
        }

        _latenciesMs.Enqueue(elapsedMs);
        while (_latenciesMs.Count > MaxSamples && _latenciesMs.TryDequeue(out _))
        {
        }
    }

    public AnalyticsSummaryDto GetSummary(string window = "5m")
    {
        var samples = _latenciesMs.ToArray();
        Array.Sort(samples);
        var total = Interlocked.Read(ref _requestCount);
        var errors = Interlocked.Read(ref _serverErrorCount);
        var availability = total == 0 ? 100 : (total - errors) * 100.0 / total;

        return new AnalyticsSummaryDto(
            window,
            total,
            errors,
            Math.Round(availability, 2),
            Percentile(samples, 0.50),
            Percentile(samples, 0.95),
            Percentile(samples, 0.99));
    }

    private static double Percentile(double[] sorted, double p)
    {
        if (sorted.Length == 0)
        {
            return 0;
        }

        var index = (int)Math.Ceiling(sorted.Length * p) - 1;
        index = Math.Clamp(index, 0, sorted.Length - 1);
        return Math.Round(sorted[index], 2);
    }
}