using System.Net;
using Microsoft.Extensions.Options;
using TARA.Common.Links;

namespace TARA.LinkResolver;

public interface ILinkGeoIpResolver
{
    bool Enabled { get; }
    bool Available { get; }
    string? ResolveCountry(IPAddress? address);
}

/// <summary>
/// Optional offline GeoIP provider loaded from an operator-approved CIDR,CC CSV file. No external
/// network lookups are performed and raw client IPs are never logged or stored.
/// </summary>
public sealed class LinkGeoIpResolver : ILinkGeoIpResolver
{
    private readonly IOptions<LinkResolverOptions> _options;
    private readonly object _gate = new();
    private DateTime _loadedWriteUtc = DateTime.MinValue;
    private List<(LinkCidrMatcher.CidrBlock Block, string Country)> _entries = [];
    private bool _available;

    public LinkGeoIpResolver(IOptions<LinkResolverOptions> options)
    {
        _options = options;
        ReloadIfNeeded();
    }

    public bool Enabled => _options.Value.GeoIp.Enabled;

    public bool Available
    {
        get
        {
            ReloadIfNeeded();
            lock (_gate) return Enabled && _available;
        }
    }

    public string? ResolveCountry(IPAddress? address)
    {
        if (address is null || !Enabled) return null;
        ReloadIfNeeded();
        lock (_gate)
        {
            if (!_available) return null;
            foreach (var entry in _entries)
            {
                if (entry.Block.Contains(address))
                    return entry.Country;
            }
        }

        return null;
    }

    private void ReloadIfNeeded()
    {
        if (!Enabled)
        {
            lock (_gate) { _available = false; _entries = []; }
            return;
        }

        var path = _options.Value.GeoIp.DatabasePath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            lock (_gate) { _available = false; _entries = []; }
            return;
        }

        try
        {
            var writeUtc = File.GetLastWriteTimeUtc(path);
            lock (_gate)
            {
                if (_available && writeUtc == _loadedWriteUtc)
                    return;
            }

            var entries = new List<(LinkCidrMatcher.CidrBlock, string)>();
            foreach (var rawLine in File.ReadLines(path))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#')) continue;
                var parts = line.Split(',', StringSplitOptions.TrimEntries);
                if (parts.Length < 2) continue;
                var country = parts[1].ToUpperInvariant();
                if (country.Length != 2 || !country.All(char.IsLetter)) continue;
                if (LinkCidrMatcher.TryParse(parts[0], out var block) && block is not null)
                    entries.Add((block, country));
            }

            lock (_gate)
            {
                _entries = entries;
                _loadedWriteUtc = writeUtc;
                _available = entries.Count > 0;
            }
        }
        catch
        {
            lock (_gate) { _available = false; _entries = []; }
        }
    }
}
