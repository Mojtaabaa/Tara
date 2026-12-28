using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TARA.Common.Snapshots;
using TARA.Contracts.Links;

namespace TARA.LinkResolver;

public sealed record LinkResolverState(
    int Version,
    Guid EnvironmentId,
    IReadOnlyDictionary<string, LinkResolverDomain> DomainsByHost,
    IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, LinkResolverLink>> LinksByDomain,
    IReadOnlySet<string> ReservedSlugs,
    LinkResolverDocument? Document = null);

public sealed class LinkResolverPolicyProvider : IDisposable
{
    private readonly IOptions<LinkResolverOptions> _options;
    private readonly IConfiguration _configuration;
    private readonly ILogger<LinkResolverPolicyProvider> _logger;
    private readonly object _gate = new();
    private readonly FileSystemWatcher? _watcher;
    private LinkResolverState _state = CreateEmptyState();
    private bool _hasValidSnapshot;

    public LinkResolverPolicyProvider(
        IOptions<LinkResolverOptions> options,
        IConfiguration configuration,
        ILogger<LinkResolverPolicyProvider> logger)
    {
        _options = options;
        _configuration = configuration;
        _logger = logger;
        Reload();

        try
        {
            var path = GetLinksFilePath();
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                _watcher = new FileSystemWatcher(dir, LinkLkgPaths.LinkFileName)
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                    EnableRaisingEvents = true,
                };
                _watcher.Changed += (_, _) => Reload();
                _watcher.Created += (_, _) => Reload();
                _watcher.Renamed += (_, _) => Reload();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Link snapshot watcher could not be started.");
        }
    }

    public LinkResolverState Current
    {
        get { lock (_gate) return _state; }
    }

    public bool HasValidSnapshot
    {
        get { lock (_gate) return _hasValidSnapshot; }
    }

    public int ActiveVersion
    {
        get { lock (_gate) return _state.Version; }
    }

    public void Dispose() => _watcher?.Dispose();

    public string GetLinksFilePath()
    {
        if (!string.IsNullOrWhiteSpace(_options.Value.LinksFilePath))
            return _options.Value.LinksFilePath;
        var folder = _configuration["Tara:Node:ProxyAppFolderName"] ?? _options.Value.ProxyAppFolderName;
        return LinkLkgPaths.GetLinksFilePath(string.IsNullOrWhiteSpace(folder) ? "TARA.Proxy.Host" : folder);
    }

    public void Reload()
    {
        var path = GetLinksFilePath();
        if (!File.Exists(path))
        {
            _logger.LogWarning("Link snapshot not found at {Path}; resolver state remains unchanged.", path);
            return;
        }

        string json;
        try
        {
            json = TARA.Common.IO.AtomicFile.ReadAllText(path);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read link snapshot at {Path}.", path);
            return;
        }

        if (!LinkSnapshotSerializer.TryDeserializeAndVerify(json, out var envelope, out var failure))
        {
            _logger.LogWarning("Link snapshot rejected ({Reason}); keeping previous valid version {Version}.", failure, ActiveVersion);
            return;
        }

        if (envelope is null) return;
        var domains = new Dictionary<string, LinkResolverDomain>(StringComparer.OrdinalIgnoreCase);
        foreach (var domain in envelope.Resolver.Domains)
            domains[domain.Host.TrimEnd('.').ToLowerInvariant()] = domain;

        var links = new Dictionary<Guid, Dictionary<string, LinkResolverLink>>();
        foreach (var link in envelope.Resolver.Links)
        {
            if (!links.TryGetValue(link.DomainId, out var map))
            {
                map = new Dictionary<string, LinkResolverLink>(StringComparer.OrdinalIgnoreCase);
                links[link.DomainId] = map;
            }

            map[link.Slug.ToLowerInvariant()] = link;
        }

        var immutableLinks = links.ToDictionary(
            p => p.Key,
            p => (IReadOnlyDictionary<string, LinkResolverLink>)p.Value);
        var reserved = new HashSet<string>(envelope.Resolver.Settings.ReservedSlugs, StringComparer.OrdinalIgnoreCase);
        var state = new LinkResolverState(
            envelope.Version,
            envelope.Resolver.EnvironmentId,
            domains,
            immutableLinks,
            reserved,
            envelope.Resolver);

        lock (_gate)
        {
            _state = state;
            _hasValidSnapshot = true;
        }

        _logger.LogInformation("Link snapshot version {Version} loaded ({Domains} domains, {Links} links).",
            state.Version, domains.Count, envelope.Resolver.Links.Count);
    }

    private static LinkResolverState CreateEmptyState() =>
        new(0, Guid.Empty,
            new Dictionary<string, LinkResolverDomain>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<Guid, IReadOnlyDictionary<string, LinkResolverLink>>(),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase));
}
