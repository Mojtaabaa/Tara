using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Application.Snapshots;
using TARA.Contracts;
using TARA.Contracts.Release;
using TARA.Contracts.Security;
using TARA.Persistence.Release;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/releases")]
public sealed class ReleaseController(ReleaseAdminService releases, ReleaseChangePublisher publisher) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ReleasePolicyDto>>> ListAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await releases.ListAsync(environmentId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpPut]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<ReleasePolicyDto>> UpsertAsync(
        Guid environmentId,
        [FromBody] UpsertReleasePolicyRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var policy = await releases.UpsertAsync(environmentId, request, cancellationToken);
            var published = await publisher.RepublishIfEnabledAsync(environmentId, cancellationToken);
            return Ok(new { policy, publishedVersion = published?.Version });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { title = ex.Message });
        }
        catch (SnapshotValidationException ex)
        {
            return BadRequest(new { title = ex.Message, errors = ex.Errors });
        }
    }

    [HttpPost("{routeId}/rollback")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<ActionResult<ReleasePolicyDto>> RollbackAsync(
        Guid environmentId,
        string routeId,
        CancellationToken cancellationToken)
    {
        try
        {
            var policy = await releases.RollbackAsync(environmentId, routeId, cancellationToken);
            var published = await publisher.RepublishIfEnabledAsync(environmentId, cancellationToken);
            return Ok(new { policy, publishedVersion = published?.Version });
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