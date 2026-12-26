using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Operations;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Operations;

public sealed class MaintenanceService(TaraDbContext db)
{
    public async Task<MaintenanceStatusDto> GetStatusAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var now = DateTime.UtcNow;
        var active = await db.MaintenanceWindows.AsNoTracking()
            .Where(w => w.EnvironmentId == environmentId && w.StartsUtc <= now && w.EndsUtc > now)
            .OrderByDescending(w => w.StartsUtc)
            .FirstOrDefaultAsync(cancellationToken);
        return new MaintenanceStatusDto(active is not null, active is null ? null : Map(active));
    }

    public async Task<bool> IsInMaintenanceAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        var status = await GetStatusAsync(environmentId, cancellationToken);
        return status.InMaintenance;
    }

    public async Task<MaintenanceWindowDto> ScheduleAsync(
        Guid environmentId,
        ScheduleMaintenanceWindowRequest request,
        string createdBy,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        if (request.EndsUtc <= request.StartsUtc)
        {
            throw new ArgumentException("EndsUtc must be after StartsUtc.");
        }

        var entity = new MaintenanceWindowRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = environmentId,
            StartsUtc = request.StartsUtc.ToUniversalTime(),
            EndsUtc = request.EndsUtc.ToUniversalTime(),
            Reason = (request.Reason ?? string.Empty).Trim(),
            CreatedBy = createdBy.Trim(),
            CreatedUtc = DateTime.UtcNow,
        };
        db.MaintenanceWindows.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public async Task<IReadOnlyList<MaintenanceWindowDto>> ListWindowsAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var rows = await db.MaintenanceWindows.AsNoTracking()
            .Where(w => w.EnvironmentId == environmentId)
            .OrderByDescending(w => w.StartsUtc)
            .Take(50)
            .ToListAsync(cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task CancelAsync(Guid environmentId, Guid windowId, CancellationToken cancellationToken)
    {
        var entity = await db.MaintenanceWindows.FirstOrDefaultAsync(
            w => w.Id == windowId && w.EnvironmentId == environmentId,
            cancellationToken) ?? throw new KeyNotFoundException("Maintenance window not found.");
        db.MaintenanceWindows.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static MaintenanceWindowDto Map(MaintenanceWindowRecord entity) =>
        new(entity.Id, entity.EnvironmentId, entity.StartsUtc, entity.EndsUtc, entity.Reason, entity.CreatedBy);

    private async Task EnsureEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (!await db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }
    }
}