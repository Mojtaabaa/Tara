using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Application.Configuration;
using TARA.Application.Routing;
using TARA.Contracts;
using TARA.Contracts.Configuration;
using TARA.Contracts.Security;
using TARA.Management.API.Security;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/configuration")]
public sealed class ConfigurationPortabilityController(ConfigurationPortabilityService portability) : ControllerBase
{
    [HttpGet("export")]
    [ProducesResponseType(typeof(EnvironmentConfigurationExport), StatusCodes.Status200OK)]
    public async Task<ActionResult<EnvironmentConfigurationExport>> ExportAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await portability.ExportAsync(environmentId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpPost("import")]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(typeof(IReadOnlyList<TARA.Contracts.Routing.ClusterDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ImportAsync(
        Guid environmentId,
        [FromBody] ConfigurationImportRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await portability.ImportAsync(environmentId, request, cancellationToken);
            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
        catch (ClusterValidationException ex)
        {
            return ValidationProblem(new ValidationProblemDetails(
                ex.Errors.ToDictionary(e => e, e => new[] { e })));
        }
        catch (ClusterConflictException ex)
        {
            return Conflict(new { title = ex.Message });
        }
    }
}