using Microsoft.EntityFrameworkCore;
using TARA.Application.Routing;
using TARA.Contracts.Routing;
using TARA.Persistence;
using TARA.Persistence.Entities;
using TARA.Persistence.Stores;

namespace TARA.UnitTests.Routing;

public class ClusterServiceTests
{
    [Fact]
    public async Task Delete_cluster_with_route_reference_returns_conflict()
    {
        await using var db = CreateDb();
        var envId = Guid.NewGuid();
        db.Environments.Add(new EnvironmentRecord { Id = envId, Name = "test", IsProduction = false });
        db.Clusters.Add(new ClusterRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = envId,
            ClusterId = "cluster-a",
            LoadBalancingPolicy = "RoundRobin",
        });
        db.Routes.Add(new RouteRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = envId,
            RouteId = "route-1",
            ClusterId = "cluster-a",
            MatchPath = "/{**catch-all}",
        });
        await db.SaveChangesAsync();

        var service = new ClusterService(new ClusterStore(db));

        var ex = await Assert.ThrowsAsync<ClusterConflictException>(() =>
            service.DeleteAsync(envId, "cluster-a", CancellationToken.None));

        Assert.Contains("referenced", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

  [Fact]
    public async Task Create_persists_multiple_destinations()
    {
        await using var db = CreateDb();
        var envId = Guid.NewGuid();
        db.Environments.Add(new EnvironmentRecord { Id = envId, Name = "test", IsProduction = false });
        await db.SaveChangesAsync();

        var service = new ClusterService(new ClusterStore(db));
        var created = await service.CreateAsync(
            envId,
            new CreateClusterRequest(
                "cluster-b",
                "LeastRequests",
                [
                    new DestinationDto("mock-1", "http://127.0.0.1:5101/", 100, true),
                    new DestinationDto("mock-2", "http://127.0.0.1:5102/", 50, true),
                ]),
            CancellationToken.None);

        Assert.Equal(2, created.Destinations.Count);
        Assert.Equal("LeastRequests", created.Policy);
    }

    private static TaraDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<TaraDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new TaraDbContext(options);
    }
}