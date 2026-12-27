using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using TARA.Contracts.Nodes;
using Yarp.ReverseProxy.Configuration;

namespace TARA.Runtime.Configuration;

public static class TaraRuntimeConfigurationExtensions
{
    public static IReverseProxyBuilder AddTaraProxyConfiguration(
        this IReverseProxyBuilder builder,
        IHostEnvironment environment,
        string proxyAppFolderName = "TARA.Proxy.Host")
    {
        builder.Services.AddSingleton<LkgSnapshotLoader>();
        builder.Services.AddSingleton<TaraProxyConfigProvider>(sp =>
            new TaraProxyConfigProvider(
                sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>(),
                sp.GetRequiredService<LkgSnapshotLoader>(),
                environment,
                sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<TaraProxyConfigProvider>>(),
                proxyAppFolderName));
        builder.Services.AddSingleton<IProxyConfigProvider>(sp => sp.GetRequiredService<TaraProxyConfigProvider>());

        return builder;
    }

    public static IServiceCollection AddTaraGracefulShutdownDrain(this IServiceCollection services)
    {
        services.AddSingleton<TaraGracefulDrainState>();
        services.AddHostedService<TaraGracefulDrainHostedService>();
        services.AddSingleton<INodeRuntimePresenceProvider, TaraProxyNodePresenceProvider>();
        return services;
    }

    public static IHealthChecksBuilder AddTaraLkgReadiness(
        this IHealthChecksBuilder builder,
        IHostEnvironment environment)
    {
        builder.Services.AddSingleton<ProxyReadinessHealthCheck>();
        builder.AddCheck<ProxyReadinessHealthCheck>("proxy-readiness", failureStatus: HealthStatus.Unhealthy, tags: ["ready"]);
        return builder;
    }
}