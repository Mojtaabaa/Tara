using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TARA.Application.Snapshots;
using TARA.Contracts;
using TARA.Contracts.Security;
using Microsoft.Extensions.Configuration;
using TARA.Persistence;
using System.Security.Claims;
using TARA.Persistence.Release;
using TARA.Persistence.Snapshots;
using TARA.Persistence.Operations;
using TARA.Contracts.Operations;
using TARA.Contracts.Snapshots;
using TARA.Management.API.Security;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/publish")]
public sealed class PublishController(
    SnapshotPublishService publishService,
    SnapshotPublishPlanner planner,
    PublishApprovalService approvals,
    MaintenanceService maintenance,
    GitOpsSnapshotExporter gitOpsExporter,
    TaraDbContext db,
    IConfiguration configuration) : ControllerBase
{
    [HttpPost("approvals")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<IActionResult> CreateApprovalAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        try
        {
            var user = User.FindFirstValue(ClaimTypes.Name) ?? "admin";
            var dto = await approvals.CreateAsync(environmentId, user, cancellationToken);
            return Ok(dto);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpGet("approvals")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<IActionResult> ListApprovalsAsync(Guid environmentId, CancellationToken cancellationToken) =>
        Ok(await approvals.ListAsync(environmentId, cancellationToken));
    [HttpPost("validate")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<IActionResult> ValidateAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        var errors = await planner.ValidateAsync(environmentId, cancellationToken);
        return errors.Count == 0
            ? Ok(new { valid = true })
            : BadRequest(new { title = "Validation failed.", errors });
    }

    [HttpPost("plan")]
    [Authorize(Policy = TaraPolicies.Admin)]
    public async Task<IActionResult> PlanAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        var plan = await planner.PlanAsync(environmentId, cancellationToken);
        return plan.ValidationErrors.Count == 0
            ? Ok(plan)
            : BadRequest(plan);
    }

    [HttpPost("snapshot")]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(typeof(PublishedSnapshot), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> PublishSnapshot(Guid environmentId, CancellationToken cancellationToken)
    {
        var env = await db.Environments.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == environmentId, cancellationToken);
        if (env is null)
        {
            return NotFound();
        }

        if (await maintenance.IsInMaintenanceAsync(environmentId, cancellationToken))
        {
            var status = await maintenance.GetStatusAsync(environmentId, cancellationToken);
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    title = "Publish blocked during maintenance window.",
                    endsUtc = status.ActiveWindow?.EndsUtc,
                });
        }

        var approvalError = await ProductionPublishApproval.TryEnsureConsumedAsync(
            Request, environmentId, db, approvals, configuration, cancellationToken);
        if (approvalError is not null)
        {
            return approvalError;
        }

        try
        {
            var result = await publishService.PublishDevelopmentSnapshotAsync(environmentId, cancellationToken);
            return Ok(result);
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

    [HttpGet("active")]
    public async Task<IActionResult> GetActiveVersion(Guid environmentId, CancellationToken cancellationToken)
    {
        var state = await HttpContext.RequestServices
            .GetRequiredService<TaraDbContext>()
            .EnvironmentStates
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.EnvironmentId == environmentId, cancellationToken);

        if (state is null)
        {
            return Ok(new { version = 0, sha256 = (string?)null });
        }

        return Ok(new { version = state.ActiveVersionNumber, sha256 = state.ActiveSha256 });
    }

    [HttpGet("active/gitops")]
    public async Task<ActionResult<GitOpsSnapshotExportDto>> GetActiveGitOpsExportAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await gitOpsExporter.ExportActiveAsync(environmentId, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { title = ex.Message });
        }
    }

    [HttpPost("rollback/{version:int}")]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(typeof(PublishedSnapshot), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RollbackToVersion(
        Guid environmentId,
        int version,
        CancellationToken cancellationToken)
    {
        if (await maintenance.IsInMaintenanceAsync(environmentId, cancellationToken))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { title = "Rollback blocked during maintenance window." });
        }

        var approvalError = await ProductionPublishApproval.TryEnsureConsumedAsync(
            Request, environmentId, db, approvals, configuration, cancellationToken);
        if (approvalError is not null)
        {
            return approvalError;
        }

        try
        {
            var result = await publishService.ActivatePublishedVersionAsync(environmentId, version, cancellationToken);
            return Ok(result);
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