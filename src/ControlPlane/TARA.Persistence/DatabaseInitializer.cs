using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace TARA.Persistence;

public static class DatabaseInitializer
{
    public static async Task ApplyMigrationsAndSeedDevelopmentAsync(this IHost host)
    {
        using var scope = host.Services.CreateScope();
        var env = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();

        await db.Database.MigrateAsync();

        if (env.IsDevelopment())
        {
            await DevelopmentSeed.EnsureAsync(db);
        }
    }
}