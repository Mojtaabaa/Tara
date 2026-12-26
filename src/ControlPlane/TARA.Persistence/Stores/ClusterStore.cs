using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Application.Routing;
using TARA.Contracts.Routing;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Stores;

public sealed class ClusterStore(TaraDbContext db) : IClusterStore
{
    public Task<bool> EnvironmentExistsAsync(Guid environmentId, CancellationToken cancellationToken) =>
        db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken);

    public async Task<IReadOnlyList<ClusterDto>> ListClustersAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        var clusters = await db.Clusters
            .AsNoTracking()
            .Include(c => c.Destinations)
            .Where(c => c.EnvironmentId == environmentId)
            .OrderBy(c => c.ClusterId)
            .ToListAsync(cancellationToken);

        return clusters.Select(Map).ToList();
    }

    public async Task<ClusterDto?> GetClusterAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken)
    {
        var cluster = await db.Clusters
            .AsNoTracking()
            .Include(c => c.Destinations)
            .FirstOrDefaultAsync(c => c.EnvironmentId == environmentId && c.ClusterId == clusterId, cancellationToken);

        return cluster is null ? null : Map(cluster);
    }

    public async Task<ClusterDto> CreateClusterAsync(Guid environmentId, CreateClusterRequest request, CancellationToken cancellationToken)
    {
        var exists = await db.Clusters.AnyAsync(
            c => c.EnvironmentId == environmentId && c.ClusterId == request.Id,
            cancellationToken);
        if (exists)
        {
            throw new ClusterConflictException($"Cluster id '{request.Id}' already exists.");
        }

        var entity = new ClusterRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = environmentId,
            ClusterId = request.Id,
            LoadBalancingPolicy = request.Policy,
            SessionAffinityEnabled = request.SessionAffinityEnabled,
            Destinations = request.Destinations.Select(d => new DestinationRecord
            {
                Id = Guid.NewGuid(),
                DestinationId = d.Id,
                Address = NormalizeAddress(d.Address),
                Weight = d.Weight,
                Enabled = d.Enabled,
                Draining = d.Draining,
            }).ToList(),
        };

        db.Clusters.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public async Task<ClusterDto> UpdateClusterAsync(
        Guid environmentId,
        string clusterId,
        UpdateClusterRequest request,
        CancellationToken cancellationToken)
    {
        var entity = await db.Clusters
            .Include(c => c.Destinations)
            .FirstOrDefaultAsync(c => c.EnvironmentId == environmentId && c.ClusterId == clusterId, cancellationToken);

        if (entity is null)
        {
            throw new KeyNotFoundException($"Cluster '{clusterId}' was not found.");
        }

        entity.LoadBalancingPolicy = request.Policy;
        entity.SessionAffinityEnabled = request.SessionAffinityEnabled;

        var incoming = request.Destinations.ToDictionary(d => d.Id, StringComparer.Ordinal);
        foreach (var orphan in entity.Destinations.Where(d => !incoming.ContainsKey(d.DestinationId)).ToList())
        {
            entity.Destinations.Remove(orphan);
            db.Destinations.Remove(orphan);
        }

        foreach (var d in request.Destinations)
        {
            var existing = entity.Destinations.FirstOrDefault(x => x.DestinationId == d.Id);
            if (existing is not null)
            {
                existing.Address = NormalizeAddress(d.Address);
                existing.Weight = d.Weight;
                existing.Enabled = d.Enabled;
                existing.Draining = d.Draining;
                continue;
            }

            entity.Destinations.Add(new DestinationRecord
            {
                Id = Guid.NewGuid(),
                ClusterRecordId = entity.Id,
                DestinationId = d.Id,
                Address = NormalizeAddress(d.Address),
                Weight = d.Weight,
                Enabled = d.Enabled,
                Draining = d.Draining,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public async Task DeleteClusterAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken)
    {
        var entity = await db.Clusters
            .FirstOrDefaultAsync(c => c.EnvironmentId == environmentId && c.ClusterId == clusterId, cancellationToken);

        if (entity is null)
        {
            throw new KeyNotFoundException($"Cluster '{clusterId}' was not found.");
        }

        db.Clusters.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> HasRouteReferenceAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken) =>
        db.Routes.AnyAsync(r => r.EnvironmentId == environmentId && r.ClusterId == clusterId, cancellationToken);

    private static ClusterDto Map(ClusterRecord cluster) =>
        new(
            cluster.ClusterId,
            cluster.LoadBalancingPolicy,
            new HealthPolicyDto(),
            cluster.Destinations
                .OrderBy(d => d.DestinationId)
                .Select(d => new DestinationDto(
                    d.DestinationId,
                    d.Address,
                    d.Weight,
                    d.Enabled,
                    d.Draining))
                .ToList(),
            cluster.SessionAffinityEnabled);

    private static string NormalizeAddress(string address) =>
        new Uri(address.Trim()).ToString().TrimEnd('/');
}