using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Application.Abstractions;
using TARA.Contracts;
using TARA.Contracts.Security;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Admin)]
[Route($"{ApiRoutes.ManagementApiBase}/integrations/mira")]
public sealed class MiraIntegrationController(IConfiguration configuration, IOutboxWriter outbox) : ControllerBase
{
    [HttpPost("actions/{actionId}/request")]
    public async Task<ActionResult<MiraActionTicketDto>> RequestActionAsync(
        string actionId,
        [FromBody] MiraActionRequest body,
        CancellationToken cancellationToken)
    {
        var allowed = configuration.GetSection("Tara:Mira:AllowedActions").Get<string[]>() ?? [];
        if (allowed.Length > 0 &&
            !allowed.Contains(actionId, StringComparer.OrdinalIgnoreCase))
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "MIRA action is not allowlisted.");
        }

        var ticketId = Guid.NewGuid();
        await outbox.EnqueueAsync(
            "Mira.ActionRequested",
            System.Text.Json.JsonSerializer.Serialize(new
            {
                ticketId,
                actionId,
                body.EnvironmentId,
                body.Summary,
                requestedUtc = DateTime.UtcNow,
            }),
            cancellationToken);

        return Accepted(new MiraActionTicketDto(ticketId, actionId, "PendingApproval"));
    }

    [HttpPost("actions/{ticketId:guid}/approve")]
    public async Task<ActionResult<MiraActionTicketDto>> ApproveActionAsync(
        Guid ticketId,
        CancellationToken cancellationToken)
    {
        await outbox.EnqueueAsync(
            "Mira.ActionApproved",
            System.Text.Json.JsonSerializer.Serialize(new { ticketId, approvedUtc = DateTime.UtcNow }),
            cancellationToken);
        return Ok(new MiraActionTicketDto(ticketId, null, "Approved"));
    }
}

public sealed record MiraActionRequest(Guid EnvironmentId, string Summary);

public sealed record MiraActionTicketDto(Guid TicketId, string? ActionId, string Status);