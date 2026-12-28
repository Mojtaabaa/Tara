using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Links;
using TARA.Contracts.Security;
using TARA.Persistence.Links;

namespace TARA.Management.API.Links;

public abstract class LinkL4ControllerBase(LinkTenantStore tenants) : LinkControllerBase(tenants)
{
    protected void RequireL4(string featureKey)
    {
        RequireFeature("Tara:Link:Enterprise:Enabled");
        RequireFeature(featureKey);
    }
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-enterprise-policies")]
public sealed class LinkEnterprisePoliciesController(
    LinkTenantStore tenants,
    LinkEnterprisePolicyService policies) : LinkL4ControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.TenantsManage)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkEnterprisePolicyDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:PoliciesEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await policies.ListPoliciesAsync(access, cancellationToken));
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.TenantsManage)]
    [ProducesResponseType(typeof(LinkEnterprisePolicyDto), StatusCodes.Status201Created)]
    public Task<IActionResult> CreateAsync(Guid environmentId, [FromBody] SaveLinkEnterprisePolicyRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:PoliciesEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var created = await policies.CreatePolicyAsync(access, request, cancellationToken);
            Response.Headers.ETag = created.ETag;
            return StatusCode(StatusCodes.Status201Created, created);
        });

    [HttpGet("effective")]
    [Authorize(Policy = LinkPolicies.TenantsManage)]
    [ProducesResponseType(typeof(LinkEnterprisePolicyDto), StatusCodes.Status200OK)]
    public Task<IActionResult> EffectiveAsync(Guid environmentId, [FromQuery] Guid? tenantId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:PoliciesEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await policies.GetEffectiveForAccessAsync(access, tenantId, cancellationToken));
        });

    [HttpGet("usage")]
    [Authorize(Policy = LinkPolicies.TenantsManage)]
    [ProducesResponseType(typeof(LinkQuotaUsageDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UsageAsync(Guid environmentId, [FromQuery] Guid? tenantId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:PoliciesEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await policies.GetUsageAsync(access, tenantId, cancellationToken));
        });

    [HttpGet("{policyId:guid}")]
    [Authorize(Policy = LinkPolicies.TenantsManage)]
    [ProducesResponseType(typeof(LinkEnterprisePolicyDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid policyId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:PoliciesEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await policies.GetPolicyAsync(access, policyId, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });

    [HttpPut("{policyId:guid}")]
    [Authorize(Policy = LinkPolicies.TenantsManage)]
    [ProducesResponseType(typeof(LinkEnterprisePolicyDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(Guid environmentId, Guid policyId, [FromBody] SaveLinkEnterprisePolicyRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:PoliciesEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var updated = await policies.UpdatePolicyAsync(access, policyId, request, ifMatch, cancellationToken);
            return OkWithEtag(updated, updated.ETag);
        });

    [HttpDelete("{policyId:guid}")]
    [Authorize(Policy = LinkPolicies.TenantsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteAsync(Guid environmentId, Guid policyId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:PoliciesEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await policies.DeletePolicyAsync(access, policyId, ifMatch, cancellationToken);
            return NoContent();
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-applications")]
public sealed class LinkApplicationsController(
    LinkTenantStore tenants,
    LinkEnterprisePolicyService policies) : LinkL4ControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkApplicationDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApplicationsEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await policies.ListApplicationsAsync(access, cancellationToken));
        });

    [HttpGet("{applicationId:guid}")]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(LinkApplicationDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid applicationId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApplicationsEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await policies.GetApplicationAsync(access, applicationId, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkApplicationDto), StatusCodes.Status201Created)]
    public Task<IActionResult> CreateAsync(Guid environmentId, [FromBody] SaveLinkApplicationRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApplicationsEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var created = await policies.CreateApplicationAsync(access, request, cancellationToken);
            Response.Headers.ETag = created.ETag;
            return StatusCode(StatusCodes.Status201Created, created);
        });

    [HttpPut("{applicationId:guid}")]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkApplicationDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(Guid environmentId, Guid applicationId, [FromBody] SaveLinkApplicationRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApplicationsEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var updated = await policies.UpdateApplicationAsync(access, applicationId, request, ifMatch, cancellationToken);
            return OkWithEtag(updated, updated.ETag);
        });

    [HttpDelete("{applicationId:guid}")]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteAsync(Guid environmentId, Guid applicationId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApplicationsEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await policies.DeleteApplicationAsync(access, applicationId, ifMatch, cancellationToken);
            return NoContent();
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/links/{{linkId:guid}}/ownership")]
public sealed class LinkOwnershipController(
    LinkTenantStore tenants,
    LinkEnterprisePolicyService policies) : LinkL4ControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(LinkOwnershipDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid linkId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Enterprise:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await policies.GetOwnershipAsync(access, linkId, cancellationToken));
        });

    [HttpPut]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkOwnershipDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(Guid environmentId, Guid linkId, [FromBody] UpdateLinkOwnershipRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Enterprise:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await policies.UpdateOwnershipAsync(access, linkId, request, ifMatch, cancellationToken));
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-api-consumers")]
public sealed class LinkApiConsumersController(
    LinkTenantStore tenants,
    LinkApiConsumerService consumers) : LinkL4ControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkApiConsumerDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApiConsumersEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await consumers.ListAsync(access, cancellationToken));
        });

    [HttpGet("{consumerId:guid}")]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(LinkApiConsumerDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid consumerId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApiConsumersEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await consumers.GetAsync(access, consumerId, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(LinkApiConsumerCreatedDto), StatusCodes.Status201Created)]
    public Task<IActionResult> CreateAsync(Guid environmentId, [FromBody] CreateLinkApiConsumerRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApiConsumersEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var created = await consumers.CreateAsync(access, request, cancellationToken);
            Response.Headers.ETag = created.Consumer.ETag;
            return StatusCode(StatusCodes.Status201Created, created);
        });

    [HttpPut("{consumerId:guid}")]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(LinkApiConsumerDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(Guid environmentId, Guid consumerId, [FromBody] UpdateLinkApiConsumerRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApiConsumersEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var updated = await consumers.UpdateAsync(access, consumerId, request, ifMatch, cancellationToken);
            return OkWithEtag(updated, updated.ETag);
        });

    [HttpPost("{consumerId:guid}/rotate")]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(LinkApiConsumerCreatedDto), StatusCodes.Status200OK)]
    public Task<IActionResult> RotateAsync(Guid environmentId, Guid consumerId, [FromBody] RotateLinkApiConsumerRequest? request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApiConsumersEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var rotated = await consumers.RotateAsync(access, consumerId, request ?? new RotateLinkApiConsumerRequest(), ifMatch, cancellationToken);
            Response.Headers.ETag = rotated.Consumer.ETag;
            return Ok(rotated);
        });

    [HttpPost("{consumerId:guid}/activate")]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(LinkApiConsumerDto), StatusCodes.Status200OK)]
    public Task<IActionResult> ActivateAsync(Guid environmentId, Guid consumerId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApiConsumersEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return OkWithEtag(await consumers.ActivateAsync(access, consumerId, ifMatch, cancellationToken), null);
        });

    [HttpPost("{consumerId:guid}/deactivate")]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(LinkApiConsumerDto), StatusCodes.Status200OK)]
    public Task<IActionResult> DeactivateAsync(Guid environmentId, Guid consumerId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApiConsumersEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return OkWithEtag(await consumers.DeactivateAsync(access, consumerId, ifMatch, cancellationToken), null);
        });

    [HttpPost("{consumerId:guid}/revoke")]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(LinkApiConsumerDto), StatusCodes.Status200OK)]
    public Task<IActionResult> RevokeAsync(Guid environmentId, Guid consumerId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApiConsumersEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return OkWithEtag(await consumers.RevokeAsync(access, consumerId, ifMatch, cancellationToken), null);
        });

    [HttpGet("{consumerId:guid}/usage")]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(LinkApiConsumerUsageDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UsageAsync(Guid environmentId, Guid consumerId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ApiConsumersEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await consumers.GetUsageAsync(access, consumerId, cancellationToken));
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-webhooks")]
public sealed class LinkWebhooksController(
    LinkTenantStore tenants,
    LinkWebhookService webhooks) : LinkL4ControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkWebhookSubscriptionDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:WebhooksEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await webhooks.ListSubscriptionsAsync(access, cancellationToken)); });

    [HttpGet("{subscriptionId:guid}")]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(typeof(LinkWebhookSubscriptionDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid subscriptionId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:WebhooksEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return OkWithEtag(await webhooks.GetSubscriptionAsync(access, subscriptionId, cancellationToken), null); });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(typeof(LinkWebhookSubscriptionCreatedDto), StatusCodes.Status201Created)]
    public Task<IActionResult> CreateAsync(Guid environmentId, [FromBody] SaveLinkWebhookSubscriptionRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:WebhooksEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var created = await webhooks.CreateSubscriptionAsync(access, request, cancellationToken);
            Response.Headers.ETag = created.Subscription.ETag;
            return StatusCode(StatusCodes.Status201Created, created);
        });

    [HttpPut("{subscriptionId:guid}")]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(typeof(LinkWebhookSubscriptionDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(Guid environmentId, Guid subscriptionId, [FromBody] SaveLinkWebhookSubscriptionRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:WebhooksEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var updated = await webhooks.UpdateSubscriptionAsync(access, subscriptionId, request, ifMatch, cancellationToken);
            return OkWithEtag(updated, updated.ETag);
        });

    [HttpDelete("{subscriptionId:guid}")]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteAsync(Guid environmentId, Guid subscriptionId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:WebhooksEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); await webhooks.DeleteSubscriptionAsync(access, subscriptionId, ifMatch, cancellationToken); return NoContent(); });

    [HttpPost("{subscriptionId:guid}/pause")]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(typeof(LinkWebhookSubscriptionDto), StatusCodes.Status200OK)]
    public Task<IActionResult> PauseAsync(Guid environmentId, Guid subscriptionId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:WebhooksEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return OkWithEtag(await webhooks.PauseAsync(access, subscriptionId, ifMatch, cancellationToken), null); });

    [HttpPost("{subscriptionId:guid}/resume")]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(typeof(LinkWebhookSubscriptionDto), StatusCodes.Status200OK)]
    public Task<IActionResult> ResumeAsync(Guid environmentId, Guid subscriptionId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:WebhooksEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return OkWithEtag(await webhooks.ResumeAsync(access, subscriptionId, ifMatch, cancellationToken), null); });

    [HttpPost("{subscriptionId:guid}/rotate-secret")]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(typeof(LinkWebhookSubscriptionCreatedDto), StatusCodes.Status200OK)]
    public Task<IActionResult> RotateSecretAsync(Guid environmentId, Guid subscriptionId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:WebhooksEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await webhooks.RotateSecretAsync(access, subscriptionId, ifMatch, cancellationToken)); });

    [HttpPost("{subscriptionId:guid}/test")]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(typeof(LinkWebhookTestResultDto), StatusCodes.Status200OK)]
    public Task<IActionResult> TestAsync(Guid environmentId, Guid subscriptionId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:WebhooksEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await webhooks.SendTestAsync(access, subscriptionId, ifMatch, cancellationToken)); });

    [HttpGet("deliveries")]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkWebhookDeliveryDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> DeliveriesAsync(Guid environmentId, [FromQuery] Guid? subscriptionId, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:WebhooksEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await webhooks.ListDeliveriesAsync(access, subscriptionId, status, page, pageSize, cancellationToken)); });

    [HttpGet("deliveries/{deliveryId:guid}")]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(typeof(LinkWebhookDeliveryDetailDto), StatusCodes.Status200OK)]
    public Task<IActionResult> DeliveryAsync(Guid environmentId, Guid deliveryId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:WebhooksEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await webhooks.GetDeliveryAsync(access, deliveryId, cancellationToken)); });

    [HttpPost("deliveries/{deliveryId:guid}/retry")]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(typeof(LinkWebhookDeliveryDto), StatusCodes.Status200OK)]
    public Task<IActionResult> RetryAsync(Guid environmentId, Guid deliveryId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:WebhooksEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await webhooks.RetryDeliveryAsync(access, deliveryId, cancellationToken)); });

    [HttpGet("stats")]
    [Authorize(Policy = LinkPolicies.WebhooksManage)]
    [ProducesResponseType(typeof(LinkWebhookStatsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> StatsAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:WebhooksEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await webhooks.GetStatsAsync(access, cancellationToken)); });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-campaigns")]
