using Serilog;
using TARA.Application;
using TARA.Common;
using TARA.Common.Sandbox;
using TARA.Contracts;
using TARA.Persistence;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.AddTaraSandboxConfiguration("TARA.Management.API");
builder.Host.UseSerilog();

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddTaraApplication();
builder.Services.AddTaraPersistence(builder.Configuration);

var app = builder.Build();
await app.ApplyMigrationsAndSeedDevelopmentAsync();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/", () => Results.Json(new
{
    product = TaraMetadata.ProductName,
    apiVersion = TaraMetadata.ApiContractVersion,
    basePath = ApiRoutes.ManagementApiBase,
    sandbox = SandboxPathResolver.GetAppConfigurationDirectory("TARA.Management.API"),
}));

app.MapControllers();
app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

app.Run();

public partial class Program;