using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Application.Routing;
using TARA.Contracts;
using TARA.Contracts.Routing;
using TARA.Contracts.Security;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/clusters")]
public sealed class ClustersController(ClusterService clusters) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ClusterDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClusterDto>>> ListAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await clusters.ListAsync(environmentId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    [HttpGet("{clusterId}")]
    [ProducesResponseType(typeof(ClusterDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ClusterDto>> GetAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await clusters.GetAsync(environmentId, clusterId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    [HttpPost]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(typeof(ClusterDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ClusterDto>> CreateAsync(
        Guid environmentId,
        [FromBody] CreateClusterRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await clusters.CreateAsync(environmentId, request, cancellationToken);
            return CreatedAtAction(nameof(GetAsync), new { environmentId, clusterId = created.Id }, created);
        }
        catch (ClusterValidationException ex)
        {
            return ValidationProblem(ex.Errors);
        }
        catch (ClusterConflictException ex)
        {
            return ConflictProblem(ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    [HttpPut("{clusterId}")]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(typeof(ClusterDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ClusterDto>> UpdateAsync(
        Guid environmentId,
        string clusterId,
        [FromBody] UpdateClusterRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await clusters.UpdateAsync(environmentId, clusterId, request, cancellationToken));
        }
        catch (ClusterValidationException ex)
        {
            return ValidationProblem(ex.Errors);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    [HttpDelete("{clusterId}")]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken)
    {
        try
        {
            await clusters.DeleteAsync(environmentId, clusterId, cancellationToken);
            return NoContent();
        }
        catch (ClusterConflictException ex)
        {
            return ConflictProblem(ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFoundProblem(ex.Message);
        }
    }

    private ObjectResult NotFoundProblem(string detail) =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "Not Found", detail: detail);

    private ObjectResult ConflictProblem(string detail) =>
        Problem(statusCode: StatusCodes.Status409Conflict, title: "Conflict", detail: detail);

    private ObjectResult ValidationProblem(IReadOnlyList<string> errors) =>
        Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Validation failed",
            detail: string.Join(" ", errors));
}