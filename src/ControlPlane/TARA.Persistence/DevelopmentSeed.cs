using Microsoft.EntityFrameworkCore;
using TARA.Persistence.Entities;

namespace TARA.Persistence;

public static class DevelopmentSeed
{
    public static readonly Guid DefaultEnvironmentId = Guid.Parse("11111111-1111-1111-1111-111111111101");
    public static readonly Guid DefaultProxyNodeId = Guid.Parse("22222222-2222-2222-2222-222222222201");

    public static async Task EnsureAsync(TaraDbContext db, CancellationToken cancellationToken = default)
    {
        if (await db.Environments.AnyAsync(cancellationToken))
        {
            if (!await db.ProxyNodes.AnyAsync(n => n.Id == DefaultProxyNodeId, cancellationToken))
            {
                var envId = await db.Environments
                    .Where(e => e.Id == DefaultEnvironmentId)
                    .Select(e => (Guid?)e.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (envId is not null)
                {
                    db.ProxyNodes.Add(new ProxyNodeRecord
                    {
                        Id = DefaultProxyNodeId,
                        EnvironmentId = envId.Value,
                        Name = "proxy-dev-1",
                    });
                    await db.SaveChangesAsync(cancellationToken);
                }
            }

            return;
        }

        db.Environments.Add(new EnvironmentRecord
        {
            Id = DefaultEnvironmentId,
            Name = "Development",
            IsProduction = false,
        });

        db.ProxyNodes.Add(new ProxyNodeRecord
        {
            Id = DefaultProxyNodeId,
            EnvironmentId = DefaultEnvironmentId,
            Name = "proxy-dev-1",
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}