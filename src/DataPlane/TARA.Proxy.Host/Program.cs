using Serilog;
using TARA.Balancing;
using TARA.Common.Sandbox;
using TARA.Health;
using TARA.Runtime.Configuration;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.AddTaraSandboxConfiguration("TARA.Proxy.Host");

builder.Host
    .UseSerilog()
    .UseWindowsService(options => options.ServiceName = "TARA.Proxy");

builder.Services
    .AddHealthChecks()
    .AddTaraLkgReadiness(builder.Environment);
builder.Services
    .AddReverseProxy()
    .AddTaraHealthPolicies()
    .AddTaraBalancingPolicies()
    .AddTaraProxyConfiguration(builder.Environment);

var app = builder.Build();

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

app.MapGet("/", () => Results.Json(new
{
    service = "TARA.Proxy.Host",
    plane = "Data",
    sandbox = SandboxPathResolver.GetAppConfigurationDirectory("TARA.Proxy.Host"),
}));

app.MapReverseProxy();

app.Run();

public partial class Program;