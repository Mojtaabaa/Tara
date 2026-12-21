using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Health;
using TARA.Contracts.Security;
using TARA.Persistence.Health;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/health")]
public sealed class EnvironmentHealthController(EnvironmentRuntimeHealthService health) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(EnvironmentHealthSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<EnvironmentHealthSummaryDto>> Get(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await health.GetSummaryAsync(environmentId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }
}