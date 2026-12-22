using System.Collections.Concurrent;
using TARA.Contracts.Release;

namespace TARA.Telemetry;

public sealed class TaraAnalyticsCollector
{
    private readonly ConcurrentQueue<double> _latenciesMs = new();
    private readonly ConcurrentDictionary<string, TenantCounter> _tenantCounters = new(StringComparer.OrdinalIgnoreCase);
    private long _requestCount;
    private long _serverErrorCount;
    private long _canaryRequestCount;
    private long _canaryServerErrorCount;
    private const int MaxSamples = 4096;

    public void Record(
        int statusCode,
        double elapsedMs,
        string? tenantExternalKey = null,
        bool routedToCanaryDestination = false)
    {
        Interlocked.Increment(ref _requestCount);
        if (statusCode >= 500)
        {
            Interlocked.Increment(ref _serverErrorCount);
        }

        if (routedToCanaryDestination)
        {
            Interlocked.Increment(ref _canaryRequestCount);
            if (statusCode >= 500)
            {
                Interlocked.Increment(ref _canaryServerErrorCount);
            }
        }

        if (!string.IsNullOrWhiteSpace(tenantExternalKey))
        {
            _tenantCounters.GetOrAdd(tenantExternalKey.Trim(), static _ => new TenantCounter())
                .Record(statusCode, elapsedMs);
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

    public CanaryAnalyticsDto GetCanarySummary(string window = "5m")
    {
        var total = Interlocked.Read(ref _canaryRequestCount);
        var errors = Interlocked.Read(ref _canaryServerErrorCount);
        var errorPercent = total == 0 ? 0 : errors * 100.0 / total;
        return new CanaryAnalyticsDto(window, total, errors, Math.Round(errorPercent, 2));
    }

    public IReadOnlyList<TenantUsageDto> GetTenantUsage()
    {
        return _tenantCounters
            .Select(pair => new TenantUsageDto(
                pair.Key,
                Interlocked.Read(ref pair.Value.RequestCount),
                Interlocked.Read(ref pair.Value.BytesApprox)))
            .OrderByDescending(t => t.RequestCount)
            .ToList();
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

    private sealed class TenantCounter
    {
        public long RequestCount;
        public long BytesApprox;

        public void Record(int statusCode, double elapsedMs)
        {
            Interlocked.Increment(ref RequestCount);
            Interlocked.Add(ref BytesApprox, (long)Math.Max(1, elapsedMs));
            _ = statusCode;
        }
    }
}