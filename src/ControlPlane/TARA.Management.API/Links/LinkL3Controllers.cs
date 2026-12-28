using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Links;
using TARA.Contracts.Security;
using TARA.Persistence.Links;

namespace TARA.Management.API.Links;

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/links/{{linkId:guid}}/destinations")]
public sealed class LinkDestinationsController(
    LinkTenantStore tenants,
    LinkDestinationService destinations,
    LinkHealthService health,
    LinkDestinationProbeRunner probeRunner,
    LinkEnterprisePolicyService policies) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkDestinationDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, Guid linkId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await destinations.ListAsync(access, linkId, cancellationToken));
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkDestinationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> CreateAsync(
        Guid environmentId, Guid linkId, [FromBody] CreateLinkDestinationRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var linkTenantId = await policies.GetLinkTenantIdAsync(environmentId, linkId, cancellationToken);
            await policies.EnsureDestinationAllowedAsync(access, linkTenantId ?? access.TenantId ?? Guid.Empty, request.TargetUrl, null, "routing", cancellationToken);
            var current = await destinations.ListAsync(access, linkId, cancellationToken);
            var maxDestinations = await policies.GetMaxDestinationsAsync(environmentId, linkTenantId, cancellationToken);
            if (current.Count >= maxDestinations) throw new LinkQuotaExceededException("max_destinations_per_link", maxDestinations, current.Count);
            var created = await destinations.CreateAsync(access, linkId, request, cancellationToken);
            if (!string.IsNullOrEmpty(created.ETag)) Response.Headers.ETag = created.ETag;
            return StatusCode(StatusCodes.Status201Created, created);
        });

    [HttpGet("{destinationId:guid}")]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(LinkDestinationDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(
        Guid environmentId, Guid linkId, Guid destinationId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await destinations.GetAsync(access, linkId, destinationId, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });

    [HttpPut("{destinationId:guid}")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkDestinationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> UpdateAsync(
        Guid environmentId, Guid linkId, Guid destinationId, [FromBody] UpdateLinkDestinationRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var updated = await destinations.UpdateAsync(access, linkId, destinationId, request, ifMatch, cancellationToken);
            return OkWithEtag(updated, updated.ETag);
        });

    [HttpDelete("{destinationId:guid}")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteAsync(
        Guid environmentId, Guid linkId, Guid destinationId, [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await destinations.DeleteAsync(access, linkId, destinationId, ifMatch, cancellationToken);
            return NoContent();
        });

    [HttpGet("{destinationId:guid}/health")]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(LinkDestinationHealthDto), StatusCodes.Status200OK)]
    public Task<IActionResult> HealthAsync(
        Guid environmentId, Guid linkId, Guid destinationId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await health.GetDestinationHealthAsync(access, linkId, destinationId, cancellationToken));
        });

    [HttpGet("{destinationId:guid}/health/history")]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkDestinationHealthHistoryDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> HealthHistoryAsync(
        Guid environmentId, Guid linkId, Guid destinationId, [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await health.GetHealthHistoryAsync(access, linkId, destinationId, limit, cancellationToken));
        });

    [HttpPost("{destinationId:guid}/health/probe")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkDestinationHealthDto), StatusCodes.Status200OK)]
    public Task<IActionResult> ProbeAsync(
        Guid environmentId, Guid linkId, Guid destinationId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            RequireFeature("Tara:Link:Health:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            _ = await health.GetDestinationHealthAsync(access, linkId, destinationId, cancellationToken);
            var dto = await probeRunner.ProbeAndRecordAsync(destinationId, true, cancellationToken);
            return Ok(dto);
        });

    [HttpPost("{destinationId:guid}/health/override")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkDestinationHealthDto), StatusCodes.Status200OK)]
    public Task<IActionResult> OverrideAsync(
        Guid environmentId, Guid linkId, Guid destinationId, [FromBody] LinkHealthOverrideRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            RequireFeature("Tara:Link:Health:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await health.OverrideHealthAsync(access, linkId, destinationId, request, cancellationToken));
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/links/{{linkId:guid}}/routing-policy")]
public sealed class LinkRoutingPolicyController(LinkTenantStore tenants, LinkDestinationService destinations) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(LinkRoutingPolicyDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid linkId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await destinations.GetPolicyAsync(access, linkId, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });

    [HttpPut]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkRoutingPolicyDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(
        Guid environmentId, Guid linkId, [FromBody] UpdateLinkRoutingPolicyRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var updated = await destinations.UpdatePolicyAsync(access, linkId, request, ifMatch, cancellationToken);
            return OkWithEtag(updated, updated.ETag);
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/links/{{linkId:guid}}/routing-rules")]
public sealed class LinkRoutingRulesController(LinkTenantStore tenants, LinkRoutingRuleService rules, LinkEnterprisePolicyService policies) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkRoutingRuleDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, Guid linkId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await rules.ListAsync(access, linkId, cancellationToken));
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkRoutingRuleDto), StatusCodes.Status201Created)]
    public Task<IActionResult> CreateAsync(
        Guid environmentId, Guid linkId, [FromBody] SaveLinkRoutingRuleRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var linkTenantId = await policies.GetLinkTenantIdAsync(environmentId, linkId, cancellationToken);
            var currentRules = await rules.ListAsync(access, linkId, cancellationToken);
            var maxRules = await policies.GetMaxRulesAsync(environmentId, linkTenantId, cancellationToken);
            if (currentRules.Count >= maxRules) throw new LinkQuotaExceededException("max_rules_per_link", maxRules, currentRules.Count);
            var created = await rules.CreateAsync(access, linkId, request, cancellationToken);
            if (!string.IsNullOrEmpty(created.ETag)) Response.Headers.ETag = created.ETag;
            return StatusCode(StatusCodes.Status201Created, created);
        });

    [HttpGet("{ruleId:guid}")]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(LinkRoutingRuleDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid linkId, Guid ruleId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await rules.GetAsync(access, linkId, ruleId, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });

    [HttpPut("{ruleId:guid}")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkRoutingRuleDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(
        Guid environmentId, Guid linkId, Guid ruleId, [FromBody] SaveLinkRoutingRuleRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var updated = await rules.UpdateAsync(access, linkId, ruleId, request, ifMatch, cancellationToken);
            return OkWithEtag(updated, updated.ETag);
        });

    [HttpDelete("{ruleId:guid}")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteAsync(
        Guid environmentId, Guid linkId, Guid ruleId, [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await rules.DeleteAsync(access, linkId, ruleId, ifMatch, cancellationToken);
            return NoContent();
        });

    [HttpPost("reorder")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkRoutingRuleDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ReorderAsync(
        Guid environmentId, Guid linkId, [FromBody] ReorderLinkRoutingRulesRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await rules.ReorderAsync(access, linkId, request, cancellationToken));
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/links/{{linkId:guid}}/experiments")]
public sealed class LinkExperimentsController(
    LinkTenantStore tenants,
    LinkExperimentService experiments) : LinkControllerBase(tenants)
{
    private void RequireExperimentFeature()
    {
        RequireFeature("Tara:Link:Routing:Enabled");
        RequireFeature("Tara:Link:Routing:ExperimentsEnabled");
    }

    [HttpGet]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkExperimentDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, Guid linkId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireExperimentFeature();
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await experiments.ListAsync(access, linkId, cancellationToken));
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkExperimentDto), StatusCodes.Status201Created)]
    public Task<IActionResult> CreateAsync(
        Guid environmentId, Guid linkId, [FromBody] SaveLinkExperimentRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireExperimentFeature();
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var created = await experiments.CreateAsync(access, linkId, request, cancellationToken);
            if (!string.IsNullOrEmpty(created.ETag)) Response.Headers.ETag = created.ETag;
            return StatusCode(StatusCodes.Status201Created, created);
        });

    [HttpGet("{experimentId:guid}")]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(LinkExperimentDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(
        Guid environmentId, Guid linkId, Guid experimentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireExperimentFeature();
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await experiments.GetAsync(access, linkId, experimentId, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });

    [HttpPut("{experimentId:guid}")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkExperimentDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(
        Guid environmentId, Guid linkId, Guid experimentId, [FromBody] SaveLinkExperimentRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireExperimentFeature();
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var updated = await experiments.UpdateAsync(access, linkId, experimentId, request, ifMatch, cancellationToken);
            return OkWithEtag(updated, updated.ETag);
        });

    [HttpDelete("{experimentId:guid}")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteAsync(
        Guid environmentId, Guid linkId, Guid experimentId, [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireExperimentFeature();
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await experiments.DeleteAsync(access, linkId, experimentId, ifMatch, cancellationToken);
            return NoContent();
        });

    [HttpPost("{experimentId:guid}/{transition}")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkExperimentDto), StatusCodes.Status200OK)]
    public Task<IActionResult> StatusAsync(
        Guid environmentId, Guid linkId, Guid experimentId, string transition,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireExperimentFeature();
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await experiments.ChangeStatusAsync(access, linkId, experimentId, transition, cancellationToken));
        });

    [HttpPost("{experimentId:guid}/winner")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkExperimentDto), StatusCodes.Status200OK)]
    public Task<IActionResult> WinnerAsync(
        Guid environmentId, Guid linkId, Guid experimentId, [FromBody] LinkExperimentWinnerRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireExperimentFeature();
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await experiments.SelectWinnerAsync(access, linkId, experimentId, request.VariantId, cancellationToken));
        });

    [HttpGet("{experimentId:guid}/analytics")]
    [Authorize(Policy = LinkPolicies.AnalyticsView)]
    [ProducesResponseType(typeof(LinkExperimentAnalyticsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> AnalyticsAsync(
        Guid environmentId, Guid linkId, Guid experimentId,
        [FromQuery] DateTime? fromUtc = null, [FromQuery] DateTime? toUtc = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            RequireExperimentFeature();
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await experiments.GetAnalyticsAsync(access, linkId, experimentId, fromUtc, toUtc, cancellationToken));
        });

    [HttpPost("{experimentId:guid}/conversions")]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkConversionEventDto), StatusCodes.Status201Created)]
    public Task<IActionResult> ConversionAsync(
        Guid environmentId, Guid linkId, Guid experimentId, [FromBody] CreateConversionEventRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireExperimentFeature();
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await experiments.RecordConversionAsync(access, linkId, experimentId, request, cancellationToken);
            return StatusCode(dto.Duplicate ? StatusCodes.Status200OK : StatusCodes.Status201Created, dto);
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-health-policies")]
public sealed class LinkHealthPoliciesController(LinkTenantStore tenants, LinkHealthService health) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkHealthCheckPolicyDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await health.ListPoliciesAsync(access, cancellationToken));
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkHealthCheckPolicyDto), StatusCodes.Status201Created)]
    public Task<IActionResult> CreateAsync(
        Guid environmentId, [FromBody] SaveLinkHealthCheckPolicyRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            RequireFeature("Tara:Link:Health:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var created = await health.CreatePolicyAsync(access, request, cancellationToken);
            if (!string.IsNullOrEmpty(created.ETag)) Response.Headers.ETag = created.ETag;
            return StatusCode(StatusCodes.Status201Created, created);
        });

    [HttpGet("{policyId:guid}")]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(LinkHealthCheckPolicyDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid policyId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await health.GetPolicyAsync(access, policyId, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });

    [HttpPut("{policyId:guid}")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(typeof(LinkHealthCheckPolicyDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(
        Guid environmentId, Guid policyId, [FromBody] SaveLinkHealthCheckPolicyRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            RequireFeature("Tara:Link:Health:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var updated = await health.UpdatePolicyAsync(access, policyId, request, ifMatch, cancellationToken);
            return OkWithEtag(updated, updated.ETag);
        });

    [HttpDelete("{policyId:guid}")]
    [Authorize(Policy = LinkPolicies.RoutingManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteAsync(
        Guid environmentId, Guid policyId, [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            RequireFeature("Tara:Link:Health:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await health.DeletePolicyAsync(access, policyId, ifMatch, cancellationToken);
            return NoContent();
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-routing")]
public sealed class LinkRoutingController(
    LinkTenantStore tenants,
    LinkRoutingSimulatorService simulator,
    LinkRoutingTraceService traces,
    LinkHealthService health,
    LinkSnapshotCompiler compiler) : LinkControllerBase(tenants)
{
    [HttpPost("simulate")]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(LinkRoutingSimulationResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> SimulateAsync(
        Guid environmentId, [FromBody] LinkRoutingSimulationRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await simulator.SimulateAsync(access, request, cancellationToken));
        });

    [HttpGet("traces")]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkRoutingTraceDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> TracesAsync(
        Guid environmentId,
        [FromQuery] Guid? linkId = null,
        [FromQuery] DateTime? fromUtc = null,
        [FromQuery] DateTime? toUtc = null,
        [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await traces.ListTracesAsync(access, linkId, fromUtc, toUtc, limit, cancellationToken));
        });

    [HttpGet("history")]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkRoutingHistoryDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> HistoryAsync(
        Guid environmentId,
        [FromQuery] Guid? linkId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await traces.ListHistoryAsync(access, linkId, page, pageSize, cancellationToken));
        });

    [HttpGet("health/overview")]
    [Authorize(Policy = LinkPolicies.RoutingView)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkDestinationHealthOverviewDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> HealthOverviewAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await health.GetOverviewAsync(access, cancellationToken));
        });

    [HttpPost("validate")]
    [Authorize(Policy = LinkPolicies.RoutingPublish)]
    [ProducesResponseType(typeof(LinkRoutingValidationResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> ValidateAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Routing:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var document = await compiler.CompileDocumentAsync(access.EnvironmentId, cancellationToken);
            return Ok(new LinkRoutingValidationResponse(true, document.Links.Count, "Routing configuration is valid."));
        });
}
