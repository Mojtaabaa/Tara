using System.Net.WebSockets;
using System.Text;
using Serilog;

namespace TARA.Poc.MockBackend;

public class Program
{
    public static void Main(string[] args)
    {
        var instanceId = Environment.GetEnvironmentVariable("TARA_INSTANCE_ID")
            ?? args.FirstOrDefault(a => a.StartsWith("--instance=", StringComparison.OrdinalIgnoreCase))?.Split('=')[1]
            ?? "mock-1";

        Log.Logger = new LoggerConfiguration()
            .WriteTo.Console()
            .CreateLogger();

        var builder = WebApplication.CreateBuilder(args);
        builder.Host.UseSerilog();

        var app = builder.Build();

        app.UseWebSockets();

        app.MapGet("/health", () =>
            IsHealthy() ? Results.Ok(new { status = "Healthy", instanceId }) : Results.StatusCode(503));

        app.MapGet("/health/ready", () =>
            IsHealthy() ? Results.Ok(new { status = "Healthy", instanceId }) : Results.StatusCode(503));

        app.MapGet("/", (HttpContext ctx) => Results.Json(new
        {
            service = "TARA.Poc.MockBackend",
            instanceId,
            path = ctx.Request.Path.Value,
            host = ctx.Request.Host.Value,
        }));

        app.MapGet("/api/{**remainder}", (HttpContext ctx, string? remainder) => Results.Json(new
        {
            instanceId,
            route = $"/api/{remainder}",
            method = ctx.Request.Method,
        }));

        app.MapGet("/api/circuit-fail", () => Results.StatusCode(StatusCodes.Status500InternalServerError));

        app.MapGet("/api/flaky", FlakyHandler);
        app.MapPost("/api/flaky", FlakyHandler);

        IResult FlakyHandler()
        {
            if (TryConsumeFlakyFailure())
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            return Results.Ok(new { status = "ok", instanceId });
        }

        app.Map("/ws", async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            var buffer = new byte[4 * 1024];
            var result = await socket.ReceiveAsync(buffer, context.RequestAborted);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, context.RequestAborted);
                return;
            }

            var text = Encoding.UTF8.GetString(buffer.AsSpan(0, result.Count));
            var reply = Encoding.UTF8.GetBytes($"echo:{instanceId}:{text}");
            await socket.SendAsync(reply, WebSocketMessageType.Text, true, context.RequestAborted);
        });

        app.MapGet("/stream/large", async (HttpContext ctx, CancellationToken cancellationToken) =>
        {
            const int chunkSize = 64 * 1024;
            const int totalChunks = 256;

            ctx.Response.ContentType = "application/octet-stream";
            ctx.Response.Headers.ContentLength = chunkSize * totalChunks;

            var chunk = new byte[chunkSize];
            Array.Fill(chunk, (byte)'X');

            for (var i = 0; i < totalChunks; i++)
            {
                await ctx.Response.Body.WriteAsync(chunk, cancellationToken);
                await ctx.Response.Body.FlushAsync(cancellationToken);
            }
        });

        Log.Information("Mock backend {InstanceId} listening", instanceId);
        app.Run();
    }

    private static int _flakyFailuresRemaining = ParseFlakyFailures();

    private static bool IsHealthy() =>
        !string.Equals(Environment.GetEnvironmentVariable("TARA_UNHEALTHY"), "true", StringComparison.OrdinalIgnoreCase);

    private static int ParseFlakyFailures()
    {
        var raw = Environment.GetEnvironmentVariable("TARA_FLAKY_FAILS");
        return int.TryParse(raw, out var value) && value > 0 ? value : 0;
    }

    private static bool TryConsumeFlakyFailure()
    {
        while (true)
        {
            var current = Volatile.Read(ref _flakyFailuresRemaining);
            if (current <= 0)
            {
                return false;
            }

            if (Interlocked.CompareExchange(ref _flakyFailuresRemaining, current - 1, current) == current)
            {
                return true;
            }
        }
    }
}