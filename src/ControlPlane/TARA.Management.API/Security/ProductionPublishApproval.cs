using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TARA.Persistence;
using TARA.Persistence.Release;

namespace TARA.Management.API.Security;

internal static class ProductionPublishApproval
{
    public static async Task<ActionResult?> TryEnsureConsumedAsync(
        HttpRequest request,
        Guid environmentId,
        TaraDbContext db,
        PublishApprovalService approvals,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var env = await db.Environments.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == environmentId, cancellationToken);
        if (env is null)
        {
            return new NotFoundObjectResult(new { title = $"Environment '{environmentId}' was not found." });
        }

        if (!env.IsProduction || !configuration.GetValue("Tara:Publish:RequireProductionApproval", true))
        {
            return null;
        }

        if (!request.Headers.TryGetValue("X-Tara-Approval-Id", out var approvalHeader) ||
            !Guid.TryParse(approvalHeader.ToString(), out var approvalId) ||
            !await approvals.TryConsumeAsync(approvalId, environmentId, cancellationToken))
        {
            return new ObjectResult(new { title = "Production operation requires valid X-Tara-Approval-Id header." })
            {
                StatusCode = StatusCodes.Status428PreconditionRequired,
            };
        }

        return null;
    }
}