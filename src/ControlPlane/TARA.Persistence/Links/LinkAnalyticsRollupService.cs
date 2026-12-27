using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

/// <summary>
/// Incremental hourly/daily rollup, backfill, late-event re-processing, reconciliation and retention cleanup.
/// Replacing bucket rows makes processing idempotent and safe to retry after restart.
/// </summary>
public sealed class LinkAnalyticsRollupService(
    TaraDbContext db,
    LinkSettingsService settings,
    LinkCacheService? cache = null)
{
    private static readonly string[] DimensionTypes =
    [
        "browser", "os", "device", "bot", "referrer", "utm_source", "utm_medium", "utm_campaign",
        "country", "outcome",
    ];

    public async Task<int> RollupRecentAsync(int lookbackHours = 72, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var from = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, DateTimeKind.Utc)
            .AddHours(-Math.Clamp(lookbackHours, 1, 24 * 14));
        var envIds = await db.Environments.AsNoTracking().Select(e => e.Id).ToListAsync(cancellationToken);
        var processed = 0;
        foreach (var envId in envIds)
        {
            var hours = await db.LinkClickEvents.AsNoTracking()
                .Where(e => e.EnvironmentId == envId && e.OccurredUtc >= from)
                .Select(e => e.OccurredUtc)
                .ToListAsync(cancellationToken);
            var buckets = hours
                .Select(TruncateHour)
                .Distinct()
                .OrderBy(h => h)
                .ToList();
            var days = new HashSet<DateTime>();
            foreach (var hour in buckets)
            {
                processed += await RollupHourAsync(envId, hour, cancellationToken);
                days.Add(hour.Date);
            }

            foreach (var day in days.OrderBy(d => d))
                processed += await RollupDayAsync(envId, DateTime.SpecifyKind(day, DateTimeKind.Utc), cancellationToken);
        }

        return processed;
    }

    public async Task<int> BackfillAsync(
        Guid environmentId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken cancellationToken = default)
    {
        var from = TruncateHour(fromUtc.Kind == DateTimeKind.Utc ? fromUtc : fromUtc.ToUniversalTime());
        var to = TruncateHour(toUtc.Kind == DateTimeKind.Utc ? toUtc : toUtc.ToUniversalTime());
        if (to <= from)
            throw new LinkValidationException(["toUtc must be greater than fromUtc."]);

        var total = 0;
        var days = new HashSet<DateTime>();
        for (var hour = from; hour <= to; hour = hour.AddHours(1))
        {
            total += await RollupHourAsync(environmentId, hour, cancellationToken);
            days.Add(hour.Date);
        }

        foreach (var day in days.OrderBy(d => d))
            total += await RollupDayAsync(environmentId, DateTime.SpecifyKind(day, DateTimeKind.Utc), cancellationToken);

        var state = await db.LinkAnalyticsRollupStates.FirstOrDefaultAsync(s => s.EnvironmentId == environmentId, cancellationToken);
        if (state is null)
        {
            db.LinkAnalyticsRollupStates.Add(new LinkAnalyticsRollupStateRecord
            {
                EnvironmentId = environmentId,
                LastRollupHourUtc = to,
                UpdatedUtc = DateTime.UtcNow,
            });
        }
        else
        {
            state.LastRollupHourUtc = to > state.LastRollupHourUtc ? to : state.LastRollupHourUtc;
            state.UpdatedUtc = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
        return total;
    }

    public async Task<int> RollupHourAsync(Guid environmentId, DateTime hourUtc, CancellationToken cancellationToken = default)
    {
        var hour = TruncateHour(hourUtc.Kind == DateTimeKind.Utc ? hourUtc : hourUtc.ToUniversalTime());
        var hourEnd = hour.AddHours(1);
        var events = await db.LinkClickEvents.AsNoTracking()
            .Where(e => e.EnvironmentId == environmentId && e.OccurredUtc >= hour && e.OccurredUtc < hourEnd)
            .ToListAsync(cancellationToken);

        var existingHourly = await db.LinkHourlyStatistics
            .Where(s => s.EnvironmentId == environmentId && s.HourUtc == hour)
            .ToListAsync(cancellationToken);
        var existingDimensions = await db.LinkDimensionStatistics
            .Where(s => s.EnvironmentId == environmentId && s.BucketStartUtc == hour && s.Granularity == "hourly")
            .ToListAsync(cancellationToken);

        if (events.Count == 0)
        {
            if (existingHourly.Count > 0 || existingDimensions.Count > 0)
            {
                // A late empty bucket is not authoritative when raw could have been purged; keep existing aggregates.
                return 0;
            }

            return 0;
        }

        db.LinkHourlyStatistics.RemoveRange(existingHourly);
        db.LinkDimensionStatistics.RemoveRange(existingDimensions);
        var now = DateTime.UtcNow;

        foreach (var group in events.GroupBy(e => new
                 {
                     TenantId = e.TenantId ?? Guid.Empty,
                     DomainId = e.DomainId ?? Guid.Empty,
                     LinkId = e.LinkId ?? Guid.Empty,
                 }))
        {
            var stats = ComputeStats(group);
            db.LinkHourlyStatistics.Add(new LinkHourlyStatisticRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = environmentId,
                TenantId = group.Key.TenantId,
                DomainId = group.Key.DomainId,
                LinkId = group.Key.LinkId,
                HourUtc = hour,
                Clicks = stats.Clicks,
                Errors = stats.Errors,
                UniqueVisitorsApprox = stats.UniqueVisitors,
                ResolutionCount = stats.Count,
                ResolutionAvgMs = stats.Avg,
                P95ResolutionMs = stats.P95,
                P99ResolutionMs = stats.P99,
                UpdatedUtc = now,
            });

            foreach (var dimension in BuildDimensions(group))
            {
                db.LinkDimensionStatistics.Add(new LinkDimensionStatisticRecord
                {
                    Id = Guid.NewGuid(),
                    EnvironmentId = environmentId,
                    TenantId = group.Key.TenantId,
                    DomainId = group.Key.DomainId,
                    LinkId = group.Key.LinkId,
                    BucketStartUtc = hour,
                    Granularity = "hourly",
                    DimensionType = dimension.Type,
                    DimensionValue = dimension.Value,
                    Clicks = dimension.Clicks,
                    UniqueVisitorsApprox = dimension.UniqueVisitors,
                    UpdatedUtc = now,
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(environmentId, cancellationToken);
        return events.Count;
    }

    public async Task<int> RollupDayAsync(Guid environmentId, DateTime dayUtc, CancellationToken cancellationToken = default)
    {
        var day = DateTime.SpecifyKind((dayUtc.Kind == DateTimeKind.Utc ? dayUtc : dayUtc.ToUniversalTime()).Date, DateTimeKind.Utc);
        var dayEnd = day.AddDays(1);
        var events = await db.LinkClickEvents.AsNoTracking()
            .Where(e => e.EnvironmentId == environmentId && e.OccurredUtc >= day && e.OccurredUtc < dayEnd)
            .ToListAsync(cancellationToken);
        if (events.Count == 0)
            return 0;

        var existingDaily = await db.LinkDailyStatistics
            .Where(s => s.EnvironmentId == environmentId && s.DayUtc == day)
            .ToListAsync(cancellationToken);
        var existingDimensions = await db.LinkDimensionStatistics
            .Where(s => s.EnvironmentId == environmentId && s.BucketStartUtc == day && s.Granularity == "daily")
            .ToListAsync(cancellationToken);
        db.LinkDailyStatistics.RemoveRange(existingDaily);
        db.LinkDimensionStatistics.RemoveRange(existingDimensions);
        var now = DateTime.UtcNow;

        foreach (var group in events.GroupBy(e => new
                 {
                     TenantId = e.TenantId ?? Guid.Empty,
                     DomainId = e.DomainId ?? Guid.Empty,
                     LinkId = e.LinkId ?? Guid.Empty,
                 }))
        {
            var stats = ComputeStats(group);
            db.LinkDailyStatistics.Add(new LinkDailyStatisticRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = environmentId,
                TenantId = group.Key.TenantId,
                DomainId = group.Key.DomainId,
                LinkId = group.Key.LinkId,
                DayUtc = day,
                Clicks = stats.Clicks,
                Errors = stats.Errors,
                UniqueVisitorsApprox = stats.UniqueVisitors,
                ResolutionCount = stats.Count,
                ResolutionAvgMs = stats.Avg,
                P95ResolutionMs = stats.P95,
                P99ResolutionMs = stats.P99,
                UpdatedUtc = now,
            });

            foreach (var dimension in BuildDimensions(group))
            {
                db.LinkDimensionStatistics.Add(new LinkDimensionStatisticRecord
                {
                    Id = Guid.NewGuid(),
                    EnvironmentId = environmentId,
                    TenantId = group.Key.TenantId,
                    DomainId = group.Key.DomainId,
                    LinkId = group.Key.LinkId,
                    BucketStartUtc = day,
                    Granularity = "daily",
                    DimensionType = dimension.Type,
                    DimensionValue = dimension.Value,
                    Clicks = dimension.Clicks,
                    UniqueVisitorsApprox = dimension.UniqueVisitors,
                    UpdatedUtc = now,
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(environmentId, cancellationToken);
        return events.Count;
    }

    public async Task<int> ReconcileDayAsync(Guid environmentId, DateTime dayUtc, CancellationToken cancellationToken = default)
    {
        var day = DateTime.SpecifyKind((dayUtc.Kind == DateTimeKind.Utc ? dayUtc : dayUtc.ToUniversalTime()).Date, DateTimeKind.Utc);
        var raw = await db.LinkClickEvents.AsNoTracking()
            .Where(e => e.EnvironmentId == environmentId && e.OccurredUtc >= day && e.OccurredUtc < day.AddDays(1))
            .ToListAsync(cancellationToken);
        if (raw.Count == 0)
            return 0;
        await RollupDayAsync(environmentId, day, cancellationToken);
        for (var hour = day; hour < day.AddDays(1); hour = hour.AddHours(1))
            await RollupHourAsync(environmentId, hour, cancellationToken);
        return raw.Count;
    }

    /// <summary>
    /// Rolls up raw events that are about to expire, then deletes expired raw events and aged aggregates.
    /// Deleting raw events never deletes valid aggregated statistics; aggregate retention is independent (D-10).
    /// </summary>
    public async Task<LinkRetentionResult> RunRetentionAsync(DateTime? nowUtc = null, CancellationToken cancellationToken = default)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        var envIds = await db.Environments.AsNoTracking().Select(e => e.Id).ToListAsync(cancellationToken);
        var result = new LinkRetentionResult(0, 0, 0, 0, 0);
        foreach (var envId in envIds)
        {
            var effective = await settings.GetEffectiveAsync(envId, cancellationToken);
            var rawCutoff = now.AddDays(-Math.Max(1, effective.AnalyticsRawRetentionDays));
            var aggregateCutoff = now.AddMonths(-Math.Max(1, effective.AnalyticsAggregateRetentionMonths));

            // Ensure every raw hour that is about to be purged has an aggregate snapshot first.
            var rawHourBuckets = await db.LinkClickEvents.AsNoTracking()
                .Where(e => e.EnvironmentId == envId && e.OccurredUtc < rawCutoff)
                .Select(e => e.OccurredUtc)
                .ToListAsync(cancellationToken);
            var hours = rawHourBuckets.Select(TruncateHour).Distinct().OrderBy(h => h).ToList();
            var days = new HashSet<DateTime>();
            var rolled = 0;
            foreach (var hour in hours)
            {
                rolled += await RollupHourAsync(envId, hour, cancellationToken);
                days.Add(hour.Date);
            }

            foreach (var day in days.OrderBy(d => d))
                rolled += await RollupDayAsync(envId, DateTime.SpecifyKind(day, DateTimeKind.Utc), cancellationToken);

            var oldRaw = await db.LinkClickEvents
                .Where(e => e.EnvironmentId == envId && e.OccurredUtc < rawCutoff)
                .ToListAsync(cancellationToken);
            db.LinkClickEvents.RemoveRange(oldRaw);
            var rawDeleted = oldRaw.Count;

            var oldHourly = await db.LinkHourlyStatistics
                .Where(s => s.EnvironmentId == envId && s.HourUtc < aggregateCutoff)
                .ToListAsync(cancellationToken);
            db.LinkHourlyStatistics.RemoveRange(oldHourly);

            var oldDaily = await db.LinkDailyStatistics
                .Where(s => s.EnvironmentId == envId && s.DayUtc < aggregateCutoff)
                .ToListAsync(cancellationToken);
            db.LinkDailyStatistics.RemoveRange(oldDaily);

            var oldDimensions = await db.LinkDimensionStatistics
                .Where(s => s.EnvironmentId == envId && s.BucketStartUtc < aggregateCutoff)
                .ToListAsync(cancellationToken);
            db.LinkDimensionStatistics.RemoveRange(oldDimensions);

            if (rawDeleted > 0 || oldHourly.Count > 0 || oldDaily.Count > 0 || oldDimensions.Count > 0)
            {
                await db.SaveChangesAsync(cancellationToken);
                if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(envId, cancellationToken);
            }

            result = new LinkRetentionResult(
                result.RawEventsDeleted + rawDeleted,
                result.HourlyStatsDeleted + oldHourly.Count,
                result.DailyStatsDeleted + oldDaily.Count,
                result.DimensionStatsDeleted + oldDimensions.Count,
                result.EventsRolledUp + rolled);
        }

        var expiredJobs = await db.LinkJobs
            .Where(j => j.ExpiresUtc != null && j.ExpiresUtc < now && j.ResultContent != null)
            .ToListAsync(cancellationToken);
        if (expiredJobs.Count > 0)
        {
            foreach (var job in expiredJobs)
            {
                job.ResultContent = null;
                job.Payload = null;
            }

            await db.SaveChangesAsync(cancellationToken);
            result = result with { ExpiredJobPayloadsCleared = expiredJobs.Count };
        }

        return result;
    }

    private static BucketStats ComputeStats(IEnumerable<LinkClickEventRecord> events)
    {
        var list = events.ToList();
        var clicks = list.LongCount(e => string.Equals(e.Outcome, "Redirected", StringComparison.OrdinalIgnoreCase));
        var resolutions = list.Select(e => (double)Math.Max(0, e.ResolutionMs)).OrderBy(x => x).ToArray();
        var unique = list.Where(e => !string.IsNullOrEmpty(e.VisitorKey)).Select(e => e.VisitorKey!).Distinct(StringComparer.Ordinal).LongCount();
        return new BucketStats(
            clicks,
            list.Count - clicks,
            unique,
            resolutions.Length,
            resolutions.Length == 0 ? 0 : Math.Round(resolutions.Average(), 2),
            Percentile(resolutions, 0.95),
            Percentile(resolutions, 0.99));
    }

    private static IEnumerable<(string Type, string Value, long Clicks, long UniqueVisitors)> BuildDimensions(
        IEnumerable<LinkClickEventRecord> events)
    {
        var list = events.ToList();
        foreach (var type in DimensionTypes)
        {
            var groups = list.GroupBy(e => NormalizeDimension(type, e));
            foreach (var group in groups)
            {
                yield return (
                    type,
                    group.Key,
                    type == "outcome"
                        ? group.LongCount()
                        : group.LongCount(e => string.Equals(e.Outcome, "Redirected", StringComparison.OrdinalIgnoreCase)),
                    group.Where(e => !string.IsNullOrEmpty(e.VisitorKey)).Select(e => e.VisitorKey!).Distinct(StringComparer.Ordinal).LongCount());
            }
        }
    }

    private static string NormalizeDimension(string type, LinkClickEventRecord ev) => type switch
    {
        "browser" => NormalizeValue(ev.Browser, "Unknown"),
        "os" => NormalizeValue(ev.OperatingSystem, "Unknown"),
        "device" => NormalizeValue(ev.DeviceType, "Unknown"),
        "bot" => ev.IsBot ? "true" : "false",
        "referrer" => NormalizeValue(ev.ReferrerHost, "direct"),
        "utm_source" => NormalizeValue(ev.UtmSource, "none"),
        "utm_medium" => NormalizeValue(ev.UtmMedium, "none"),
        "utm_campaign" => NormalizeValue(ev.UtmCampaign, "none"),
        "country" => NormalizeValue(ev.CountryCode, "unknown"),
        "outcome" => NormalizeValue(ev.Outcome, "Error"),
        _ => "unknown",
    };

    private static string NormalizeValue(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        var trimmed = value.Trim();
        return trimmed.Length > 256 ? trimmed[..256] : trimmed;
    }

    private static DateTime TruncateHour(DateTime value) =>
        new(value.Year, value.Month, value.Day, value.Hour, 0, 0, DateTimeKind.Utc);

    private static double Percentile(double[] sorted, double p)
    {
        if (sorted.Length == 0) return 0;
        var index = (int)Math.Ceiling(sorted.Length * p) - 1;
        return Math.Round(sorted[Math.Clamp(index, 0, sorted.Length - 1)], 2);
    }

    public sealed record LinkRetentionResult(
        int RawEventsDeleted,
        int HourlyStatsDeleted,
        int DailyStatsDeleted,
        int DimensionStatsDeleted,
        int EventsRolledUp,
        int ExpiredJobPayloadsCleared = 0);

    private sealed record BucketStats(long Clicks, long Errors, long UniqueVisitors, long Count, double Avg, double P95, double P99);
}
