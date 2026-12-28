using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TARA.Contracts;
using TARA.Contracts.Links;
using TARA.Contracts.Security;
using TARA.Management.API.Security;
using TARA.Persistence.Links;

namespace TARA.Management.API.Links;

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/links")]
public sealed class LinksController(LinkTenantStore tenants, LinkService links, LinkEnterprisePolicyService policies) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(PagedResult<LinkListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> ListAsync(
        Guid environmentId,
        [FromQuery] string? q,
        [FromQuery] string? status,
        [FromQuery] Guid? domainId,
        [FromQuery] Guid? categoryId,
        [FromQuery] Guid? tagId,
        [FromQuery] Guid? tenantId,
        [FromQuery] Guid? applicationId,
        [FromQuery] string? owner,
        [FromQuery] Guid? campaignId,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var result = await links.ListAsync(
                access,
                new LinkListQuery(q, status, domainId, categoryId, tagId, tenantId, fromUtc, toUtc, sortBy, sortDir, page, pageSize, applicationId, owner, campaignId),
                cancellationToken);
            return Ok(result);
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.Create)]
    [ProducesResponseType(typeof(LinkDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(LinkDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> CreateAsync(
        Guid environmentId,
        [FromBody] CreateLinkRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var tenantForPolicy = access.IsTenantScoped ? access.TenantId : request.TenantId;
            var outcome = await policies.ExecuteWithQuotaLockAsync(environmentId, tenantForPolicy, async () =>
            {
                var effectiveRequest = await policies.ApplyCreateDefaultsAsync(access, request, cancellationToken);
                await policies.EnsureCanCreateLinkAsync(access, effectiveRequest, cancellationToken);
                var created = await links.CreateAsync(access, effectiveRequest, idempotencyKey, cancellationToken);
                if (!created.Replayed)
                    await policies.RecordLinkCreatedAsync(access, tenantForPolicy, cancellationToken);
                return created;
            }, cancellationToken);
            if (!string.IsNullOrEmpty(outcome.Link.ETag))
                Response.Headers.ETag = outcome.Link.ETag;
            return StatusCode(outcome.Replayed ? StatusCodes.Status200OK : StatusCodes.Status201Created, outcome.Link);
        });

    [HttpGet("{linkId:guid}")]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(LinkDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid linkId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var link = await links.GetAsync(access, linkId, cancellationToken);
            return OkWithEtag(link, link.ETag);
        });

    [HttpPut("{linkId:guid}")]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> UpdateAsync(
        Guid environmentId,
        Guid linkId,
        [FromBody] UpdateLinkRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var existing = await links.GetAsync(access, linkId, cancellationToken);
            await policies.EnsureLinkUpdateAsync(access, existing.TenantId, existing.ValidFromUtc, request, cancellationToken);
            var link = await links.UpdateAsync(access, linkId, request, ifMatch, cancellationToken);
            return OkWithEtag(link, link.ETag);
        });

    [HttpDelete("{linkId:guid}")]
    [Authorize(Policy = LinkPolicies.Delete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> DeleteAsync(
        Guid environmentId,
        Guid linkId,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await links.DeleteAsync(access, linkId, ifMatch, cancellationToken);
            return NoContent();
        });

    [HttpPost("{linkId:guid}/enable")]
    [Authorize(Policy = LinkPolicies.Enable)]
    [ProducesResponseType(typeof(LinkDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> EnableAsync(
        Guid environmentId,
        Guid linkId,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var link = await links.SetEnabledAsync(access, linkId, true, ifMatch, cancellationToken);
            return OkWithEtag(link, link.ETag);
        });

    [HttpPost("{linkId:guid}/disable")]
    [Authorize(Policy = LinkPolicies.Disable)]
    [ProducesResponseType(typeof(LinkDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> DisableAsync(
        Guid environmentId,
        Guid linkId,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var link = await links.SetEnabledAsync(access, linkId, false, ifMatch, cancellationToken);
            return OkWithEtag(link, link.ETag);
        });

    [HttpPost("{linkId:guid}/restore")]
    [Authorize(Policy = LinkPolicies.Restore)]
    [ProducesResponseType(typeof(LinkDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> RestoreAsync(Guid environmentId, Guid linkId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var link = await links.RestoreAsync(access, linkId, cancellationToken);
            return OkWithEtag(link, link.ETag);
        });

    [HttpPost("{linkId:guid}/purge")]
    [Authorize(Policy = LinkPolicies.Purge)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> PurgeAsync(Guid environmentId, Guid linkId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await links.PurgeAsync(access, linkId, cancellationToken);
            return NoContent();
        });

    [HttpPost("{linkId:guid}/duplicate")]
    [Authorize(Policy = LinkPolicies.Create)]
    [ProducesResponseType(typeof(LinkDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> DuplicateAsync(
        Guid environmentId,
        Guid linkId,
        [FromBody] DuplicateLinkRequest? request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var link = await links.DuplicateAsync(access, linkId, request, cancellationToken);
            if (!string.IsNullOrEmpty(link.ETag))
                Response.Headers.ETag = link.ETag;
            return StatusCode(StatusCodes.Status201Created, link);
        });

    [HttpPost("bulk/enable")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(BulkOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> BulkEnableAsync(
        Guid environmentId,
        [FromBody] BulkLinkIdsRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await links.BulkSetEnabledAsync(access, request, true, cancellationToken));
        });

    [HttpPost("bulk/disable")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(BulkOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> BulkDisableAsync(
        Guid environmentId,
        [FromBody] BulkLinkIdsRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await links.BulkSetEnabledAsync(access, request, false, cancellationToken));
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-domains")]
public sealed class LinkDomainsController(LinkTenantStore tenants, LinkDomainService domains, LinkEnterprisePolicyService policies) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.DomainsView)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkDomainDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await domains.ListAsync(access, cancellationToken));
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.DomainsManage)]
    [ProducesResponseType(typeof(LinkDomainDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> CreateAsync(
        Guid environmentId,
        [FromBody] CreateLinkDomainRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var domainTenant = access.IsTenantScoped ? access.TenantId : request.TenantId;
            var created = await policies.ExecuteWithQuotaLockAsync(environmentId, domainTenant, async () =>
            {
                await policies.EnsureCustomDomainAllowedAsync(access, domainTenant, cancellationToken);
                return await domains.CreateAsync(access, request, cancellationToken);
            }, cancellationToken);
            if (!string.IsNullOrEmpty(created.ETag))
                Response.Headers.ETag = created.ETag;
            return StatusCode(StatusCodes.Status201Created, created);
        });

    [HttpPut("{domainId:guid}")]
    [Authorize(Policy = LinkPolicies.DomainsManage)]
    [ProducesResponseType(typeof(LinkDomainDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> UpdateAsync(
        Guid environmentId,
        Guid domainId,
        [FromBody] UpdateLinkDomainRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var updated = await domains.UpdateAsync(access, domainId, request, ifMatch, cancellationToken);
            return OkWithEtag(updated, updated.ETag);
        });

    [HttpDelete("{domainId:guid}")]
    [Authorize(Policy = LinkPolicies.DomainsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> DeleteAsync(
        Guid environmentId,
        Guid domainId,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await domains.DeleteAsync(access, domainId, ifMatch, cancellationToken);
            return NoContent();
        });

    [HttpPost("{domainId:guid}/verify")]
    [Authorize(Policy = LinkPolicies.DomainsVerify)]
    [ProducesResponseType(typeof(LinkDomainDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> VerifyAsync(
        Guid environmentId,
        Guid domainId,
        [FromBody] VerifyLinkDomainRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var verified = await domains.VerifyAsync(access, domainId, request, cancellationToken);
            return OkWithEtag(verified, verified.ETag);
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-categories")]
public sealed class LinkCategoriesController(LinkTenantStore tenants, LinkTaxonomyService taxonomy) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkCategoryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await taxonomy.ListCategoriesAsync(access, cancellationToken));
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkCategoryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> CreateAsync(
        Guid environmentId,
        [FromBody] UpsertLinkCategoryRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, await taxonomy.CreateCategoryAsync(access, request, cancellationToken));
        });

    [HttpPut("{categoryId:guid}")]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkCategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> UpdateAsync(
        Guid environmentId,
        Guid categoryId,
        [FromBody] UpsertLinkCategoryRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await taxonomy.UpdateCategoryAsync(access, categoryId, request, cancellationToken));
        });

    [HttpDelete("{categoryId:guid}")]
    [Authorize(Policy = LinkPolicies.Delete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> DeleteAsync(Guid environmentId, Guid categoryId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await taxonomy.DeleteCategoryAsync(access, categoryId, cancellationToken);
            return NoContent();
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-tags")]
public sealed class LinkTagsController(LinkTenantStore tenants, LinkTaxonomyService taxonomy) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkTagDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await taxonomy.ListTagsAsync(access, cancellationToken));
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkTagDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> CreateAsync(
        Guid environmentId,
        [FromBody] UpsertLinkTagRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, await taxonomy.CreateTagAsync(access, request, cancellationToken));
        });

    [HttpDelete("{tagId:guid}")]
    [Authorize(Policy = LinkPolicies.Delete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> DeleteAsync(Guid environmentId, Guid tagId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await taxonomy.DeleteTagAsync(access, tagId, cancellationToken);
            return NoContent();
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-settings")]
public sealed class LinkSettingsController(LinkTenantStore tenants, LinkSettingsService settings) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(LinkSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> GetAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var settingsDto = await settings.GetAsync(environmentId, cancellationToken);
            return OkWithEtag(settingsDto, settingsDto.ETag);
        });

    [HttpPut]
    [Authorize(Policy = LinkPolicies.SettingsManage)]
    [ProducesResponseType(typeof(LinkSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> UpdateAsync(
        Guid environmentId,
        [FromBody] UpdateLinkSettingsRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var updated = await settings.UpdateAsync(environmentId, request, ifMatch, cancellationToken);
            return OkWithEtag(updated, updated.ETag);
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-analytics")]
public sealed class LinkAnalyticsController(LinkTenantStore tenants, LinkAnalyticsService analytics) : LinkControllerBase(tenants)
{
    [HttpGet("summary")]
    [Authorize(Policy = LinkPolicies.AnalyticsView)]
    [ProducesResponseType(typeof(LinkAnalyticsSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> SummaryAsync(
        Guid environmentId,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] Guid? domainId,
        [FromQuery] Guid? categoryId,
        [FromQuery] Guid? tagId,
        [FromQuery] Guid? tenantId,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await analytics.GetSummaryAsync(access, fromUtc, toUtc, domainId, categoryId, tagId, tenantId, cancellationToken));
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/links/{{linkId:guid}}/analytics")]
public sealed class LinkAnalyticsByLinkController(LinkTenantStore tenants, LinkAnalyticsService analytics) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.AnalyticsView)]
    [ProducesResponseType(typeof(LinkAnalyticsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> GetAsync(
        Guid environmentId,
        Guid linkId,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await analytics.GetLinkAnalyticsAsync(access, linkId, fromUtc, toUtc, cancellationToken));
        });
}

[ApiController]
[Authorize]
[Route($"{ApiRoutes.ManagementApiBase}/link-capabilities")]
public sealed class LinkCapabilitiesController(IConfiguration configuration) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = TaraPolicies.Viewer)]
    [ProducesResponseType(typeof(LinkCapabilitiesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public IActionResult Get()
    {
        var enabled = configuration.GetValue("Tara:Link:Enabled", false);
        var permissions = LinkControllerScope.PermissionsFor(User);
        var features = new Dictionary<string, bool>
        {
            ["qr"] = configuration.GetValue("Tara:Link:Qr:Enabled", false),
            ["password"] = configuration.GetValue("Tara:Link:Password:Enabled", false),
            ["usage"] = configuration.GetValue("Tara:Link:Usage:Enabled", false),
            ["accessPolicy"] = configuration.GetValue("Tara:Link:AccessPolicy:Enabled", false),
            ["botDetection"] = configuration.GetValue("Tara:Link:BotDetection:Enabled", false),
            ["geoIp"] = configuration.GetValue("Tara:Link:GeoIp:Enabled", false),
            ["bulk"] = configuration.GetValue("Tara:Link:Bulk:Enabled", false),
            ["analyticsRabbitMq"] = configuration.GetValue("Tara:Link:Analytics:RabbitMq:Enabled", false),
            ["retention"] = configuration.GetValue("Tara:Link:Retention:Enabled", true),
            ["cache"] = configuration.GetValue("Tara:Link:Cache:Enabled", false),
            ["distributedRateLimit"] = configuration.GetValue("Tara:Link:RateLimit:Distributed:Enabled", false),
            ["routing"] = configuration.GetValue("Tara:Link:Routing:Enabled", false),
            ["routingExperiments"] = configuration.GetValue("Tara:Link:Routing:ExperimentsEnabled", false),
            ["routingHealth"] = configuration.GetValue("Tara:Link:Health:Enabled", false),
            ["enterprise"] = configuration.GetValue("Tara:Link:Enterprise:Enabled", false),
            ["enterprisePolicies"] = configuration.GetValue("Tara:Link:Enterprise:Enabled", false) && configuration.GetValue("Tara:Link:Enterprise:PoliciesEnabled", false),
            ["applications"] = configuration.GetValue("Tara:Link:Enterprise:Enabled", false) && configuration.GetValue("Tara:Link:Enterprise:ApplicationsEnabled", false),
            ["apiConsumers"] = configuration.GetValue("Tara:Link:Enterprise:Enabled", false) && configuration.GetValue("Tara:Link:Enterprise:ApiConsumersEnabled", false),
            ["webhooks"] = configuration.GetValue("Tara:Link:Enterprise:Enabled", false) && configuration.GetValue("Tara:Link:Enterprise:WebhooksEnabled", false),
            ["campaigns"] = configuration.GetValue("Tara:Link:Enterprise:Enabled", false) && configuration.GetValue("Tara:Link:Enterprise:CampaignsEnabled", false),
            ["conversions"] = configuration.GetValue("Tara:Link:Enterprise:Enabled", false) && configuration.GetValue("Tara:Link:Enterprise:ConversionsEnabled", false),
            ["notifications"] = configuration.GetValue("Tara:Link:Enterprise:Enabled", false) && configuration.GetValue("Tara:Link:Enterprise:NotificationsEnabled", false),
            ["scheduledReports"] = configuration.GetValue("Tara:Link:Enterprise:Enabled", false) && configuration.GetValue("Tara:Link:Enterprise:ScheduledReportsEnabled", false),
            ["enterpriseDashboard"] = configuration.GetValue("Tara:Link:Enterprise:Enabled", false) && configuration.GetValue("Tara:Link:Enterprise:DashboardEnabled", false),
            ["automation"] = configuration.GetValue("Tara:Link:Enterprise:Enabled", false) && configuration.GetValue("Tara:Link:Enterprise:AutomationEnabled", false),
        };
        return Ok(new LinkCapabilitiesDto(enabled, permissions, features));
    }
}

[ApiController]
[Route($"{ApiRoutes.ManagementApiBase}/link-analytics/ingest")]
public sealed class LinkAnalyticsIngestController(
    IConfiguration configuration,
    LinkAnalyticsService analytics,
    LinkAnalyticsPipeline pipeline) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LinkAnalyticsIngestAcceptedDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> PostAsync(
        [FromBody] LinkAnalyticsIngestRequest request,
        [FromHeader(Name = "X-Tara-Link-Ingest-Key")] string? ingestKey,
        CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("Tara:Link:Enabled", false) ||
            !configuration.GetValue("Tara:Link:Analytics:Enabled", true))
            return NotFound();

        var expected = configuration["Tara:Link:Analytics:IngestApiKey"];
        if (string.IsNullOrWhiteSpace(expected))
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Analytics ingestion is not configured.",
            });

        if (string.IsNullOrWhiteSpace(ingestKey) ||
            !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(ingestKey),
                System.Text.Encoding.UTF8.GetBytes(expected)))
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Invalid analytics ingestion key.",
            });
        }

        try
        {
            if (configuration.GetValue("Tara:Link:Analytics:RabbitMq:Enabled", false))
            {
                if (!pipeline.TryEnqueue(request, out var enqueued))
                {
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
                    {
                        Status = StatusCodes.Status503ServiceUnavailable,
                        Title = "Analytics ingestion buffer is full.",
                    });
                }

                return Accepted(new LinkAnalyticsIngestAcceptedDto(enqueued));
            }

            var accepted = await analytics.IngestAsync(request, cancellationToken);
            return Accepted(new LinkAnalyticsIngestAcceptedDto(accepted));
        }
        catch (LinkValidationException ex)
        {
            var details = new ValidationProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Validation failed",
            };
            details.Errors["events"] = ex.Errors.ToArray();
            return BadRequest(details);
        }
        catch (LinkNotFoundException ex)
        {
            return NotFound(new ProblemDetails { Status = 404, Title = ex.Message });
        }
    }
}
