using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TARA.Application.Abstractions;
using TARA.Persistence.Health;
using TARA.Persistence.Nodes;
using TARA.Persistence.Snapshots;
using TARA.Persistence.Gateway;
using TARA.Persistence.Links;
using TARA.Persistence.Release;
using TARA.Persistence.Intelligence;
using TARA.Persistence.Operations;
using TARA.Persistence.Stores;

namespace TARA.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddTaraPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("TARA_DB")
            ?? "Server=(localdb)\\mssqllocaldb;Database=TARA_DB;Trusted_Connection=True;TrustServerCertificate=True";

        if (configuration.GetValue("Tara:UseInMemoryDatabase", false))
        {
            services.AddDbContext<TaraDbContext>(options =>
                options.UseInMemoryDatabase(configuration.GetValue<string>("Tara:InMemoryDatabaseName") ?? "TARA_Test"));
        }
        else
        {
            services.AddDbContext<TaraDbContext>(options =>
                options.UseSqlServer(connectionString));
        }

        services.AddScoped<IClusterStore, ClusterStore>();
        services.AddScoped<TARA.Application.Abstractions.IRouteStore, RouteStore>();
        services.AddScoped<ProxyNodeSyncService>();
        services.AddScoped<EnvironmentRuntimeHealthService>();
        services.AddScoped<SnapshotPublishService>();
        services.AddScoped<ConfigurationVersionService>();
        services.AddScoped<SnapshotPublishPlanner>();
        services.AddScoped<ReleaseAdminService>();
        services.AddScoped<ReleaseChangePublisher>();
        services.AddScoped<PublishApprovalService>();
        services.AddScoped<IntelligenceAdminService>();
        services.AddScoped<MaintenanceService>();
        services.AddScoped<GitOpsSnapshotExporter>();
        services.AddScoped<GatewaySnapshotCompiler>();
        services.AddScoped<GatewayAdminService>();
        services.AddScoped<LinkTenantStore>();
        services.AddScoped<LinkSettingsService>();
        services.AddScoped<IDnsTxtResolver, DnsTxtResolver>();
        services.AddScoped<LinkDomainService>();
        services.AddScoped<LinkTaxonomyService>();
        services.AddScoped<LinkService>();
        services.AddScoped<LinkAnalyticsService>();
        services.AddScoped<LinkAnalyticsRollupService>();
        services.AddScoped<LinkAnalyticsExportService>();
        services.AddSingleton<LinkCacheMetrics>();
        services.AddSingleton<LinkCacheService>();
        services.AddScoped<LinkSecurityService>();
        services.AddSingleton<ILinkSecurityRateLimiter, LinkSecurityRateLimiter>();
        services.AddScoped<LinkQrService>();
        services.AddScoped<LinkImportExportService>();
        services.AddScoped<LinkModerationService>();
        services.AddScoped<LinkRoutingHistoryWriter>();
        services.AddScoped<LinkDestinationService>();
        services.AddScoped<LinkRoutingRuleService>();
        services.AddScoped<LinkExperimentService>();
        services.AddScoped<LinkHealthService>();
        services.AddScoped<LinkRoutingSimulatorService>();
        services.AddScoped<LinkRoutingTraceService>();
        services.AddScoped<LinkSnapshotCompiler>();
        services.AddScoped<IAuditWriter, AuditWriter>();
        services.AddScoped<IActivityLogWriter, ActivityLogWriter>();
        services.AddScoped<IErrorLogWriter, ErrorLogWriter>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();

        return services;
    }
}