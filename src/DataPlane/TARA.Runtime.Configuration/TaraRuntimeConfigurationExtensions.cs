using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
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

        if (!environment.IsDevelopment())
        {
            builder.Services.AddSingleton<LkgReadinessHealthCheck>();
        }

        return builder;
    }

    public static IHealthChecksBuilder AddTaraLkgReadiness(
        this IHealthChecksBuilder builder,
        IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            builder.AddCheck<LkgReadinessHealthCheck>("lkg-snapshot", failureStatus: HealthStatus.Unhealthy);
        }

        return builder;
    }
}