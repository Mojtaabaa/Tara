using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Security;
using TARA.Domain.Routing;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Node)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/discovery")]
public sealed class DiscoveryController(IConfiguration configuration, ILogger<DiscoveryController> logger) : ControllerBase
{
    [HttpPost("destinations/validate")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult ValidateDestination(
        Guid environmentId,
        [FromBody] RegisterDiscoveredDestinationRequest request)
    {
        if (!DestinationAddressRules.TryNormalize(request.Address, out var uri, out var error))
        {
            return BadRequest(new { title = error });
        }

        var suffixes = configuration.GetSection("Tara:Discovery:AllowedHostSuffixes").Get<string[]>() ?? [];
        if (suffixes.Length > 0 && !DiscoveryDestinationAllowlist.IsHostAllowed(uri!, suffixes))
        {
            logger.LogWarning(
                "Discovery rejected destination for environment {EnvironmentId}: host {Host} not in allowlist.",
                environmentId,
                uri!.Host);
            return Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Destination host is outside discovery allowlist.");
        }

        logger.LogInformation(
            "Discovery accepted destination {Address} for environment {EnvironmentId}.",
            uri,
            environmentId);
        return Accepted(new { environmentId, address = uri!.ToString(), accepted = true });
    }
}

public sealed record RegisterDiscoveredDestinationRequest(string Address);