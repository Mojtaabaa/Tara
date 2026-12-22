using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Gateway;
using TARA.Contracts.Security;
using TARA.Management.API.Security;
using TARA.Persistence.Gateway;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/gateway")]
public sealed class GatewayPoliciesController(GatewayAdminService gateway) : ControllerBase
{
    [HttpGet("security-policies")]
    public async Task<ActionResult<IReadOnlyList<GatewaySecurityPolicyDto>>> ListSecurityAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await gateway.ListSecurityPoliciesAsync(environmentId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    [HttpPut("security-policies")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<GatewaySecurityPolicyDto>> UpsertSecurityAsync(
        Guid environmentId,
        [FromBody] UpsertGatewaySecurityPolicyRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await gateway.UpsertSecurityPolicyAsync(environmentId, request, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    [HttpGet("traffic-policies")]
    public async Task<ActionResult<IReadOnlyList<GatewayTrafficPolicyDto>>> ListTrafficAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        try
        {
            var (_, tenantId) = await GatewayControllerScope.ResolveAsync(gateway, environmentId, User, cancellationToken);
            return Ok(await gateway.ListTrafficPoliciesAsync(environmentId, cancellationToken, tenantId));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    [HttpPut("traffic-policies")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<GatewayTrafficPolicyDto>> UpsertTrafficAsync(
        Guid environmentId,
        [FromBody] UpsertGatewayTrafficPolicyRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await gateway.UpsertTrafficPolicyAsync(environmentId, request, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    [HttpGet("api-keys")]
    [Authorize(Policy = TaraPolicies.TenantGateway)]
    public async Task<ActionResult<IReadOnlyList<GatewayApiKeyDto>>> ListKeysAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        try
        {
            var (_, tenantId) = await GatewayControllerScope.ResolveAsync(gateway, environmentId, User, cancellationToken);
            return Ok(await gateway.ListApiKeysAsync(environmentId, cancellationToken, tenantId));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    [HttpPost("api-keys")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<GatewayApiKeyCreatedDto>> CreateKeyAsync(
        Guid environmentId,
        [FromBody] CreateGatewayApiKeyRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await gateway.CreateApiKeyAsync(environmentId, request, cancellationToken);
            return Created(string.Empty, created);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    [HttpGet("revoked-jwts")]
    [Authorize(Policy = TaraPolicies.TenantGateway)]
    public async Task<ActionResult<IReadOnlyList<GatewayJwtRevocationDto>>> ListRevokedJwtsAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        try
        {
            var (scope, _) = await GatewayControllerScope.ResolveAsync(gateway, environmentId, User, cancellationToken);
            return Ok(await gateway.ListRevokedJwtsAsync(environmentId, cancellationToken, scope.TenantExternalKey));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    [HttpPost("revoked-jwts")]
    [Authorize(Policy = TaraPolicies.TenantGateway)]
    public async Task<ActionResult<GatewayJwtRevocationDto>> RevokeJwtAsync(
        Guid environmentId,
        [FromBody] RevokeGatewayJwtRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var (scope, _) = await GatewayControllerScope.ResolveAsync(gateway, environmentId, User, cancellationToken);
            scope.EnsureTenantAccess(request.TenantExternalKey);
            return Ok(await gateway.RevokeJwtAsync(environmentId, request, cancellationToken));
        }
        catch (UnauthorizedAccessException ex)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { title = ex.Message });
        }
    }

    [HttpDelete("api-keys/{keyId:guid}")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<IActionResult> RevokeKeyAsync(Guid environmentId, Guid keyId, CancellationToken cancellationToken)
    {
        try
        {
            await gateway.RevokeApiKeyAsync(environmentId, keyId, cancellationToken);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    private ObjectResult NotFoundProblem(string detail) =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "Not found", detail: detail);
}