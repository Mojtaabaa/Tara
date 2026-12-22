using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Intelligence;
using TARA.Contracts.Release;
using TARA.Contracts.Security;
using TARA.Intelligence;
using TARA.Persistence.Intelligence;

namespace TARA.Management.API.Controllers;

/// <summary>P5-05 — read-only MCP-style surface on Control Plane (no LLM on request path).</summary>
[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/mcp")]
public sealed class IntelligenceMcpController(
    IntelligenceAdminService intelligence,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory) : ControllerBase
{
    private static readonly IReadOnlyList<McpToolDescriptorDto> Tools =
    [
        new("get_intelligence_settings", "Current adaptive/shadow/kill-switch settings.", true),
        new("get_capacity_suggestions", "Rule-based capacity suggestions from proxy analytics.", true),
        new("run_rca_rules", "Rule-based root-cause hints (redacted, no generative model).", true),
        new("list_remedial_actions", "Recent remedial actions (read-only).", true),
    ];

    [HttpGet("tools")]
    public ActionResult<IReadOnlyList<McpToolDescriptorDto>> ListTools() => Ok(Tools);

    [HttpPost("invoke")]
    public async Task<ActionResult<McpInvokeResultDto>> InvokeAsync(
        Guid environmentId,
        [FromBody] McpInvokeRequestDto request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ToolName))
        {
            return BadRequest(new { title = "ToolName is required." });
        }

        object? payload = request.ToolName.ToLowerInvariant() switch
        {
            "get_intelligence_settings" => await intelligence.GetSettingsAsync(environmentId, cancellationToken),
            "get_capacity_suggestions" => await intelligence.GetSuggestionsAsync(
                environmentId,
                await FetchSummaryAsync(cancellationToken),
                cancellationToken),
            "run_rca_rules" => intelligence.AnalyzeRca(new RcaRequestDto(
                IntelligenceRedactor.Redact(request.Arguments?.GetValueOrDefault("symptom")),
                null,
                null,
                null)),
            "list_remedial_actions" => await intelligence.ListRemedialAsync(environmentId, cancellationToken),
            _ => null,
        };

        if (payload is null)
        {
            return NotFound(new { title = "Unknown MCP tool." });
        }

        return Ok(new McpInvokeResultDto(
            request.ToolName,
            payload,
            "Secrets redacted; Control Plane read-only tool."));
    }

    private async Task<AnalyticsSummaryDto> FetchSummaryAsync(CancellationToken cancellationToken)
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