public sealed class LinkCampaignsController(
    LinkTenantStore tenants,
    LinkCampaignService campaigns) : LinkL4ControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.CampaignsManage)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkCampaignDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, [FromQuery] string? status, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:CampaignsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await campaigns.ListAsync(access, status, cancellationToken)); });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.CampaignsManage)]
    [ProducesResponseType(typeof(LinkCampaignDto), StatusCodes.Status201Created)]
    public Task<IActionResult> CreateAsync(Guid environmentId, [FromBody] SaveLinkCampaignRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:CampaignsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); var created = await campaigns.CreateAsync(access, request, cancellationToken); Response.Headers.ETag = created.ETag; return StatusCode(StatusCodes.Status201Created, created); });

    [HttpPost("utm/preview")]
    [Authorize(Policy = LinkPolicies.CampaignsManage)]
    [ProducesResponseType(typeof(LinkUtmPreviewResult), StatusCodes.Status200OK)]
    public Task<IActionResult> PreviewUtmAsync(Guid environmentId, [FromBody] LinkUtmPreviewRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:CampaignsEnabled"); _ = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(LinkCampaignService.PreviewUtm(request)); });

    [HttpGet("{campaignId:guid}")]
    [Authorize(Policy = LinkPolicies.CampaignsManage)]
    [ProducesResponseType(typeof(LinkCampaignDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid campaignId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:CampaignsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); var dto = await campaigns.GetAsync(access, campaignId, cancellationToken); return OkWithEtag(dto, dto.ETag); });

    [HttpPut("{campaignId:guid}")]
    [Authorize(Policy = LinkPolicies.CampaignsManage)]
    [ProducesResponseType(typeof(LinkCampaignDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(Guid environmentId, Guid campaignId, [FromBody] SaveLinkCampaignRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:CampaignsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); var updated = await campaigns.UpdateAsync(access, campaignId, request, ifMatch, cancellationToken); return OkWithEtag(updated, updated.ETag); });

    [HttpPost("{campaignId:guid}/duplicate")]
    [Authorize(Policy = LinkPolicies.CampaignsManage)]
    [ProducesResponseType(typeof(LinkCampaignDto), StatusCodes.Status201Created)]
    public Task<IActionResult> DuplicateAsync(Guid environmentId, Guid campaignId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:CampaignsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); var copy = await campaigns.DuplicateAsync(access, campaignId, cancellationToken); return StatusCode(StatusCodes.Status201Created, copy); });

    [HttpPost("{campaignId:guid}/{change}")]
    [Authorize(Policy = LinkPolicies.CampaignsManage)]
    [ProducesResponseType(typeof(LinkCampaignDto), StatusCodes.Status200OK)]
    public Task<IActionResult> StatusAsync(Guid environmentId, Guid campaignId, string change,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:CampaignsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); var updated = await campaigns.ChangeStatusAsync(access, campaignId, change, ifMatch, cancellationToken); return OkWithEtag(updated, updated.ETag); });

    [HttpGet("{campaignId:guid}/links")]
    [Authorize(Policy = LinkPolicies.CampaignsManage)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkCampaignLinkDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> LinksAsync(Guid environmentId, Guid campaignId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:CampaignsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await campaigns.ListLinksAsync(access, campaignId, cancellationToken)); });

    [HttpPost("{campaignId:guid}/links")]
    [Authorize(Policy = LinkPolicies.CampaignsManage)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkCampaignLinkDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> AttachLinksAsync(Guid environmentId, Guid campaignId, [FromBody] AttachCampaignLinksRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:CampaignsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await campaigns.AttachLinksAsync(access, campaignId, request, cancellationToken)); });

    [HttpDelete("{campaignId:guid}/links/{linkId:guid}")]
    [Authorize(Policy = LinkPolicies.CampaignsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DetachLinkAsync(Guid environmentId, Guid campaignId, Guid linkId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:CampaignsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); await campaigns.DetachLinkAsync(access, campaignId, linkId, cancellationToken); return NoContent(); });

    [HttpPost("{campaignId:guid}/utm/apply")]
    [Authorize(Policy = LinkPolicies.CampaignsManage)]
    [ProducesResponseType(typeof(LinkCampaignUtmApplyResultDto), StatusCodes.Status200OK)]
    public Task<IActionResult> ApplyUtmAsync(Guid environmentId, Guid campaignId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:CampaignsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(new LinkCampaignUtmApplyResultDto(await campaigns.ApplyDefaultUtmAsync(access, campaignId, cancellationToken))); });

    [HttpGet("{campaignId:guid}/analytics")]
    [Authorize(Policy = LinkPolicies.CampaignsManage)]
    [ProducesResponseType(typeof(LinkCampaignAnalyticsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> AnalyticsAsync(Guid environmentId, Guid campaignId, [FromQuery] DateTime? fromUtc, [FromQuery] DateTime? toUtc, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:CampaignsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await campaigns.GetAnalyticsAsync(access, campaignId, fromUtc, toUtc, cancellationToken)); });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-conversions")]
public sealed class LinkConversionsController(
    LinkTenantStore tenants,
    LinkCampaignService campaigns) : LinkL4ControllerBase(tenants)
{
    [HttpPost]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkGoalConversionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(LinkGoalConversionDto), StatusCodes.Status201Created)]
    public Task<IActionResult> CreateAsync(Guid environmentId, [FromBody] CreateLinkGoalConversionRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Enterprise:Enabled");
            RequireFeature("Tara:Link:Enterprise:ConversionsEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var (conversion, replayed) = await campaigns.RecordConversionAsync(access, request, cancellationToken);
            return StatusCode(replayed ? StatusCodes.Status200OK : StatusCodes.Status201Created, conversion);
        });

    [HttpGet]
    [Authorize(Policy = LinkPolicies.AnalyticsView)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkGoalConversionDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, [FromQuery] Guid? linkId, [FromQuery] Guid? campaignId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Enterprise:Enabled");
            RequireFeature("Tara:Link:Enterprise:ConversionsEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await campaigns.ListConversionsAsync(access, linkId, campaignId, page, pageSize, cancellationToken));
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-notification-rules")]
public sealed class LinkNotificationRulesController(
    LinkTenantStore tenants,
    LinkNotificationService notifications) : LinkL4ControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkNotificationRuleDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:NotificationsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await notifications.ListRulesAsync(access, cancellationToken)); });

    [HttpGet("{ruleId:guid}")]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(LinkNotificationRuleDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid ruleId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:NotificationsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); var dto = await notifications.GetRuleAsync(access, ruleId, cancellationToken); return OkWithEtag(dto, dto.ETag); });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(LinkNotificationRuleDto), StatusCodes.Status201Created)]
    public Task<IActionResult> CreateAsync(Guid environmentId, [FromBody] SaveLinkNotificationRuleRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:NotificationsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); var created = await notifications.CreateRuleAsync(access, request, cancellationToken); Response.Headers.ETag = created.ETag; return StatusCode(StatusCodes.Status201Created, created); });

    [HttpPut("{ruleId:guid}")]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(LinkNotificationRuleDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(Guid environmentId, Guid ruleId, [FromBody] SaveLinkNotificationRuleRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:NotificationsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); var updated = await notifications.UpdateRuleAsync(access, ruleId, request, ifMatch, cancellationToken); return OkWithEtag(updated, updated.ETag); });

    [HttpDelete("{ruleId:guid}")]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteAsync(Guid environmentId, Guid ruleId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:NotificationsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); await notifications.DeleteRuleAsync(access, ruleId, ifMatch, cancellationToken); return NoContent(); });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-notifications")]
