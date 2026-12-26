using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Operations;
using TARA.Contracts.Security;
using TARA.Persistence.Operations;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/maintenance")]
public sealed class MaintenanceController(MaintenanceService maintenance) : ControllerBase
{
    [HttpGet("status")]
    public async Task<ActionResult<MaintenanceStatusDto>> GetStatusAsync(
        Guid environmentId,
        CancellationToken cancellationToken) =>
        Ok(await maintenance.GetStatusAsync(environmentId, cancellationToken));

    [HttpGet("windows")]
    public async Task<ActionResult<IReadOnlyList<MaintenanceWindowDto>>> ListWindowsAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await maintenance.ListWindowsAsync(environmentId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpPost("windows")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<MaintenanceWindowDto>> ScheduleAsync(
        Guid environmentId,
        [FromBody] ScheduleMaintenanceWindowRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var actor = User.FindFirstValue(ClaimTypes.Name) ?? "admin";
            return Ok(await maintenance.ScheduleAsync(environmentId, request, actor, cancellationToken));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { title = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpDelete("windows/{windowId:guid}")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<IActionResult> CancelAsync(
        Guid environmentId,
        Guid windowId,
        CancellationToken cancellationToken)
    {
        try
        {
            await maintenance.CancelAsync(environmentId, windowId, cancellationToken);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }
}