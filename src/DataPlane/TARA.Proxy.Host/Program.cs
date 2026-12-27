using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Serilog;
using TARA.Balancing;
using TARA.Common.Sandbox;
using TARA.Health;
using TARA.Health.CircuitBreaker;
using TARA.Health.OutlierDetection;
using TARA.Runtime.Configuration;
using TARA.Node.Agent;
using TARA.Gateway;
using TARA.LinkResolver;
using TARA.Telemetry;
using TARA.Contracts.Intelligence;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.AddTaraSandboxConfiguration("TARA.Proxy.Host");

builder.Host
    .UseSerilog()
    .UseWindowsService(options => options.ServiceName = "TARA.Proxy");

builder.Services.AddTaraTelemetry(builder.Configuration, "TARA.Proxy");
builder.Services.AddTaraProxyResilience(builder.Configuration);
builder.Services.AddTaraGracefulShutdownDrain();
builder.Services.AddTaraNodeAgent(builder.Configuration);
builder.Services
    .AddHealthChecks()
    .AddCheck("live", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddTaraLkgReadiness(builder.Environment);
builder.Services.AddTaraForwardedHeaders(builder.Configuration);
var reverseProxyBuilder = builder.Services
    .AddReverseProxy()
    .AddTaraHealthPolicies()
    .AddTaraBalancingPolicies()
    .AddTaraCorrelationForwarding()
    .AddTaraUpstreamForwardedHeaders()
    .AddTaraProxyConfiguration(builder.Environment);
builder.Services.AddTaraRequestLimits(builder.Configuration, reverseProxyBuilder);
builder.Services.AddTaraGateway(builder.Configuration);
builder.Services.AddTaraLinkResolver(builder.Configuration);
builder.Services.AddHttpClient("TaraShadowMirror", c => c.Timeout = TimeSpan.FromSeconds(3));
builder.Services.AddHostedService<TARA.Proxy.Host.Intelligence.IntelligenceBundlePollingHostedService>();

builder.Services.Configure<HostOptions>(options =>
    options.ShutdownTimeout = TimeSpan.FromSeconds(30));

var app = builder.Build();

app.UseWebSockets();
app.UseTaraSpoofedForwardedHeaderSanitizer();
app.UseForwardedHeaders();
app.UseTaraRequestLimits();
app.UseTaraCorrelationId();
app.UseMiddleware<TaraEnvironmentGuardMiddleware>();
app.UseMiddleware<TaraApiVersionRoutingMiddleware>();
app.UseMiddleware<TaraResponseCacheMiddleware>();
app.UseMiddleware<TaraAnalyticsMiddleware>();
app.UseMiddleware<TaraShadowMirroringMiddleware>();
app.UseTaraLinkResolver();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live"),
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
});
app.MapTaraOpsDrain();
app.MapTaraMetrics();

app.MapGet("/", () => Results.Json(new
{
    service = "TARA.Proxy.Host",
    plane = "Data",
    sandbox = SandboxPathResolver.GetAppConfigurationDirectory("TARA.Proxy.Host"),
}));

app.MapGet("/health/details", (
    IConfiguration configuration,
    LinkResolverPolicyProvider linkPolicies,
    LinkResolverReadinessHealthCheck linkReadiness,
    ILinkEventSink linkEvents) => Results.Json(new
{
    service = "TARA.Proxy.Host",
    plane = "Data",
    utc = DateTime.UtcNow,
    link = new
    {
        resolverEnabled = configuration.GetValue("Tara:Link:ResolverEnabled", false),
        snapshotVersion = linkPolicies.ActiveVersion,
        snapshotValid = linkPolicies.HasValidSnapshot,
        analyticsQueueDepth = linkEvents.QueueDepth,
        analyticsEventsDropped = linkEvents.DroppedCount,
    },
})).AllowAnonymous();

app.MapGet("/ops/analytics/summary", (TaraAnalyticsCollector collector) =>
    Results.Json(collector.GetSummary()));

app.MapGet("/ops/analytics/tenants", (TaraAnalyticsCollector collector) =>
    Results.Json(collector.GetTenantUsage()));

app.MapGet("/ops/analytics/canary", (TaraAnalyticsCollector collector) =>
    Results.Json(collector.GetCanarySummary()));

app.MapPost("/ops/intelligence/resource-metrics", (
    DestinationResourceMetricDto metric,
    IntelligenceRuntimeStore runtime) =>
{
    runtime.ReportResource(metric);
    return Results.Accepted();
});

app.UseMiddleware<EwmaLatencyRecordingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapGet("/_debug/circuit/{destinationId}", (string destinationId, TaraDestinationCircuitRegistry registry) =>
        Results.Json(new { destinationId, open = registry.IsOpen(destinationId) }));

    app.MapGet("/_debug/outlier/{destinationId}", (string destinationId, TaraDestinationOutlierRegistry registry) =>
        Results.Json(new { destinationId, ejected = registry.IsEjected(destinationId) }));
}

app.MapReverseProxy(proxy => proxy
        .UseTaraGateway()
        .UseTaraProxyResilience())
    .WithRequestTimeout("TaraDefault");

app.Run();

public partial class Program;