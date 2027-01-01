using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Application.Snapshots;
using TARA.Contracts.Routing;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Stores;

public sealed class RouteStore(TaraDbContext db, IAppCache? cache = null) : IRouteStore
{
    public Task<bool> EnvironmentExistsAsync(Guid environmentId, CancellationToken cancellationToken) =>
        db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken);

    public async Task<IReadOnlyList<RouteDto>> ListAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);

        if (cache is not { Enabled: true })
            return await LoadRoutesAsync(environmentId, cancellationToken);

        var cached = await cache.GetOrCreateAsync(
            $"routes:env:{environmentId:N}:list",
            token => LoadRoutesAsync(environmentId, token),
            new CacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2),
                Tags = [CacheTags.EnvironmentRoutes(environmentId)],
            },
            cancellationToken);

        return cached ?? [];
    }

    public async Task<RouteDto> GetAsync(Guid environmentId, string routeId, CancellationToken cancellationToken)
    {
        if (cache is not { Enabled: true })
            return await LoadRouteAsync(environmentId, routeId, cancellationToken)
                ?? throw new KeyNotFoundException($"Route '{routeId}' was not found.");

        var cached = await cache.GetOrCreateAsync(
            $"routes:env:{environmentId:N}:item:{routeId}",
            token => LoadRouteAsync(environmentId, routeId, token),
            new CacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2),
                Tags = [CacheTags.EnvironmentRoutes(environmentId)],
                CacheNullValues = false,
            },
            cancellationToken);

        return cached ?? throw new KeyNotFoundException($"Route '{routeId}' was not found.");
    }

    private async Task<IReadOnlyList<RouteDto>> LoadRoutesAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        var rows = await db.Routes.AsNoTracking()
            .Where(r => r.EnvironmentId == environmentId)
            .OrderBy(r => r.Order)
            .ThenBy(r => r.RouteId)
            .ToListAsync(cancellationToken);
        return rows.Select(Map).ToList();
    }

    private async Task<RouteDto?> LoadRouteAsync(Guid environmentId, string routeId, CancellationToken cancellationToken)
    {
        var entity = await db.Routes.AsNoTracking().FirstOrDefaultAsync(
            r => r.EnvironmentId == environmentId && r.RouteId == routeId,
            cancellationToken);
        return entity is null ? null : Map(entity);
    }

    public async Task<RouteDto> CreateAsync(Guid environmentId, CreateRouteRequest request, CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        await EnsureClusterAsync(environmentId, request.ClusterId, cancellationToken);

        var exists = await db.Routes.AnyAsync(
            r => r.EnvironmentId == environmentId && r.RouteId == request.Id,
            cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException($"Route '{request.Id}' already exists.");
        }

        var entity = new RouteRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = environmentId,
            RouteId = request.Id.Trim(),
            ClusterId = request.ClusterId.Trim(),
            MatchPath = request.MatchPath.Trim(),
            MatchHostsJson = YarpRouteCompiler.SerializeHosts(request.MatchHosts),
            Order = request.Order,
            TransformsJson = YarpRouteCompiler.SerializeTransforms(request.PathRemovePrefix),
        };
        db.Routes.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        InvalidateRoutes(environmentId);
        return Map(entity);
    }

    public async Task<RouteDto> UpdateAsync(
        Guid environmentId,
        string routeId,
        UpdateRouteRequest request,
        CancellationToken cancellationToken)
    {
        var entity = await FindRouteAsync(environmentId, routeId, cancellationToken)
            ?? throw new KeyNotFoundException($"Route '{routeId}' was not found.");
        await EnsureClusterAsync(environmentId, request.ClusterId, cancellationToken);

        entity.ClusterId = request.ClusterId.Trim();
        entity.MatchPath = request.MatchPath.Trim();
        entity.MatchHostsJson = YarpRouteCompiler.SerializeHosts(request.MatchHosts);
        entity.Order = request.Order;
        entity.TransformsJson = YarpRouteCompiler.SerializeTransforms(request.PathRemovePrefix);
        await db.SaveChangesAsync(cancellationToken);
        InvalidateRoutes(environmentId);
        return Map(entity);
    }

    public async Task DeleteAsync(Guid environmentId, string routeId, CancellationToken cancellationToken)
    {
        var entity = await FindRouteAsync(environmentId, routeId, cancellationToken)
            ?? throw new KeyNotFoundException($"Route '{routeId}' was not found.");
        db.Routes.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);
        InvalidateRoutes(environmentId);
    }

    private void InvalidateRoutes(Guid environmentId)
    {
        if (cache is { Enabled: true })
            cache.RemoveByTag(CacheTags.EnvironmentRoutes(environmentId));
    }

    private async Task<RouteRecord?> FindRouteAsync(
        Guid environmentId,
        string routeId,
        CancellationToken cancellationToken) =>
        await db.Routes.FirstOrDefaultAsync(
            r => r.EnvironmentId == environmentId && r.RouteId == routeId,
            cancellationToken);

    private async Task EnsureEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (!await EnvironmentExistsAsync(environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }
    }

    private async Task EnsureClusterAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken)
    {
        var exists = await db.Clusters.AnyAsync(
            c => c.EnvironmentId == environmentId && c.ClusterId == clusterId,
            cancellationToken);
        if (!exists)
        {
            throw new KeyNotFoundException($"Cluster '{clusterId}' was not found.");
        }
    }

    private static RouteDto Map(RouteRecord entity) =>
        YarpRouteCompiler.MapRecord(
            entity.RouteId,
            entity.ClusterId,
            entity.MatchPath,
            entity.MatchHostsJson,
            entity.Order,
            entity.TransformsJson);
}