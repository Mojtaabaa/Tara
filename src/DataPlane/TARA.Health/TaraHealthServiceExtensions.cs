using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TARA.Health.CircuitBreaker;
using TARA.Health.OutlierDetection;
using TARA.Health.ProbeReporting;
using TARA.Health.Resilience;
using TARA.Contracts.Nodes;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Health;

namespace TARA.Health;

public static class TaraHealthServiceExtensions
{
    public static IReverseProxyBuilder AddTaraHealthPolicies(this IReverseProxyBuilder builder)
    {
        builder.Services.AddSingleton<TaraDestinationCircuitRegistry>();
        builder.Services.AddSingleton<TaraDestinationOutlierRegistry>();
        builder.Services.AddSingleton<IAvailableDestinationsPolicy, TaraHealthyOnlyDestinationsPolicy>();
        builder.Services.AddSingleton<TaraYarpDestinationHealthCollector>();
        builder.Services.RemoveAll<INodeDestinationProbeProvider>();
        builder.Services.AddSingleton<INodeDestinationProbeProvider, TaraYarpNodeDestinationProbeProvider>();
        return builder;
    }

    public static IServiceCollection AddTaraProxyResilience(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<TaraCircuitBreakerOptions>(configuration.GetSection(TaraCircuitBreakerOptions.SectionName));
        services.Configure<TaraOutlierDetectionOptions>(configuration.GetSection(TaraOutlierDetectionOptions.SectionName));
        services.Configure<TaraSafeRetryOptions>(configuration.GetSection(TaraSafeRetryOptions.SectionName));
        return services;
    }

    public static IReverseProxyApplicationBuilder UseTaraProxyResilience(this IReverseProxyApplicationBuilder pipeline)
    {
        pipeline.UseMiddleware<TaraNonIdempotentRetryGuardMiddleware>();
        pipeline.UseMiddleware<TaraSafeUpstreamRetryMiddleware>();
        pipeline.UseMiddleware<TaraCircuitBreakerOutcomeMiddleware>();
        return pipeline;
    }
}