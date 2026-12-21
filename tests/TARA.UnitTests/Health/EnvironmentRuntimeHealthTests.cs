using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Health;
using TARA.Contracts.Nodes;
using TARA.Persistence;
using TARA.Persistence.Entities;
using TARA.Persistence.Health;

namespace TARA.UnitTests.Health;

public class EnvironmentRuntimeHealthTests
{
    [Fact]
    public async Task No_nodes_returns_unknown_and_not_stale_inventory()
    {
        await using var db = CreateDb();
        var envId = Guid.NewGuid();
        db.Environments.Add(new EnvironmentRecord { Id = envId, Name = "Test", IsProduction = false });
        await db.SaveChangesAsync();

        var service = new EnvironmentRuntimeHealthService(db, new FakeClusterStore());
        var summary = await service.GetSummaryAsync(envId);

        Assert.Equal(RuntimeHealthStatuses.Unknown, summary.Status);
        Assert.False(summary.Stale);
        Assert.Empty(summary.Destinations);
    }

    [Fact]
    public async Task Online_node_on_active_version_is_healthy()
    {
        await using var db = CreateDb();
        var envId = Guid.NewGuid();
        var nodeId = Guid.NewGuid();
        db.Environments.Add(new EnvironmentRecord { Id = envId, Name = "Test", IsProduction = false });
        db.EnvironmentStates.Add(new EnvironmentStateRecord
        {
            EnvironmentId = envId,
            ActiveVersionNumber = 2,
            ActiveSha256 = new string('a', 64),
        });
        db.ProxyNodes.Add(new ProxyNodeRecord
        {
            Id = nodeId,
            EnvironmentId = envId,
            Name = "n1",
            ReportedAppliedVersion = 2,
            ReportedState = NodePresenceStates.Online,
            LastSeenUtc = DateTime.UtcNow,
        });
        db.NodeConfigurationStates.Add(new NodeConfigurationStateRecord
        {
            NodeId = nodeId,
            VersionNumber = 2,
            State = NodeAckStates.Applied,
            AppliedUtc = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var service = new EnvironmentRuntimeHealthService(db, new FakeClusterStore());
        var summary = await service.GetSummaryAsync(envId);

        Assert.Equal(RuntimeHealthStatuses.Healthy, summary.Status);
        Assert.False(summary.Stale);
    }

  [Fact]
    public async Task Version_lag_marks_degraded_and_stale()
    {
        await using var db = CreateDb();
        var envId = Guid.NewGuid();
        var nodeId = Guid.NewGuid();
        db.Environments.Add(new EnvironmentRecord { Id = envId, Name = "Test", IsProduction = false });
        db.EnvironmentStates.Add(new EnvironmentStateRecord
        {
            EnvironmentId = envId,
            ActiveVersionNumber = 3,
            ActiveSha256 = new string('b', 64),
        });
        db.ProxyNodes.Add(new ProxyNodeRecord
        {
            Id = nodeId,
            EnvironmentId = envId,
            Name = "n1",
            ReportedAppliedVersion = 2,
            ReportedState = NodePresenceStates.Online,
            LastSeenUtc = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var service = new EnvironmentRuntimeHealthService(db, new FakeClusterStore());
        var summary = await service.GetSummaryAsync(envId);

        Assert.Equal(RuntimeHealthStatuses.Degraded, summary.Status);
        Assert.True(summary.Stale);
    }

    private static TaraDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<TaraDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new TaraDbContext(options);
    }

    private sealed class FakeClusterStore : Application.Abstractions.IClusterStore
    {
        public Task<bool> EnvironmentExistsAsync(Guid environmentId, CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task<IReadOnlyList<Contracts.Routing.ClusterDto>> ListClustersAsync(
            Guid environmentId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Contracts.Routing.ClusterDto>>([]);

        public Task<Contracts.Routing.ClusterDto?> GetClusterAsync(
            Guid environmentId,
            string clusterId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Contracts.Routing.ClusterDto?>(null);

        public Task<Contracts.Routing.ClusterDto> CreateClusterAsync(
            Guid environmentId,
            Contracts.Routing.CreateClusterRequest request,
            CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        public Task<Contracts.Routing.ClusterDto> UpdateClusterAsync(
            Guid environmentId,
            string clusterId,
            Contracts.Routing.UpdateClusterRequest request,
            CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        public Task DeleteClusterAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        public Task<bool> HasRouteReferenceAsync(
            Guid environmentId,
            string clusterId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);
    }
}