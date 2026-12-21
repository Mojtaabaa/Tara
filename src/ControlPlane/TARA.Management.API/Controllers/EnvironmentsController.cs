using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TARA.Contracts;
using TARA.Contracts.Security;
using TARA.Persistence;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments")]
public sealed class EnvironmentsController(TaraDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<EnvironmentSummary>>> ListAsync(CancellationToken cancellationToken)
    {
        var items = await db.Environments
            .AsNoTracking()
            .OrderBy(e => e.Name)
            .Select(e => new EnvironmentSummary(e.Id, e.Name, e.IsProduction))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }
}

public sealed record EnvironmentSummary(Guid Id, string Name, bool IsProduction);