using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Application.Console;
using TARA.Contracts;
using TARA.Contracts.Security;
using TARA.Management.API.Console;
namespace TARA.Management.API.Controllers;

[ApiController]
[Route($"{ApiRoutes.ManagementApiBase}/console")]
public sealed class ConsoleSettingsController(
    ConsoleSettingsService settings,
    SlaWebhookDelivery webhookDelivery) : ControllerBase
{
    [HttpGet("settings")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ConsoleSiteSettings), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConsoleSiteSettings>> GetAsync(CancellationToken cancellationToken)
    {
        return Ok(await settings.GetAsync(cancellationToken));
    }

    [HttpPut("settings")]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(typeof(ConsoleSiteSettings), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConsoleSiteSettings>> SaveAsync(
        [FromBody] ConsoleSiteSettings request,
        CancellationToken cancellationToken)
    {
        var saved = await settings.SaveAsync(request, cancellationToken);
        return Ok(saved);
    }

    [HttpPost("settings/sla-alert/test")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<IActionResult> TestSlaAlertAsync(
        [FromBody] SlaAlertTestRequest? request,
        CancellationToken cancellationToken)
    {
        var current = await settings.GetAsync(cancellationToken);
        var url = request?.WebhookUrl?.Trim();
        if (string.IsNullOrEmpty(url))
        {
            url = current.SlaAlert.WebhookUrl?.Trim();
        }

        if (string.IsNullOrEmpty(url))
        {
            return BadRequest(new { title = "Webhook URL is required." });
        }

        var secret = request?.WebhookSecret ?? current.SlaAlert.WebhookSecret;
        var payload = new
        {
            source = "tara-management-api",
            test = true,
            atUtc = DateTime.UtcNow,
        };

        var result = await webhookDelivery.SendAsync(url, payload, secret, cancellationToken);
        if (!result.Success)
        {
            return StatusCode(
                StatusCodes.Status502BadGateway,
                new { title = "Webhook delivery failed.", detail = result.Error, attempts = result.Attempts });
        }

        return Ok(new { delivered = true, attempts = result.Attempts });
    }
}

public sealed record SlaAlertTestRequest(string? WebhookUrl, string? WebhookSecret);