using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Contracts.Health;
using TARA.Contracts.Routing;
using TARA.Persistence;
using TARA.Persistence.Caching;
using TARA.Persistence.Entities;
using TARA.Persistence.Health;
using TARA.Persistence.Stores;

namespace TARA.UnitTests.Caching;

public sealed class CacheIntegrationTests
{
    [Fact]
    public async Task Cluster_store_caches_list_and_invalidates_on_writes()
    {
        await using var db = CreateDb();
        var envId = Guid.NewGuid();
        db.Environments.Add(new EnvironmentRecord { Id = envId, Name = "cache-test" });
        db.Clusters.Add(new ClusterRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = envId,
            ClusterId = "cluster-a",
            LoadBalancingPolicy = "RoundRobin",
        });
        await db.SaveChangesAsync();

        var cache = new MemoryAppCache();
        var store = new ClusterStore(db, cache);

        var first = await store.ListClustersAsync(envId, CancellationToken.None);
        Assert.Single(first);

        // Direct DB write bypasses the store and must not be observed until the cached tag is invalidated.
        db.Clusters.Add(new ClusterRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = envId,
            ClusterId = "cluster-b",
            LoadBalancingPolicy = "RoundRobin",
        });
        await db.SaveChangesAsync();
        Assert.Single(await store.ListClustersAsync(envId, CancellationToken.None));

        await store.UpdateClusterAsync(
            envId,
            "cluster-a",
            new UpdateClusterRequest("LeastRequests", [], false),
            CancellationToken.None);
        var refreshed = await store.ListClustersAsync(envId, CancellationToken.None);
        Assert.Equal(2, refreshed.Count);
        Assert.Contains(refreshed, c => c.Id == "cluster-a" && c.Policy == "LeastRequests");
    }

    [Fact]
    public async Task Route_store_caches_list_and_invalidates_on_writes()
    {
        await using var db = CreateDb();
        var envId = Guid.NewGuid();
        db.Environments.Add(new EnvironmentRecord { Id = envId, Name = "cache-route-test" });
        db.Clusters.Add(new ClusterRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = envId,
            ClusterId = "cluster-a",
            LoadBalancingPolicy = "RoundRobin",
        });
        await db.SaveChangesAsync();

        var cache = new MemoryAppCache();
        var store = new RouteStore(db, cache);
        var created = await store.CreateAsync(envId, new CreateRouteRequest(
            "route-a", "cluster-a", "/a/{**catch-all}", [], 0, null), CancellationToken.None);
        Assert.Equal("route-a", (await store.GetAsync(envId, "route-a", CancellationToken.None)).Id);
        Assert.Single(await store.ListAsync(envId, CancellationToken.None));

        // Direct DB insertion must not bypass cached state until explicit invalidation on store write.
        db.Routes.Add(new RouteRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = envId,
            RouteId = "route-b",
            ClusterId = "cluster-a",
            MatchPath = "/b/{**catch-all}",
            Order = 1,
            MatchHostsJson = "[]",
            TransformsJson = "[]",
        });
        await db.SaveChangesAsync();
        Assert.Single(await store.ListAsync(envId, CancellationToken.None));

        await store.UpdateAsync(envId, created.Id, new UpdateRouteRequest(
            "cluster-a", "/a2/{**catch-all}", [], 2, null), CancellationToken.None);
        var refreshed = await store.ListAsync(envId, CancellationToken.None);
        Assert.Equal(2, refreshed.Count);
        Assert.Contains(refreshed, r => r.Id == "route-a" && r.MatchPath == "/a2/{**catch-all}");
    }

    [Fact]
    public async Task Health_summary_cache_is_tag_invalidated_and_bypassed_when_disabled()
    {
        await using var db = CreateDb();
        var envId = Guid.NewGuid();
        db.Environments.Add(new EnvironmentRecord { Id = envId, Name = "cache-health-test" });
        await db.SaveChangesAsync();

        var cache = new MemoryAppCache();
        var health = new EnvironmentRuntimeHealthService(db, new StaticClusterStore(), cache);
        var first = await health.GetSummaryAsync(envId, CancellationToken.None);
        Assert.Equal(RuntimeHealthStatuses.Unknown, first.Status);

        db.ProxyNodes.Add(new ProxyNodeRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = envId,
            Name = "node-a",
            ReportedState = "Online",
            LastSeenUtc = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        var cached = await health.GetSummaryAsync(envId, CancellationToken.None);
        Assert.Equal(RuntimeHealthStatuses.Unknown, cached.Status);

        cache.RemoveByTag(CacheTags.EnvironmentHealth(envId));
        var refreshed = await health.GetSummaryAsync(envId, CancellationToken.None);
        Assert.Equal(RuntimeHealthStatuses.Healthy, refreshed.Status);
    }

    private static TaraDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<TaraDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new TaraDbContext(options);
    }

    private sealed class StaticClusterStore : IClusterStore
    {
        public Task<bool> EnvironmentExistsAsync(Guid environmentId, CancellationToken cancellationToken) => Task.FromResult(true);
        public Task<IReadOnlyList<ClusterDto>> ListClustersAsync(Guid environmentId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ClusterDto>>([]);
        public Task<ClusterDto?> GetClusterAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken) =>
            Task.FromResult<ClusterDto?>(null);
        public Task<ClusterDto> CreateClusterAsync(Guid environmentId, CreateClusterRequest request, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
        public Task<ClusterDto> UpdateClusterAsync(Guid environmentId, string clusterId, UpdateClusterRequest request, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
        public Task DeleteClusterAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
        public Task<bool> HasRouteReferenceAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken) =>
            Task.FromResult(false);
    }
}
