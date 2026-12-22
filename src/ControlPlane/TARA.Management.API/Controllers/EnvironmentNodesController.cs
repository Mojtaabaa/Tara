using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Nodes;
using TARA.Contracts.Security;
using TARA.Persistence.Nodes;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/nodes")]
public sealed class EnvironmentNodesController(ProxyNodeSyncService nodes) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<NodeListItem>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<NodeListItem>>> List(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await nodes.ListAsync(environmentId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpPost]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(typeof(ProxyNodeDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ProxyNodeDto>> Register(
        Guid environmentId,
        [FromBody] RegisterProxyNodeRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var node = await nodes.RegisterAsync(environmentId, request, cancellationToken);
            return CreatedAtAction(nameof(List), new { environmentId }, node);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { title = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { title = ex.Message });
        }
    }

    [HttpPut("{nodeId:guid}/client-certificate")]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(typeof(ProxyNodeDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProxyNodeDto>> SetClientCertificate(
        Guid environmentId,
        Guid nodeId,
        [FromBody] UpdateProxyNodeClientCertificateRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await nodes.SetClientCertificateThumbprintAsync(environmentId, nodeId, request, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { title = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { title = ex.Message });
        }
    }
}