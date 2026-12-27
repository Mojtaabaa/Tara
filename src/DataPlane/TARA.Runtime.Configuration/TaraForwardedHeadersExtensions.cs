using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Transforms;

namespace TARA.Runtime.Configuration;

public static class TaraForwardedHeadersExtensions
{
    private static readonly string[] AlwaysStrip =
    [
        "X-Forwarded-Prefix",
        "X-Real-IP",
        "Forwarded",
    ];

    private static readonly string[] ForwardedHeaders =
    [
        "X-Forwarded-For",
        "X-Forwarded-Proto",
        "X-Forwarded-Host",
    ];

    /// <summary>
    /// Registers fail-closed forwarded-header handling. By default (no configuration or
    /// <c>Tara:ForwardedHeaders:Enabled=true</c>) no proxy is trusted and client supplied forwarded headers are stripped.
    /// Configure <c>KnownProxies</c> (IPs) and/or <c>KnownNetworks</c> (CIDR) plus <c>ForwardLimit</c> to opt in.
    /// </summary>
    public static IServiceCollection AddTaraForwardedHeaders(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton(sp => new TaraForwardedHeadersPolicy(
            configuration,
            sp.GetRequiredService<ILogger<TaraForwardedHeadersPolicy>>()));
        services.AddOptions<ForwardedHeadersOptions>()
            .Configure<TaraForwardedHeadersPolicy>((options, policy) => policy.ApplyTo(options));
        return services;
    }

    public static IApplicationBuilder UseTaraSpoofedForwardedHeaderSanitizer(this IApplicationBuilder app)
    {
        var policy = app.ApplicationServices.GetRequiredService<TaraForwardedHeadersPolicy>();
        var logger = app.ApplicationServices.GetService<ILoggerFactory>()?.CreateLogger("TARA.ForwardedHeaders");

        return app.Use(async (context, next) =>
        {
            var trustedPeer = policy.IsTrustedProxy(context.Connection.RemoteIpAddress);
            if (!trustedPeer && logger is not null && context.Connection.RemoteIpAddress is not null)
            {
                // Debug-level only: do not log per-request noise at information level for untrusted spoof attempts.
                logger.LogDebug(
                    "Stripping forwarded headers from untrusted peer {RemoteIp}.",
                    context.Connection.RemoteIpAddress);
            }

            foreach (var header in AlwaysStrip)
                context.Request.Headers.Remove(header);

            foreach (var header in ForwardedHeaders)
            {
                var accepted = trustedPeer && header switch
                {
                    "X-Forwarded-For" => policy.AcceptXForwardedFor,
                    "X-Forwarded-Proto" => policy.AcceptXForwardedProto,
                    "X-Forwarded-Host" => policy.AcceptXForwardedHost,
                    _ => false,
                };
                if (!accepted)
                    context.Request.Headers.Remove(header);
            }

            await next(context);
        });
    }

    public static IReverseProxyBuilder AddTaraUpstreamForwardedHeaders(this IReverseProxyBuilder builder)
    {
        builder.AddTransforms(transforms =>
        {
            transforms.AddRequestTransform(context =>
            {
                var request = context.HttpContext.Request;
                var remoteIp = context.HttpContext.Connection.RemoteIpAddress?.ToString();
                if (!string.IsNullOrWhiteSpace(remoteIp))
                {
                    context.ProxyRequest.Headers.Remove("X-Forwarded-For");
                    context.ProxyRequest.Headers.TryAddWithoutValidation("X-Forwarded-For", remoteIp);
                }

                var scheme = request.Scheme;
                var host = request.Host.Value;
                if (!string.IsNullOrWhiteSpace(scheme))
                {
                    context.ProxyRequest.Headers.Remove("X-Forwarded-Proto");
                    context.ProxyRequest.Headers.TryAddWithoutValidation("X-Forwarded-Proto", scheme);
                }

                if (!string.IsNullOrWhiteSpace(host))
                {
                    context.ProxyRequest.Headers.Remove("X-Forwarded-Host");
                    context.ProxyRequest.Headers.TryAddWithoutValidation("X-Forwarded-Host", host);
                }

                return ValueTask.CompletedTask;
            });
        });

        return builder;
    }
}
