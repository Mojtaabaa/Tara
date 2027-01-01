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
    private readonly object _reloadGate = new();
    private readonly string _proxyAppFolderName;
    private readonly string? _lkgDirectoryOverride;
    private readonly FileSystemWatcher? _watcher;
    private readonly InMemoryConfigProvider _config = new([], [], "initial");
    private int _activeVersion;
    private bool _usingLkg;
    private long _reloadSequence;

    public TaraProxyConfigProvider(
        IConfiguration configuration,
        LkgSnapshotLoader loader,
        IHostEnvironment environment,
        ILogger<TaraProxyConfigProvider> logger,
        string proxyAppFolderName = "TARA.Proxy.Host",
        string? lkgDirectory = null)
    {
        _configuration = configuration;
        _loader = loader;
        _environment = environment;
        _logger = logger;
        _proxyAppFolderName = proxyAppFolderName;
        _lkgDirectoryOverride = lkgDirectory;
        Reload();

        try
        {
            var lkgDir = ResolveLkgDirectory();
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

    public IProxyConfig GetConfig() => _config.GetConfig();

    public int ActiveVersion
    {
        get { lock (_gate) return _activeVersion; }
    }

    public bool HasValidLkg
    {
        get { lock (_gate) return _usingLkg && _activeVersion > 0; }
    }

    public void Dispose() => _watcher?.Dispose();

    private void OnLkgChanged(object sender, FileSystemEventArgs e) => Reload();

    private void Reload()
    {
        lock (_reloadGate)
            ReloadCore();
    }

    private void ReloadCore()
    {
        IReadOnlyList<RouteConfig> routes;
        IReadOnlyList<ClusterConfig> clusters;
        var version = 0;
        var usingLkg = false;
        string revision;

        var lkg = _loader.TryLoadAt(ResolveLkgDirectory());
        if (lkg.IsSuccess)
        {
            (routes, clusters) = ReverseProxyConfigParser.FromJson(lkg.ReverseProxy);
            version = lkg.Version;
            usingLkg = true;
            revision = $"lkg-{version}-{Interlocked.Increment(ref _reloadSequence)}";
            _logger.LogInformation("Loaded YARP config from LKG version {Version}.", version);
        }
        else if (_environment.IsDevelopment())
        {
            (routes, clusters) = ReverseProxyConfigParser.FromConfiguration(
                _configuration.GetSection("ReverseProxy"));
            revision = $"configuration-{Interlocked.Increment(ref _reloadSequence)}";
            _logger.LogInformation(
                "Loaded YARP config from sandbox appsettings (development). LKG reason: {Reason}.",
                lkg.FailureReason ?? "not-found");
        }
        else
        {
            routes = [];
            clusters = [];
            revision = $"empty-{Interlocked.Increment(ref _reloadSequence)}";
            _logger.LogWarning(
                "No YARP config available. LKG reason: {Reason}.",
                lkg.FailureReason ?? "not-found");
        }

        lock (_gate)
        {
            _activeVersion = version;
            _usingLkg = usingLkg;
            // InMemoryConfigProvider.Update swaps the snapshot and signals the previous
            // ChangeToken so YARP reloads its endpoint/route data sources immediately.
            _config.Update(routes, clusters, revision);
        }
    }

    private string ResolveLkgDirectory() =>
        string.IsNullOrWhiteSpace(_lkgDirectoryOverride)
            ? LkgPaths.GetLkgDirectory(_proxyAppFolderName)
            : _lkgDirectoryOverride;
}
