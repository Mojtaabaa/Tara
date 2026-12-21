using Serilog;

namespace TARA.Poc.Proxy;

public class Program
{
    public static void Main(string[] args)
    {
        Log.Logger = new LoggerConfiguration()
            .WriteTo.Console()
            .CreateLogger();

        var builder = WebApplication.CreateBuilder(args);

        builder.Host
            .UseSerilog()
            .UseWindowsService(options => options.ServiceName = "TARA.Poc.Proxy");

        builder.Services.AddHealthChecks();
        builder.Services
            .AddReverseProxy()
            .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

        var app = builder.Build();

        app.MapHealthChecks("/health/live");
        app.MapHealthChecks("/health/ready");

        app.MapGet("/", () => Results.Json(new
        {
            service = "TARA.Poc.Proxy",
            description = "YARP PoC — see poc/README.md",
        }));

        app.MapReverseProxy();

        app.Run();
    }
}