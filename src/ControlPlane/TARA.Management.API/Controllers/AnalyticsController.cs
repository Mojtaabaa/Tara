using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
    AnalyticsRollupService rollupHistory) : ControllerBase
{
    [HttpGet("history")]
    [ProducesResponseType(typeof(IReadOnlyList<AnalyticsHistoryPointDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AnalyticsHistoryPointDto>>> GetHistoryAsync(
        Guid environmentId,
        [FromQuery] int hours = 24,
        CancellationToken cancellationToken = default)
    {
        var rows = await rollupHistory.ListHistoryAsync(environmentId, hours, cancellationToken);
        var points = rows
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
        return Ok(points);
    }
    [HttpGet("tenants/usage")]
    public async Task<ActionResult<IReadOnlyList<TenantUsageDto>>> GetTenantUsageAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default)
    {
        _ = environmentId;
        var baseUri = configuration["Tara:Analytics:ProxyBaseUri"];
        if (string.IsNullOrWhiteSpace(baseUri))
        {
            return Ok(Array.Empty<TenantUsageDto>());
        }

        var client = httpClientFactory.CreateClient();
        var uri = new Uri(new Uri(baseUri.TrimEnd('/') + "/"), "ops/analytics/tenants");
        try
        {
            var usage = await client.GetFromJsonAsync<List<TenantUsageDto>>(uri, cancellationToken);
            return Ok((IReadOnlyList<TenantUsageDto>?)usage ?? Array.Empty<TenantUsageDto>());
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
        _ = environmentId;
        var baseUri = configuration["Tara:Analytics:ProxyBaseUri"];
        if (string.IsNullOrWhiteSpace(baseUri))
        {
            return Ok(new AnalyticsSummaryDto(window, 0, 0, 100, 0, 0, 0));
        }

        var client = httpClientFactory.CreateClient();
        var uri = new Uri(new Uri(baseUri.TrimEnd('/') + "/"), "ops/analytics/summary");
        try
        {
            var summary = await client.GetFromJsonAsync<AnalyticsSummaryDto>(uri, cancellationToken);
            return Ok(summary ?? new AnalyticsSummaryDto(window, 0, 0, 100, 0, 0, 0));
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { title = "Proxy analytics unavailable." });
        }
    }
}