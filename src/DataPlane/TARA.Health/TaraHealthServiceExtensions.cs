using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TARA.Health.CircuitBreaker;
using TARA.Health.Resilience;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Health;

namespace TARA.Health;

public static class TaraHealthServiceExtensions
{
    public static IReverseProxyBuilder AddTaraHealthPolicies(this IReverseProxyBuilder builder)
    {
        builder.Services.AddSingleton<TaraDestinationCircuitRegistry>();
        builder.Services.AddSingleton<IAvailableDestinationsPolicy, TaraHealthyOnlyDestinationsPolicy>();
        return builder;
    }

    public static IServiceCollection AddTaraProxyResilience(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<TaraCircuitBreakerOptions>(configuration.GetSection(TaraCircuitBreakerOptions.SectionName));
        return services;
    }

    public static IApplicationBuilder UseTaraProxyResilience(this IApplicationBuilder app)
    {
        app.UseMiddleware<TaraNonIdempotentRetryGuardMiddleware>();
        app.UseMiddleware<TaraCircuitBreakerOutcomeMiddleware>();
        return app;
    }
}