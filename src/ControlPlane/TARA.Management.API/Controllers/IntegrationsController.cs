using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TARA.Contracts;
using TARA.Contracts.Integrations;
using TARA.Contracts.Security;
using TARA.Management.API.Integrations;
using TARA.Persistence;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Admin)]
[Route($"{ApiRoutes.ManagementApiBase}/integrations")]
public sealed class IntegrationsController(
    TaraDbContext db,
    RabbitMqPublisher rabbitMq) : ControllerBase
{
    [HttpGet("status")]
    [ProducesResponseType(typeof(IntegrationsStatusDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<IntegrationsStatusDto>> GetStatusAsync(CancellationToken cancellationToken)
    {
        var since = DateTime.UtcNow.AddHours(-24);
        var pending = await db.Outbox.CountAsync(o => o.SentUtc == null, cancellationToken);
        var failed = await db.Outbox.CountAsync(
            o => o.SentUtc == null && o.Attempts >= 5,
            cancellationToken);
        var sent = await db.Outbox.LongCountAsync(
            o => o.SentUtc != null && o.SentUtc >= since,
            cancellationToken);

        var enabled = rabbitMq.IsEnabled;
        var reachable = enabled && await rabbitMq.TryPingAsync(cancellationToken);
        var mode = enabled ? "rabbitmq" : "logging";

        return Ok(new IntegrationsStatusDto(enabled, reachable, mode, pending, failed, sent));
    }
}