public sealed class LinkNotificationsController(
    LinkTenantStore tenants,
    LinkNotificationService notifications) : LinkL4ControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.IntegrationsManage)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkNotificationDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, [FromQuery] string? status, [FromQuery] Guid? ruleId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:NotificationsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await notifications.ListNotificationsAsync(access, status, ruleId, page, pageSize, cancellationToken)); });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-scheduled-reports")]
public sealed class LinkScheduledReportsController(
    LinkTenantStore tenants,
    LinkScheduledReportService reports) : LinkL4ControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.AnalyticsView)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkScheduledReportDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:ScheduledReportsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await reports.ListAsync(access, cancellationToken)); });

    [HttpGet("{reportId:guid}")]
    [Authorize(Policy = LinkPolicies.AnalyticsView)]
    [ProducesResponseType(typeof(LinkScheduledReportDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid reportId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:ScheduledReportsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); var dto = await reports.GetAsync(access, reportId, cancellationToken); return OkWithEtag(dto, dto.ETag); });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.AnalyticsExport)]
    [ProducesResponseType(typeof(LinkScheduledReportDto), StatusCodes.Status201Created)]
    public Task<IActionResult> CreateAsync(Guid environmentId, [FromBody] SaveLinkScheduledReportRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:ScheduledReportsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); var created = await reports.CreateAsync(access, request, cancellationToken); Response.Headers.ETag = created.ETag; return StatusCode(StatusCodes.Status201Created, created); });

    [HttpPut("{reportId:guid}")]
    [Authorize(Policy = LinkPolicies.AnalyticsExport)]
    [ProducesResponseType(typeof(LinkScheduledReportDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(Guid environmentId, Guid reportId, [FromBody] SaveLinkScheduledReportRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:ScheduledReportsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); var updated = await reports.UpdateAsync(access, reportId, request, ifMatch, cancellationToken); return OkWithEtag(updated, updated.ETag); });

    [HttpPost("{reportId:guid}/pause")]
    [Authorize(Policy = LinkPolicies.AnalyticsExport)]
    [ProducesResponseType(typeof(LinkScheduledReportDto), StatusCodes.Status200OK)]
    public Task<IActionResult> PauseAsync(Guid environmentId, Guid reportId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:ScheduledReportsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await reports.SetPausedAsync(access, reportId, true, ifMatch, cancellationToken)); });

    [HttpPost("{reportId:guid}/resume")]
    [Authorize(Policy = LinkPolicies.AnalyticsExport)]
    [ProducesResponseType(typeof(LinkScheduledReportDto), StatusCodes.Status200OK)]
    public Task<IActionResult> ResumeAsync(Guid environmentId, Guid reportId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:ScheduledReportsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await reports.SetPausedAsync(access, reportId, false, ifMatch, cancellationToken)); });

    [HttpPost("{reportId:guid}/run")]
    [Authorize(Policy = LinkPolicies.AnalyticsExport)]
    [ProducesResponseType(typeof(LinkScheduledReportRunDto), StatusCodes.Status200OK)]
    public Task<IActionResult> RunAsync(Guid environmentId, Guid reportId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:ScheduledReportsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await reports.RunAsync(access, reportId, cancellationToken)); });

    [HttpGet("{reportId:guid}/runs")]
    [Authorize(Policy = LinkPolicies.AnalyticsView)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkScheduledReportRunDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> RunsAsync(Guid environmentId, Guid reportId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:ScheduledReportsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await reports.ListRunsAsync(access, reportId, page, pageSize, cancellationToken)); });

    [HttpGet("{reportId:guid}/runs/{runId:guid}/download")]
    [Authorize(Policy = LinkPolicies.AnalyticsExport)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public Task<IActionResult> DownloadAsync(Guid environmentId, Guid reportId, Guid runId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:ScheduledReportsEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var file = await reports.GetRunContentAsync(access, reportId, runId, cancellationToken);
            return File(file.Content, file.ContentType, file.FileName);
        });

    [HttpDelete("{reportId:guid}")]
    [Authorize(Policy = LinkPolicies.AnalyticsExport)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteAsync(Guid environmentId, Guid reportId, [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:ScheduledReportsEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); await reports.DeleteAsync(access, reportId, ifMatch, cancellationToken); return NoContent(); });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-enterprise")]
