using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace TARA.LinkResolver;

public static class TaraLinkResolverExtensions
{
    public static IServiceCollection AddTaraLinkResolver(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<LinkResolverOptions>(configuration.GetSection(LinkResolverOptions.SectionName));
        services.AddSingleton<LinkMetrics>();
        services.AddSingleton<LinkResolverPolicyProvider>();
        services.AddSingleton<LinkEventSink>();
        services.AddSingleton<ILinkEventSink>(sp => sp.GetRequiredService<LinkEventSink>());
        services.AddSingleton<ILinkRateLimiter, InMemoryLinkRateLimiter>();
        services.AddHttpClient("TaraLinkAnalytics", client => client.Timeout = TimeSpan.FromSeconds(5));
        services.AddHostedService<LinkEventDispatchService>();
        services.AddSingleton<LinkResolverReadinessHealthCheck>();
        services.AddHealthChecks().AddCheck<LinkResolverReadinessHealthCheck>("link-resolver-readiness", tags: ["ready"]);
        return services;
    }

    public static IApplicationBuilder UseTaraLinkResolver(this IApplicationBuilder app) =>
        app.UseMiddleware<LinkResolverMiddleware>();
}

public sealed class LinkResolverReadinessHealthCheck(
    IOptions<LinkResolverOptions> options,
    LinkResolverPolicyProvider provider) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (!options.Value.ResolverEnabled)
            return Task.FromResult(HealthCheckResult.Healthy("Link resolver is disabled."));

        return Task.FromResult(provider.HasValidSnapshot
            ? HealthCheckResult.Healthy($"Link snapshot version {provider.ActiveVersion} loaded.")
            : HealthCheckResult.Unhealthy("No valid link snapshot is loaded."));
    }
}
