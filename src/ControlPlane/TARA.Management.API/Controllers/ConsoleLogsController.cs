using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TARA.Contracts;
using TARA.Contracts.Security;
using TARA.Persistence;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/console/logs")]
public sealed class ConsoleLogsController(TaraDbContext db) : ControllerBase
{
    [HttpGet("errors")]
    [ProducesResponseType(typeof(ErrorLogListResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ErrorLogListResponse>> ListErrorsAsync(
        [FromQuery] string? q,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = db.ErrorLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(e => e.Message.Contains(q) || (e.RequestPath != null && e.RequestPath.Contains(q)));
        if (fromUtc.HasValue)
            query = query.Where(e => e.AtUtc >= fromUtc.Value);
        if (toUtc.HasValue)
            query = query.Where(e => e.AtUtc <= toUtc.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(e => e.AtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new ErrorLogSummaryDto(
                e.Id,
                e.PublicId,
                e.Message,
                e.RequestPath,
                e.HttpMethod,
                e.StatusCode,
                e.UserName,
                e.AtUtc))
            .ToListAsync(cancellationToken);

        return Ok(new ErrorLogListResponse(items, total, page, pageSize));
    }

    [HttpGet("activities")]
    [ProducesResponseType(typeof(ActivityLogListResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ActivityLogListResponse>> ListActivitiesAsync(
        [FromQuery] string? actor,
        [FromQuery] string? q,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = db.ActivityLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(actor))
            query = query.Where(a => a.Actor == actor);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(a => a.Action.Contains(q) || (a.Detail != null && a.Detail.Contains(q)));
        if (fromUtc.HasValue)
            query = query.Where(a => a.AtUtc >= fromUtc.Value);
        if (toUtc.HasValue)
            query = query.Where(a => a.AtUtc <= toUtc.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(a => a.AtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new ActivityLogSummaryDto(
                a.Id,
                a.Actor,
                a.Action,
                a.ResourceType,
                a.ResourceId,
                a.BeforeJson,
                a.AfterJson,
                a.Detail,
                a.Outcome,
                a.AtUtc))
            .ToListAsync(cancellationToken);

        return Ok(new ActivityLogListResponse(items, total, page, pageSize));
    }
}

public sealed record ErrorLogListResponse(
    IReadOnlyList<ErrorLogSummaryDto> Items,
    int Total,
    int Page,
    int PageSize);

public sealed record ErrorLogSummaryDto(
    long Id,
    Guid PublicId,
    string Message,
    string? RequestPath,
    string? HttpMethod,
    int? StatusCode,
    string? UserName,
    DateTime AtUtc);

public sealed record ActivityLogListResponse(
    IReadOnlyList<ActivityLogSummaryDto> Items,
    int Total,
    int Page,
    int PageSize);

public sealed record ActivityLogSummaryDto(
    long Id,
    string Actor,
    string Action,
    string? ResourceType,
    string? ResourceId,
    string? BeforeJson,
    string? AfterJson,
    string? Detail,
    string Outcome,
    DateTime AtUtc);