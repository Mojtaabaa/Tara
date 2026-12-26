using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Release;
using TARA.Persistence;
using TARA.Persistence.Entities;

namespace TARA.Management.API.Analytics;

public sealed class AnalyticsRollupService(
    TaraDbContext db,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory)
{
    public async Task<int> CaptureForAllEnvironmentsAsync(CancellationToken cancellationToken)
    {
        var proxyBase = configuration["Tara:Analytics:ProxyBaseUri"];
        if (string.IsNullOrWhiteSpace(proxyBase))
        {
            return 0;
        }

        AnalyticsSummaryDto summary;
        try
        {
            var client = httpClientFactory.CreateClient();
            var uri = new Uri(new Uri(proxyBase.TrimEnd('/') + "/"), "ops/analytics/summary");
            summary = await client.GetFromJsonAsync<AnalyticsSummaryDto>(uri, cancellationToken)
                ?? new AnalyticsSummaryDto("5m", 0, 0, 100, 0, 0, 0);
        }
        catch (HttpRequestException)
        {
            return 0;
        }

        var envIds = await db.Environments.AsNoTracking().Select(e => e.Id).ToListAsync(cancellationToken);
        if (envIds.Count == 0)
        {
            return 0;
        }

        var bucket = DateTime.UtcNow;
        foreach (var envId in envIds)
        {
            db.AnalyticsRollups.Add(new AnalyticsRollupRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = envId,
                BucketStartUtc = bucket,
                RequestCount = summary.RequestCount,
                ServerErrorCount = summary.ServerErrorCount,
                AvailabilityPercent = summary.AvailabilityPercent,
                LatencyP50Ms = summary.LatencyP50Ms,
                LatencyP95Ms = summary.LatencyP95Ms,
                LatencyP99Ms = summary.LatencyP99Ms,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await PruneOldAsync(cancellationToken);
        return envIds.Count;
    }

    public async Task<IReadOnlyList<AnalyticsRollupRecord>> ListHistoryAsync(
        Guid environmentId,
        int hours,
        CancellationToken cancellationToken)
    {
        hours = Math.Clamp(hours, 1, 168);
        var since = DateTime.UtcNow.AddHours(-hours);
        return await db.AnalyticsRollups.AsNoTracking()
            .Where(r => r.EnvironmentId == environmentId && r.BucketStartUtc >= since)
            .OrderByDescending(r => r.BucketStartUtc)
            .Take(500)
            .ToListAsync(cancellationToken);
    }

    private async Task PruneOldAsync(CancellationToken cancellationToken)
    {
        var retainDays = configuration.GetValue("Tara:Analytics:HistoryRetentionDays", 14);
        var cutoff = DateTime.UtcNow.AddDays(-retainDays);
        await db.AnalyticsRollups
            .Where(r => r.BucketStartUtc < cutoff)
            .ExecuteDeleteAsync(cancellationToken);
    }
}