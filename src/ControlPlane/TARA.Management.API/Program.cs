using Serilog;
using TARA.Application;
using TARA.Common;
using TARA.Contracts;
using TARA.Persistence;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddTaraApplication();
builder.Services.AddTaraPersistence(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/", () => Results.Json(new
{
    product = TaraMetadata.ProductName,
    apiVersion = TaraMetadata.ApiContractVersion,
    basePath = ApiRoutes.ManagementApiBase,
}));

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

app.Run();

public partial class Program;