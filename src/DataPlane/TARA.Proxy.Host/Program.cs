using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);

var configOverridePath = Environment.GetEnvironmentVariable("TARA_CONFIG_OVERRIDE");
if (!string.IsNullOrWhiteSpace(configOverridePath))
{
    builder.Configuration.AddJsonFile(configOverridePath, optional: false, reloadOnChange: false);
}

builder.Host
    .UseSerilog()
    .UseWindowsService(options => options.ServiceName = "TARA.Proxy");

builder.Services.AddHealthChecks();
builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

app.MapGet("/", () => Results.Json(new
{
    service = "TARA.Proxy.Host",
    plane = "Data",
}));

app.MapReverseProxy();

app.Run();

public partial class Program;