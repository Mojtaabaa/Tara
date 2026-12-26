using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Security;
using TARA.Contracts.Snapshots;
using TARA.Persistence.Snapshots;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/versions")]
public sealed class VersionsController(ConfigurationVersionService versions) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ConfigurationVersionListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await versions.ListAsync(environmentId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpGet("compare")]
    [ProducesResponseType(typeof(ConfigurationVersionCompareDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> CompareAsync(
        Guid environmentId,
        [FromQuery] int left,
        [FromQuery] int right,
        CancellationToken cancellationToken)
    {
        try
        {
            if (left < 1 || right < 1)
            {
                return BadRequest(new { title = "left and right version must be >= 1." });
            }

            var result = await versions.CompareAsync(environmentId, left, right, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpGet("{version:int}/summary")]
    [ProducesResponseType(typeof(ConfigurationVersionSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummaryAsync(
        Guid environmentId,
        int version,
        CancellationToken cancellationToken)
    {
        try
        {
            var summary = await versions.GetSummaryAsync(environmentId, version, cancellationToken);
            return summary is null ? NotFound() : Ok(summary);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpGet("{version:int}")]
    [ProducesResponseType(typeof(ConfigurationVersionDetailDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAsync(
        Guid environmentId,
        int version,
        CancellationToken cancellationToken)
    {
        try
        {
            var detail = await versions.GetAsync(environmentId, version, cancellationToken);
            return detail is null ? NotFound() : Ok(detail);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }
}