using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TARA.Common.Snapshots;
using Yarp.ReverseProxy.Configuration;

namespace TARA.Runtime.Configuration;

public sealed class TaraProxyConfigProvider : IProxyConfigProvider, IDisposable
{
    private readonly IConfiguration _configuration;
    private readonly LkgSnapshotLoader _loader;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<TaraProxyConfigProvider> _logger;
    private readonly object _gate = new();
    private readonly string _proxyAppFolderName;
    private readonly FileSystemWatcher? _watcher;
    private InMemoryConfigProvider _memory;
    private int _activeVersion;
    private bool _usingLkg;

    public TaraProxyConfigProvider(
        IConfiguration configuration,
        LkgSnapshotLoader loader,
        IHostEnvironment environment,
        ILogger<TaraProxyConfigProvider> logger,
        string proxyAppFolderName = "TARA.Proxy.Host")
    {
        _configuration = configuration;
        _loader = loader;
        _environment = environment;
        _logger = logger;
        _proxyAppFolderName = proxyAppFolderName;
        _memory = new InMemoryConfigProvider([], []);
        Reload(raiseChange: false);

        try
        {
            var lkgDir = LkgPaths.GetLkgDirectory(proxyAppFolderName);
            Directory.CreateDirectory(lkgDir);
            _watcher = new FileSystemWatcher(lkgDir)
            {
                Filter = "*.*",
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime,
                IncludeSubdirectories = false,
                EnableRaisingEvents = true,
            };
            _watcher.Changed += OnLkgChanged;
            _watcher.Created += OnLkgChanged;
            _watcher.Renamed += OnLkgChanged;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LKG watcher could not be started for {Folder}.", proxyAppFolderName);
        }
    }

    public event Action<IProxyConfigProvider, EventArgs>? Change;

    public IProxyConfig GetConfig()
    {
        lock (_gate)
        {
            return _memory.GetConfig();
        }
    }

    public int ActiveVersion
    {
        get { lock (_gate) return _activeVersion; }
    }

    public bool HasValidLkg
    {
        get { lock (_gate) return _usingLkg && _activeVersion > 0; }
    }

    public void Dispose() => _watcher?.Dispose();

    private void OnLkgChanged(object sender, FileSystemEventArgs e) => Reload(raiseChange: true);

    private void Reload(bool raiseChange)
    {
        IReadOnlyList<RouteConfig> routes;
        IReadOnlyList<ClusterConfig> clusters;
        var version = 0;
        var usingLkg = false;

        var lkg = _loader.TryLoad(_proxyAppFolderName);
        if (lkg.IsSuccess)
        {
            (routes, clusters) = ReverseProxyConfigParser.FromJson(lkg.ReverseProxy);
            version = lkg.Version;
            usingLkg = true;
            _logger.LogInformation("Loaded YARP config from LKG version {Version}.", version);
        }
        else if (_environment.IsDevelopment())
        {
            (routes, clusters) = ReverseProxyConfigParser.FromConfiguration(
                _configuration.GetSection("ReverseProxy"));
            _logger.LogInformation(
                "Loaded YARP config from sandbox appsettings (development). LKG reason: {Reason}.",
                lkg.FailureReason ?? "not-found");
        }
        else
        {
            routes = [];
            clusters = [];
            _logger.LogWarning(
                "No YARP config available. LKG reason: {Reason}.",
                lkg.FailureReason ?? "not-found");
        }

        lock (_gate)
        {
            _memory = new InMemoryConfigProvider(routes, clusters);
            _activeVersion = version;
            _usingLkg = usingLkg;
        }

        if (raiseChange)
        {
            Change?.Invoke(this, EventArgs.Empty);
        }
    }
}