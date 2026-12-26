using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TARA.Contracts;
using TARA.Persistence;

namespace TARA.Management.API.Controllers;

[ApiController]
[AllowAnonymous]
[Route($"{ApiRoutes.ManagementApiBase}/public/errors")]
public sealed class PublicErrorsController(TaraDbContext db) : ControllerBase
{
    [HttpGet("{publicId:guid}")]
    [ProducesResponseType(typeof(PublicErrorDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicErrorDto>> GetAsync(Guid publicId, CancellationToken cancellationToken)
    {
        var row = await db.ErrorLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.PublicId == publicId, cancellationToken);
        if (row is null)
            return NotFound();

        return Ok(new PublicErrorDto(
            row.PublicId,
            row.Message,
            row.ExceptionType,
            row.StackTrace,
            row.RequestPath,
            row.HttpMethod,
            row.StatusCode,
            row.AtUtc));
    }
}

public sealed record PublicErrorDto(
    Guid PublicId,
    string Message,
    string? ExceptionType,
    string? StackTrace,
    string? RequestPath,
    string? HttpMethod,
    int? StatusCode,
    DateTime AtUtc);