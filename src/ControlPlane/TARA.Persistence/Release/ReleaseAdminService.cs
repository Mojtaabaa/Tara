using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Release;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Release;

public sealed class ReleaseAdminService(TaraDbContext db)
{
    public async Task<IReadOnlyList<ReleasePolicyDto>> ListAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        return await db.ReleasePolicies.AsNoTracking()
            .Where(p => p.EnvironmentId == environmentId)
            .OrderBy(p => p.RouteId)
            .Select(p => new ReleasePolicyDto(p.Id, p.RouteId, p.CanaryClusterId, p.CanaryWeightPercent))
            .ToListAsync(cancellationToken);
    }

    public async Task<ReleasePolicyDto> UpsertAsync(
        Guid environmentId,
        UpsertReleasePolicyRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var routeId = request.RouteId?.Trim();
        var canaryClusterId = request.CanaryClusterId?.Trim();
        if (string.IsNullOrWhiteSpace(routeId) || string.IsNullOrWhiteSpace(canaryClusterId))
        {
            throw new ArgumentException("RouteId and CanaryClusterId are required.");
        }

        var weight = Math.Clamp(request.CanaryWeightPercent, 0, 100);
        var existing = await db.ReleasePolicies.FirstOrDefaultAsync(
            p => p.EnvironmentId == environmentId && p.RouteId == routeId,
            cancellationToken);
        if (existing is null)
        {
            existing = new ReleasePolicyRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = environmentId,
                RouteId = routeId,
                CanaryClusterId = canaryClusterId,
                CanaryWeightPercent = weight,
            };
            db.ReleasePolicies.Add(existing);
        }
        else
        {
            existing.CanaryClusterId = canaryClusterId;
            existing.CanaryWeightPercent = weight;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new ReleasePolicyDto(existing.Id, existing.RouteId, existing.CanaryClusterId, existing.CanaryWeightPercent);
    }

    public async Task<ReleasePolicyDto> RollbackAsync(Guid environmentId, string routeId, CancellationToken cancellationToken)
    {
        var existing = await db.ReleasePolicies.FirstOrDefaultAsync(
            p => p.EnvironmentId == environmentId && p.RouteId == routeId,
            cancellationToken) ?? throw new KeyNotFoundException("Release policy not found.");
        existing.CanaryWeightPercent = 0;
        await db.SaveChangesAsync(cancellationToken);
        return new ReleasePolicyDto(existing.Id, existing.RouteId, existing.CanaryClusterId, 0);
    }

    public async Task<IReadOnlyList<ReleasePolicyDto>> ListForCompileAsync(Guid environmentId, CancellationToken cancellationToken) =>
        await ListAsync(environmentId, cancellationToken);

    private async Task EnsureEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (!await db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }
    }
}