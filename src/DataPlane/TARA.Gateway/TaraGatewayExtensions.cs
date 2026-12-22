using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Yarp.ReverseProxy;

namespace TARA.Gateway;

public static class TaraGatewayExtensions
{
    public static IServiceCollection AddTaraGateway(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<TaraGatewayOptions>(configuration.GetSection(TaraGatewayOptions.SectionName));
        services.Configure<TaraGatewayRateLimitOptions>(configuration.GetSection(TaraGatewayRateLimitOptions.SectionName));

        var rateLimit = configuration.GetSection(TaraGatewayRateLimitOptions.SectionName).Get<TaraGatewayRateLimitOptions>()
            ?? new TaraGatewayRateLimitOptions();
        if (rateLimit.UseRedis)
        {
            services.AddSingleton<IGatewayRateLimiter, RedisGatewayRateLimiter>();
        }
        else
        {
            services.AddSingleton<IGatewayRateLimiter, InMemoryGatewayRateLimiter>();
        }

        services.AddSingleton<IGatewayConcurrencyLimiter, InMemoryGatewayConcurrencyLimiter>();
        services.PostConfigure<TaraGatewayOptions>(o =>
        {
            if (o.AllowedOrigins.Length == 0)
            {
                o.EnableCors = false;
            }
        });
        services.AddSingleton<TaraGatewayPolicyProvider>();
        return services;
    }

    public static IReverseProxyApplicationBuilder UseTaraGateway(this IReverseProxyApplicationBuilder pipeline)
    {
        pipeline.UseMiddleware<GatewayEdgeMiddleware>();
        pipeline.UseMiddleware<GatewayAuthenticationMiddleware>();
        pipeline.UseMiddleware<TaraTenantIsolationMiddleware>();
        pipeline.UseMiddleware<GatewayConcurrencyMiddleware>();
        pipeline.UseMiddleware<GatewayRateLimitMiddleware>();
        return pipeline;
    }

}