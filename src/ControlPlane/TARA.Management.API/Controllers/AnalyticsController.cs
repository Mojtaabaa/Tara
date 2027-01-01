using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Application.Abstractions;
using TARA.Contracts;
using TARA.Contracts.Release;
using TARA.Contracts.Security;
using TARA.Management.API.Analytics;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/analytics")]
public sealed class AnalyticsController(
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    AnalyticsRollupService rollupHistory,
    IAppCache? cache = null) : ControllerBase
{
    [HttpGet("history")]
    [ProducesResponseType(typeof(IReadOnlyList<AnalyticsHistoryPointDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AnalyticsHistoryPointDto>>> GetHistoryAsync(
        Guid environmentId,
        [FromQuery] int hours = 24,
        CancellationToken cancellationToken = default)
    {
        if (cache is not { Enabled: true })
            return Ok(await LoadHistoryAsync(environmentId, hours, cancellationToken));

        var cached = await cache.GetOrCreateAsync(
            $"analytics:env:{environmentId:N}:history:{hours}",
            _ => LoadHistoryAsync(environmentId, hours, cancellationToken),
            new CacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(15),
                Tags = [CacheTags.EnvironmentAnalytics(environmentId)],
            },
            cancellationToken);

        return Ok(cached ?? Array.Empty<AnalyticsHistoryPointDto>());
    }

    [HttpGet("tenants/usage")]
    public async Task<ActionResult<IReadOnlyList<TenantUsageDto>>> GetTenantUsageAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default)
    {
        var baseUri = configuration["Tara:Analytics:ProxyBaseUri"];
        if (string.IsNullOrWhiteSpace(baseUri))
        {
            return Ok(Array.Empty<TenantUsageDto>());
        }

        var client = httpClientFactory.CreateClient();
        var uri = new Uri(new Uri(baseUri.TrimEnd('/') + "/"), "ops/analytics/tenants");
        try
        {
            async Task<IReadOnlyList<TenantUsageDto>> LoadTenantUsageAsync(CancellationToken token)
            {
                var usage = await client.GetFromJsonAsync<List<TenantUsageDto>>(uri, token);
                return (IReadOnlyList<TenantUsageDto>?)usage ?? Array.Empty<TenantUsageDto>();
            }

            if (cache is not { Enabled: true })
                return Ok(await LoadTenantUsageAsync(cancellationToken));

            var cached = await cache.GetOrCreateAsync(
                $"analytics:env:{environmentId:N}:tenants:usage",
                _ => LoadTenantUsageAsync(cancellationToken),
                new CacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(15),
                    Tags = [CacheTags.EnvironmentAnalytics(environmentId)],
                    CacheNullValues = false,
                },
                cancellationToken);

            return Ok(cached ?? Array.Empty<TenantUsageDto>());
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { title = "Proxy analytics unavailable." });
        }
    }

    [HttpGet("summary")]
    public async Task<ActionResult<AnalyticsSummaryDto>> GetSummaryAsync(
        Guid environmentId,
        [FromQuery] string window = "5m",
        CancellationToken cancellationToken = default)
    {
        var baseUri = configuration["Tara:Analytics:ProxyBaseUri"];
        if (string.IsNullOrWhiteSpace(baseUri))
        {
            return Ok(new AnalyticsSummaryDto(window, 0, 0, 100, 0, 0, 0));
        }

        var client = httpClientFactory.CreateClient();
        var uri = new Uri(new Uri(baseUri.TrimEnd('/') + "/"), "ops/analytics/summary");
        try
        {
            async Task<AnalyticsSummaryDto> LoadSummaryAsync(CancellationToken token)
            {
                var summary = await client.GetFromJsonAsync<AnalyticsSummaryDto>(uri, token);
                return summary ?? new AnalyticsSummaryDto(window, 0, 0, 100, 0, 0, 0);
            }

            if (cache is not { Enabled: true })
                return Ok(await LoadSummaryAsync(cancellationToken));

            var cached = await cache.GetOrCreateAsync(
                $"analytics:env:{environmentId:N}:summary:{window}",
                _ => LoadSummaryAsync(cancellationToken),
                new CacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10),
                    Tags = [CacheTags.EnvironmentAnalytics(environmentId)],
                },
                cancellationToken);

            return Ok(cached ?? new AnalyticsSummaryDto(window, 0, 0, 100, 0, 0, 0));
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { title = "Proxy analytics unavailable." });
        }
    }

    private async Task<IReadOnlyList<AnalyticsHistoryPointDto>> LoadHistoryAsync(
        Guid environmentId,
        int hours,
        CancellationToken cancellationToken)
    {
        var rows = await rollupHistory.ListHistoryAsync(environmentId, hours, cancellationToken);
        return rows
            .OrderBy(r => r.BucketStartUtc)
            .Select(r => new AnalyticsHistoryPointDto(
                r.BucketStartUtc,
                r.RequestCount,
                r.ServerErrorCount,
                r.AvailabilityPercent,
                r.LatencyP50Ms,
                r.LatencyP95Ms,
                r.LatencyP99Ms))
            .ToList();
    }
}