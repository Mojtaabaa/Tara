using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Serilog;
using TARA.Application;
using TARA.Common;
using TARA.Common.Sandbox;
using TARA.Contracts;
using TARA.Management.API.Security;
using TARA.Persistence;
using TARA.Telemetry;
using TARA.Contracts.Security;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.AddTaraSandboxConfiguration("TARA.Management.API");
builder.WebHost.ConfigureTaraNodeMtlsKestrel();
builder.Host
    .UseSerilog()
    .UseWindowsService(options => options.ServiceName = "TARA.Management.API");

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks()
    .AddCheck("live", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddDbContextCheck<TaraDbContext>("database", tags: ["ready"]);
builder.Services.AddTaraTelemetry(builder.Configuration, "TARA.Management.API");
builder.Services.AddHttpClient();
builder.Services.AddTaraJwtAuth(builder.Configuration);
builder.Services.AddTaraNodeMtls(builder.Configuration);
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(
                "http://localhost:5173",
                "http://127.0.0.1:5173",
                "http://localhost:4173")
            .AllowAnyHeader()
            .AllowAnyMethod());
});
builder.Services.AddTaraApplication();
builder.Services.AddTaraPersistence(builder.Configuration);
builder.Services.AddSingleton<TARA.Management.API.Integrations.LoggingIntegrationBroker>();
builder.Services.AddSingleton<TARA.Management.API.Integrations.RabbitMqPublisher>();
builder.Services.AddSingleton<TARA.Management.API.Integrations.IIntegrationBroker, TARA.Management.API.Integrations.RabbitMqIntegrationBroker>();
builder.Services.AddHostedService<TARA.Management.API.Integrations.OutboxDispatcherHostedService>();
builder.Services.AddHostedService<TARA.Management.API.Release.CanaryReleaseWatchdogHostedService>();
builder.Services.AddScoped<TARA.Management.API.Analytics.AnalyticsRollupService>();
builder.Services.AddHostedService<TARA.Management.API.Analytics.AnalyticsRollupHostedService>();
builder.Services.AddScoped<TARA.Management.API.Console.OperatorDashboardSnapshotService>();
builder.Services.AddSingleton<TARA.Management.API.Console.SlaAlertDispatchStateStore>();
builder.Services.AddSingleton<TARA.Management.API.Console.SlaWebhookDelivery>();
builder.Services.AddHostedService<TARA.Management.API.Console.SlaAlertHostedService>();

var app = builder.Build();
await app.ApplyMigrationsAndSeedDevelopmentAsync();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseTaraExceptionLogging();
app.UseCors();
app.UseTaraCorrelationId();
app.UseAuthentication();
app.UseTaraNodeClientCertificateAuthentication();
app.UseTaraAuditLogging();
app.UseTaraActivityLogging();
app.UseAuthorization();

app.MapGet("/", () => Results.Json(new
{
    product = TaraMetadata.ProductName,
    apiVersion = TaraMetadata.ApiContractVersion,
    basePath = ApiRoutes.ManagementApiBase,
    sandbox = SandboxPathResolver.GetAppConfigurationDirectory("TARA.Management.API"),
})).AllowAnonymous();

app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live"),
}).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
}).AllowAnonymous();
app.MapTaraMetrics(TaraPolicies.Viewer);

app.Run();

public partial class Program;