using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TARA.Application.Abstractions;
using TARA.Persistence.Snapshots;
using TARA.Persistence.Stores;

namespace TARA.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddTaraPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("TARA_DB")
            ?? "Server=(localdb)\\mssqllocaldb;Database=TARA_DB;Trusted_Connection=True;TrustServerCertificate=True";

        services.AddDbContext<TaraDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddScoped<IClusterStore, ClusterStore>();
        services.AddScoped<SnapshotPublishService>();

        return services;
    }
}