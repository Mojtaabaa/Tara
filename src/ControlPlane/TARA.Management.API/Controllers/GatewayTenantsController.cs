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
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/gateway/tenants")]
public sealed class GatewayTenantsController(GatewayAdminService gateway) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TenantDto>>> ListAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        try
        {
            var (scope, _) = await GatewayControllerScope.ResolveAsync(gateway, environmentId, User, cancellationToken);
            return Ok(await gateway.ListTenantsAsync(environmentId, cancellationToken, scope.TenantExternalKey));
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

    [HttpPost]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<TenantDto>> CreateAsync(
        Guid environmentId,
        [FromBody] CreateTenantRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await gateway.CreateTenantAsync(environmentId, request, cancellationToken);
            return CreatedAtAction(nameof(ListAsync), new { environmentId }, created);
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

    [HttpPatch("{tenantId:guid}")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<TenantDto>> UpdateAsync(
        Guid environmentId,
        Guid tenantId,
        [FromBody] UpdateTenantRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await gateway.UpdateTenantAsync(environmentId, tenantId, request, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    private ObjectResult NotFoundProblem(string detail) =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "Not found", detail: detail);
}