public sealed class LinkEnterpriseDashboardController(
    LinkTenantStore tenants,
    LinkEnterpriseDashboardService dashboard,
    LinkAutomationService automation,
    LinkWorkerLeaseService leases) : LinkL4ControllerBase(tenants)
{
    [HttpGet("dashboard")]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(LinkEnterpriseDashboardDto), StatusCodes.Status200OK)]
    public Task<IActionResult> DashboardAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:DashboardEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await dashboard.GetDashboardAsync(access, cancellationToken)); });

    [HttpGet("usage")]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(LinkQuotaUsageDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UsageAsync(Guid environmentId, [FromQuery] Guid? tenantId, CancellationToken cancellationToken) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:DashboardEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await dashboard.GetUsageAsync(access, tenantId, cancellationToken)); });

    [HttpGet("inactive-links")]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkInactiveLinkDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> InactiveAsync(Guid environmentId, [FromQuery] int days = 30, CancellationToken cancellationToken = default) =>
        RunAsync(async () => { RequireL4("Tara:Link:Enterprise:AutomationEnabled"); var access = await ResolveAccessAsync(environmentId, cancellationToken); return Ok(await automation.ListInactiveLinksAsync(access, days, cancellationToken)); });

    [HttpPost("automation/run")]
    [Authorize(Policy = LinkPolicies.TenantsManage)]
    [ProducesResponseType(typeof(LinkAutomationRunResultDto), StatusCodes.Status200OK)]
    public Task<IActionResult> AutomationRunAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireL4("Tara:Link:Enterprise:AutomationEnabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            if (access.IsTenantScoped)
                throw new LinkForbiddenException("Lifecycle automation is environment-scoped and cannot be run by a tenant-scoped caller.");
            var token = await leases.TryAcquireAsync("lifecycle-automation", environmentId.ToString("N"), TimeSpan.FromSeconds(180), cancellationToken);
            if (token is null)
                throw new LinkConflictException("Lifecycle automation is already running for this environment.", "automation_in_progress");
            try { return Ok(await automation.RunOnceAsync(environmentId, cancellationToken)); }
            finally { await leases.ReleaseAsync("lifecycle-automation", environmentId.ToString("N"), token.Value, CancellationToken.None); }
        });

    [HttpGet("info")]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(LinkEnterpriseFeatureInfoDto), StatusCodes.Status200OK)]
    public Task<IActionResult> InfoAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Enterprise:Enabled");
            _ = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(new LinkEnterpriseFeatureInfoDto(
                "L4",
                LinkEventCatalog.Supported,
                ["X-Tara-Event-Id", "X-Tara-Event-Type", "X-Tara-Delivery-Id", "X-Tara-Timestamp", "X-Tara-Signature"],
                "HMAC-SHA256",
                "{timestamp}.{eventId}.{payload}",
                ["Idempotency-Key"],
                ["TARA.Link.Client (.NET 10)", "tara-link-js (TypeScript)"]));
        });
}
