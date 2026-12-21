using Serilog;
using TARA.Balancing;
using TARA.Common.Sandbox;
using TARA.Health;
using TARA.Runtime.Configuration;
using TARA.Telemetry;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.AddTaraSandboxConfiguration("TARA.Proxy.Host");

builder.Host
    .UseSerilog()
    .UseWindowsService(options => options.ServiceName = "TARA.Proxy");

builder.Services.AddTaraTelemetry(builder.Configuration, "TARA.Proxy");
builder.Services
    .AddHealthChecks()
    .AddTaraLkgReadiness(builder.Environment);
builder.Services
    .AddReverseProxy()
    .AddTaraHealthPolicies()
    .AddTaraBalancingPolicies()
    .AddTaraCorrelationForwarding()
    .AddTaraProxyConfiguration(builder.Environment);

var app = builder.Build();

app.UseTaraCorrelationId();

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");
app.MapTaraMetrics();

app.MapGet("/", () => Results.Json(new
{
    service = "TARA.Proxy.Host",
    plane = "Data",
    sandbox = SandboxPathResolver.GetAppConfigurationDirectory("TARA.Proxy.Host"),
}));

app.MapReverseProxy();

app.Run();

public partial class Program;