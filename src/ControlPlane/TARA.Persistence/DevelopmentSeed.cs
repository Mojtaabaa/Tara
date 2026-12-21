using Microsoft.EntityFrameworkCore;
using TARA.Persistence.Entities;

namespace TARA.Persistence;

public static class DevelopmentSeed
{
    public static readonly Guid DefaultEnvironmentId = Guid.Parse("11111111-1111-1111-1111-111111111101");

    public static async Task EnsureAsync(TaraDbContext db, CancellationToken cancellationToken = default)
    {
        if (await db.Environments.AnyAsync(cancellationToken))
        {
            return;
        }

        db.Environments.Add(new EnvironmentRecord
        {
            Id = DefaultEnvironmentId,
            Name = "Development",
            IsProduction = false,
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}