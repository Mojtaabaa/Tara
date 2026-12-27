using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using TARA.Contracts.Telemetry;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Transforms;

namespace TARA.Telemetry;

public static class TaraTelemetryExtensions
{
    public static IServiceCollection AddTaraTelemetry(
        this IServiceCollection services,
        IConfiguration configuration,
        string serviceName)
    {
        var options = configuration.GetSection(TaraTelemetryOptions.SectionName).Get<TaraTelemetryOptions>()
            ?? new TaraTelemetryOptions();
        services.Configure<TaraTelemetryOptions>(configuration.GetSection(TaraTelemetryOptions.SectionName));

        services.AddSingleton<TaraAnalyticsCollector>();
        services.AddSingleton<IHealthCheckPublisher, TaraHealthMetricsPublisher>();
        services.Configure<HealthCheckPublisherOptions>(publisherOptions =>
        {
            publisherOptions.Delay = TimeSpan.FromSeconds(5);
            publisherOptions.Period = TimeSpan.FromSeconds(30);
        });

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddMeter(TaraMeters.Health)
                    .AddMeter(TaraMeters.Link)
                    .AddPrometheusExporter();

                if (options.EnableOtlpExporter)
                {
                    metrics.AddOtlpExporter(otlp =>
                        otlp.Endpoint = new Uri(options.OtlpEndpoint));
                }
            })
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation(asp =>
                    {
                        asp.Filter = context =>
                            !context.Request.Path.StartsWithSegments("/metrics", StringComparison.OrdinalIgnoreCase);

                        asp.EnrichWithHttpRequest = (activity, request) =>
                        {
                            activity.DisplayName = $"{request.Method} {request.Path}";
                            activity.SetTag("http.route", request.Path.Value);
                        };
                    })
                    .AddHttpClientInstrumentation(http =>
                    {
                        http.EnrichWithHttpRequestMessage = (activity, request) =>
                        {
                            if (request.RequestUri is { } uri)
                            {
                                activity.SetTag("http.url", $"{uri.Scheme}://{uri.Host}{uri.AbsolutePath}");
                            }
                        };
                    });

                if (options.EnableOtlpExporter)
                {
                    tracing.AddOtlpExporter(otlp =>
                        otlp.Endpoint = new Uri(options.OtlpEndpoint));
                }
            });

        return services;
    }

    public static IReverseProxyBuilder AddTaraCorrelationForwarding(this IReverseProxyBuilder builder)
    {
        builder.AddTransforms(transformBuilder =>
        {
            transformBuilder.AddRequestTransform(context =>
            {
                var correlationId = context.HttpContext.TraceIdentifier;
                if (!string.IsNullOrWhiteSpace(correlationId))
                {
                    context.ProxyRequest.Headers.Remove(TaraTelemetryHeaders.CorrelationId);
                    context.ProxyRequest.Headers.TryAddWithoutValidation(
                        TaraTelemetryHeaders.CorrelationId,
                        correlationId);
                }

                var activity = Activity.Current;
                if (activity is not null)
                {
                    var traceparent = activity.Id;
                    if (!string.IsNullOrWhiteSpace(traceparent))
                    {
                        context.ProxyRequest.Headers.Remove("traceparent");
                        context.ProxyRequest.Headers.TryAddWithoutValidation("traceparent", traceparent);
                    }
                }

                return ValueTask.CompletedTask;
            });
        });

        return builder;
    }

    public static IApplicationBuilder UseTaraCorrelationId(this IApplicationBuilder app) =>
        app.UseMiddleware<CorrelationIdMiddleware>();

    public static IEndpointRouteBuilder MapTaraMetrics(
        this IEndpointRouteBuilder endpoints,
        string? authorizationPolicy = null)
    {
        var metrics = endpoints.MapPrometheusScrapingEndpoint("/metrics");
        if (string.IsNullOrWhiteSpace(authorizationPolicy))
        {
            metrics.AllowAnonymous();
        }
        else
        {
            metrics.RequireAuthorization(authorizationPolicy);
        }

        return endpoints;
    }
}