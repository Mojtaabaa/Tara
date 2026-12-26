using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace TARA.Persistence;

public static class DatabaseInitializer
{
    public static async Task ApplyMigrationsAndSeedDevelopmentAsync(this IHost host)
    {
        using var scope = host.Services.CreateScope();
        var env = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();

        if (db.Database.IsRelational())
        {
            await db.Database.MigrateAsync();
        }
        else
        {
            await db.Database.EnsureCreatedAsync();
        }

        var seedDefaults = env.IsDevelopment()
            || configuration.GetValue("Tara:Pilot:SeedDefaults", false);
        if (seedDefaults)
        {
            await DevelopmentSeed.EnsureAsync(db);
            await DevelopmentSeed.ApplySmokeOptionsAsync(db, configuration);
        }
    }
}