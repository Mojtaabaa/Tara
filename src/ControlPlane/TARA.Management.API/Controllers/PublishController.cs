using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TARA.Application.Snapshots;
using TARA.Contracts;
using TARA.Contracts.Security;
using TARA.Persistence;
using TARA.Persistence.Snapshots;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/publish")]
public sealed class PublishController(SnapshotPublishService publishService) : ControllerBase
{
    [HttpPost("snapshot")]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PublishSnapshot(Guid environmentId, CancellationToken cancellationToken)
    {
        try
        {
            var result = await publishService.PublishDevelopmentSnapshotAsync(environmentId, cancellationToken);
            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
        catch (SnapshotValidationException ex)
        {
            return BadRequest(new { title = ex.Message, errors = ex.Errors });
        }
    }

    [HttpGet("active")]
    public async Task<IActionResult> GetActiveVersion(Guid environmentId, CancellationToken cancellationToken)
    {
        var state = await HttpContext.RequestServices
            .GetRequiredService<TaraDbContext>()
            .EnvironmentStates
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.EnvironmentId == environmentId, cancellationToken);

        if (state is null)
        {
            return NotFound();
        }

        return Ok(new { version = state.ActiveVersionNumber, sha256 = state.ActiveSha256 });
    }

    [HttpPost("rollback/{version:int}")]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RollbackToVersion(
        Guid environmentId,
        int version,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await publishService.ActivatePublishedVersionAsync(environmentId, version, cancellationToken);
            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
        catch (SnapshotValidationException ex)
        {
            return BadRequest(new { title = ex.Message, errors = ex.Errors });
        }
    }
}