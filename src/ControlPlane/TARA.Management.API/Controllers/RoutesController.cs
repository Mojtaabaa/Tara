using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Application.Routing;
using TARA.Contracts;
using TARA.Contracts.Routing;
using TARA.Contracts.Security;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/routes")]
public sealed class RoutesController(RouteService routes) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<RouteDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RouteDto>>> ListAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await routes.ListAsync(environmentId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpGet("{routeId}")]
    [ProducesResponseType(typeof(RouteDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RouteDto>> GetAsync(Guid environmentId, string routeId, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await routes.GetAsync(environmentId, routeId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpPost]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(typeof(RouteDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<RouteDto>> CreateAsync(
        Guid environmentId,
        [FromBody] CreateRouteRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await routes.CreateAsync(environmentId, request, cancellationToken);
            return Created(
                $"{ApiRoutes.ManagementApiBase}/environments/{environmentId}/routes/{Uri.EscapeDataString(created.Id)}",
                created);
        }
        catch (RouteValidationException ex)
        {
            return BadRequest(new { title = "Validation failed.", errors = ex.Errors });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { title = ex.Message });
        }
    }

    [HttpPut("{routeId}")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<RouteDto>> UpdateAsync(
        Guid environmentId,
        string routeId,
        [FromBody] UpdateRouteRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await routes.UpdateAsync(environmentId, routeId, request, cancellationToken));
        }
        catch (RouteValidationException ex)
        {
            return BadRequest(new { title = "Validation failed.", errors = ex.Errors });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpDelete("{routeId}")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<IActionResult> DeleteAsync(Guid environmentId, string routeId, CancellationToken cancellationToken)
    {
        try
        {
            await routes.DeleteAsync(environmentId, routeId, cancellationToken);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }
}