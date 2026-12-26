using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Application.Configuration;
using TARA.Application.Routing;
using TARA.Application.Snapshots;
using TARA.Contracts.Configuration;
using TARA.Contracts.Routing;
using TARA.Persistence;
using TARA.Persistence.Stores;

namespace TARA.UnitTests.Configuration;

public class ConfigurationPortabilityServiceTests
{
    private static readonly Guid EnvironmentId = Guid.Parse("11111111-1111-1111-1111-111111111101");

    [Fact]
    public async Task Import_upserts_clusters_without_secrets()
    {
        await using var db = CreateDb();
        await SeedEnvironmentAsync(db);

        var store = new ClusterStore(db);
        var routeStore = new RouteStore(db);
        var clusterService = new ClusterService(store);
        var routeCatalog = new EnvironmentRouteCatalog(routeStore);
        var service = new ConfigurationPortabilityService(store, routeStore, clusterService, routeCatalog);

        var export = await service.ExportAsync(EnvironmentId, CancellationToken.None);
        Assert.Equal(2, export.SchemaVersion);
        Assert.Equal(0, export.Routes.Count);

        var imported = await service.ImportAsync(
            EnvironmentId,
            new ConfigurationImportRequest(
                ConfigurationPortabilityService.CurrentSchemaVersion,
                [
                    new CreateClusterRequest(
                        "imported",
                        "RoundRobin",
                        [new DestinationDto("d1", "http://127.0.0.1:5101/", 100, true)]),
                ]),
            CancellationToken.None);

        Assert.Contains(imported, c => c.Id == "imported");
    }

    private static TaraDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<TaraDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new TaraDbContext(options);
    }

    private static async Task SeedEnvironmentAsync(TaraDbContext db)
    {
        db.Environments.Add(new Persistence.Entities.EnvironmentRecord
        {
            Id = EnvironmentId,
            Name = "test",
        });
        await db.SaveChangesAsync();
    }
}