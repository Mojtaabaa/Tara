using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Nodes;
using TARA.Contracts.Security;
using TARA.Persistence.Nodes;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Node)]
[Route($"{ApiRoutes.ManagementApiBase}/nodes/{{nodeId:guid}}")]
public sealed class NodeSyncController(ProxyNodeSyncService nodes) : ControllerBase
{
    [HttpGet("snapshot")]
    public async Task<IActionResult> PullSnapshot(
        Guid nodeId,
        [FromHeader(Name = "If-None-Match")] string? ifNoneMatch,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await nodes.PullSnapshotAsync(nodeId, ifNoneMatch, cancellationToken);
            if (result.IsNotModified)
            {
                Response.Headers.ETag = result.ETag;
                return StatusCode(StatusCodes.Status304NotModified);
            }

            Response.Headers.ETag = result.ETag;
            return Ok(new
            {
                version = result.Version,
                sha256 = result.Sha256,
                config = new
                {
                    schemaVersion = result.Config!.SchemaVersion,
                    routes = result.Config.Routes,
                    clusters = result.Config.Clusters,
                },
                linksSnapshot = result.LinksSnapshotJson,
            });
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

    [HttpPost("heartbeat")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Heartbeat(
        Guid nodeId,
        [FromBody] NodeHeartbeatRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            await nodes.RecordHeartbeatAsync(nodeId, request, cancellationToken);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpPut("ack/{version:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Ack(
        Guid nodeId,
        int version,
        [FromBody] NodeAckRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            await nodes.AckVersionAsync(nodeId, version, request, cancellationToken);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }
}