using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TARA.Common.Snapshots;
using TARA.Contracts.Gateway;

namespace TARA.Gateway;

public sealed class TaraGatewayPolicyProvider : IDisposable
{
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<TaraGatewayPolicyProvider> _logger;
    private readonly object _gate = new();
    private readonly FileSystemWatcher? _watcher;
    private GatewayPolicyDocument _document = new();

    public TaraGatewayPolicyProvider(
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger<TaraGatewayPolicyProvider> logger)
    {
        _configuration = configuration;
        _environment = environment;
        _logger = logger;
        Reload();

        try
        {
            var gatewayPath = GatewayLkgPaths.GetGatewayFilePath();
            var dir = Path.GetDirectoryName(gatewayPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                _watcher = new FileSystemWatcher(dir, GatewayLkgPaths.GatewayFileName)
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName,
                    EnableRaisingEvents = true,
                };
                _watcher.Changed += (_, _) => Reload();
                _watcher.Created += (_, _) => Reload();
                _watcher.Renamed += (_, _) => Reload();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Gateway LKG watcher could not be started.");
        }
    }

    public GatewayPolicyDocument Current
    {
        get { lock (_gate) return _document; }
    }

    public GatewayRoutePolicy? ResolveRoutePolicy(string? routeId)
    {
        var doc = Current;
        if (!string.IsNullOrEmpty(routeId) &&
            doc.Routes.TryGetValue(routeId, out var exact))
        {
            return exact;
        }

        return doc.Routes.TryGetValue("*", out var wildcard) ? wildcard : null;
    }

    public void Dispose() => _watcher?.Dispose();

    private void Reload()
    {
        GatewayPolicyDocument? parsed = null;
        var path = GatewayLkgPaths.GetGatewayFilePath();
        if (File.Exists(path))
        {
            try
            {
                parsed = Parse(TARA.Common.IO.AtomicFile.ReadAllText(path));
                _logger.LogInformation("Gateway policies loaded from LKG file.");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load gateway.json");
            }
        }

        parsed ??= ParseFromConfiguration();

        lock (_gate)
        {
            _document = parsed;
        }
    }

    private GatewayPolicyDocument ParseFromConfiguration()
    {
        var doc = new GatewayPolicyDocument();
        _configuration.GetSection("Tara:Gateway").Bind(doc);
        return doc;
    }

    private static GatewayPolicyDocument Parse(string json)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var root = JsonSerializer.Deserialize<GatewayPolicyDocument>(json, options) ?? new GatewayPolicyDocument();
        return root;
    }
}