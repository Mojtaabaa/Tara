using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Release;
using TARA.Contracts.Security;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/analytics")]
public sealed class AnalyticsController(IConfiguration configuration, IHttpClientFactory httpClientFactory) : ControllerBase
{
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