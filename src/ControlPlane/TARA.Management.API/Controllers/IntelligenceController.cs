using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Intelligence;
using TARA.Contracts.Release;
using TARA.Contracts.Security;
using TARA.Persistence.Intelligence;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/intelligence")]
public sealed class IntelligenceController(
    IntelligenceAdminService intelligence,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory) : ControllerBase
{
    [HttpGet("settings")]
    public async Task<ActionResult<IntelligenceSettingsDto>> GetSettingsAsync(
        Guid environmentId,
        CancellationToken cancellationToken) =>
        Ok(await intelligence.GetSettingsAsync(environmentId, cancellationToken));

    [HttpPut("settings")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<IntelligenceSettingsDto>> UpdateSettingsAsync(
        Guid environmentId,
        [FromBody] UpsertIntelligenceSettingsRequest request,
        CancellationToken cancellationToken) =>
        Ok(await intelligence.UpdateSettingsAsync(environmentId, request, cancellationToken));

    [HttpGet("runtime-bundle")]
    [AllowAnonymous]
    public async Task<ActionResult<IntelligenceRuntimeBundleDto>> GetRuntimeBundleAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        if (!IsBundleCallerAllowed())
        {
            return Unauthorized();
        }

        return Ok(await intelligence.GetRuntimeBundleAsync(environmentId, cancellationToken));
    }

    [HttpGet("overrides")]
    public async Task<ActionResult<IReadOnlyList<IntelligenceManualOverrideDto>>> ListOverridesAsync(
        Guid environmentId,
        CancellationToken cancellationToken) =>
        Ok(await intelligence.ListOverridesAsync(environmentId, cancellationToken));

    [HttpPut("overrides")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<IntelligenceManualOverrideDto>> UpsertOverrideAsync(
        Guid environmentId,
        [FromBody] UpsertManualOverrideRequest request,
        CancellationToken cancellationToken) =>
        Ok(await intelligence.UpsertOverrideAsync(environmentId, request, cancellationToken));

    [HttpDelete("overrides/{overrideId:guid}")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<IActionResult> DeleteOverrideAsync(
        Guid environmentId,
        Guid overrideId,
        CancellationToken cancellationToken)
    {
        await intelligence.DeleteOverrideAsync(environmentId, overrideId, cancellationToken);
        return NoContent();
    }

    [HttpPost("anomalies/replay")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<AnomalyReplayResultDto>> ReplayAnomaliesAsync(
        Guid environmentId,
        [FromBody] AnomalyReplayRequest request,
        CancellationToken cancellationToken)
    {
        var settings = await intelligence.GetSettingsAsync(environmentId, cancellationToken);
        return Ok(intelligence.ReplayAnomalies(request, settings.AnomalyZScoreThreshold));
    }

    [HttpGet("suggestions")]
    public async Task<ActionResult<IReadOnlyList<CapacitySuggestionDto>>> GetSuggestionsAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        var summary = await FetchAnalyticsSummaryAsync(cancellationToken);
        return Ok(await intelligence.GetSuggestionsAsync(environmentId, summary, cancellationToken));
    }

    [HttpPost("rca")]
    public ActionResult<RcaResultDto> AnalyzeRca([FromBody] RcaRequestDto request) =>
        Ok(intelligence.AnalyzeRca(request));

    [HttpGet("remedial-actions")]
    public async Task<ActionResult<IReadOnlyList<RemedialActionDto>>> ListRemedialAsync(
        Guid environmentId,
        CancellationToken cancellationToken) =>
        Ok(await intelligence.ListRemedialAsync(environmentId, cancellationToken));

    [HttpPost("remedial-actions")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<RemedialActionDto>> ProposeRemedialAsync(
        Guid environmentId,
        [FromBody] ProposeRemedialActionRequest request,
        CancellationToken cancellationToken)
    {
        var actor = User.FindFirstValue(ClaimTypes.Name) ?? "admin";
        return Ok(await intelligence.ProposeRemedialAsync(environmentId, request, actor, cancellationToken));
    }

    [HttpPost("remedial-actions/{actionId:guid}/approve")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<RemedialActionDto>> ApproveRemedialAsync(
        Guid environmentId,
        Guid actionId,
        CancellationToken cancellationToken)
    {
        var actor = User.FindFirstValue(ClaimTypes.Name) ?? "admin";
        return Ok(await intelligence.ApproveRemedialAsync(environmentId, actionId, actor, cancellationToken));
    }

    [HttpPost("remedial-actions/{actionId:guid}/execute")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<RemedialActionDto>> ExecuteRemedialAsync(
        Guid environmentId,
        Guid actionId,
        CancellationToken cancellationToken)
    {
        var actor = User.FindFirstValue(ClaimTypes.Name) ?? "admin";
        try
        {
            return Ok(await intelligence.ExecuteRemedialAsync(environmentId, actionId, actor, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { title = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { title = ex.Message });
        }
    }

    private bool IsBundleCallerAllowed()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return true;
        }

        var configuredKey = configuration["Tara:Intelligence:BundleApiKey"];
        if (string.IsNullOrWhiteSpace(configuredKey))
        {
            return false;
        }

        return Request.Headers.TryGetValue("X-Tara-Intelligence-Key", out var header) &&
               string.Equals(header.ToString(), configuredKey, StringComparison.Ordinal);
    }

    private async Task<AnalyticsSummaryDto> FetchAnalyticsSummaryAsync(CancellationToken cancellationToken)
    {
        var baseUri = configuration["Tara:Analytics:ProxyBaseUri"];
        if (string.IsNullOrWhiteSpace(baseUri))
        {
            return new AnalyticsSummaryDto("5m", 0, 0, 100, 0, 0, 0);
        }

        var client = httpClientFactory.CreateClient();
        var uri = new Uri(new Uri(baseUri.TrimEnd('/') + "/"), "ops/analytics/summary");
        try
        {
            return await client.GetFromJsonAsync<AnalyticsSummaryDto>(uri, cancellationToken)
                ?? new AnalyticsSummaryDto("5m", 0, 0, 100, 0, 0, 0);
        }
        catch (HttpRequestException)
        {
            return new AnalyticsSummaryDto("5m", 0, 0, 100, 0, 0, 0);
        }
    }
}