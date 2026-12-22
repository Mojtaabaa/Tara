using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Nodes;
using TARA.Persistence;
using TARA.Persistence.Entities;
using TARA.Persistence.Nodes;

namespace TARA.UnitTests.Nodes;

public class ProxyNodeMtlsThumbprintTests
{
    [Fact]
    public async Task Set_thumbprint_resolves_for_mtls_lookup()
    {
        var envId = Guid.NewGuid();
        await using var db = CreateDb();
        db.Environments.Add(new EnvironmentRecord { Id = envId, Name = "Test", IsProduction = false });
        var nodeId = Guid.NewGuid();
        db.ProxyNodes.Add(new ProxyNodeRecord
        {
            Id = nodeId,
            EnvironmentId = envId,
            Name = "node-a",
        });
        await db.SaveChangesAsync();

        var sut = new ProxyNodeSyncService(db, null!);
        var thumb = "ABCDEF01" + new string('0', 32);
        await sut.SetClientCertificateThumbprintAsync(
            envId,
            nodeId,
            new UpdateProxyNodeClientCertificateRequest(thumb),
            CancellationToken.None);

        var resolved = await sut.ResolveNodeIdByClientCertificateThumbprintAsync(thumb, CancellationToken.None);
        Assert.Equal(nodeId, resolved);
    }

    private static TaraDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<TaraDbContext>()
            .UseInMemoryDatabase($"mtls-thumb-{Guid.NewGuid():N}")
            .Options;
        return new TaraDbContext(options);
    }
}