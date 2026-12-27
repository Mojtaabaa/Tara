using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NetIPNetwork = System.Net.IPNetwork;

namespace TARA.Runtime.Configuration;

/// <summary>
/// Fail-closed trusted-proxy policy for forwarded headers. Forwarded headers are honored only when the
/// immediate TCP peer matches a configured proxy IP or network; configuration is opt-in (disabled by default).
/// </summary>
public sealed class TaraForwardedHeadersPolicy
{
    public const string SectionName = "Tara:ForwardedHeaders";

    private readonly HashSet<IPAddress> _knownProxies = [];
    private readonly List<NetIPNetwork> _knownNetworks = [];
    private readonly List<string> _warnings = [];

    public bool Enabled { get; private init; }
    public bool AcceptXForwardedFor { get; private init; }
    public bool AcceptXForwardedProto { get; private init; }
    public bool AcceptXForwardedHost { get; private init; }
    public int ForwardLimit { get; private init; }
    public IReadOnlyCollection<IPAddress> KnownProxies => _knownProxies;
    public IReadOnlyList<NetIPNetwork> KnownNetworks => _knownNetworks;
    public IReadOnlyList<string> Warnings => _warnings;
    public bool HasTrustedProxy => _knownProxies.Count > 0 || _knownNetworks.Count > 0;

    public TaraForwardedHeadersPolicy(IConfiguration configuration, ILogger<TaraForwardedHeadersPolicy> logger)
        : this(configuration, logger, SectionName)
    {
    }

    public TaraForwardedHeadersPolicy(IConfiguration configuration, ILogger<TaraForwardedHeadersPolicy> logger, string sectionName)
    {
        var section = configuration.GetSection(sectionName);
        var enabled = bool.TryParse(section["Enabled"], out var parsedEnabled) && parsedEnabled;
        var acceptFor = !bool.TryParse(section["AcceptXForwardedFor"], out var parsedFor) || parsedFor;
        var acceptProto = !bool.TryParse(section["AcceptXForwardedProto"], out var parsedProto) || parsedProto;
        var acceptHost = !bool.TryParse(section["AcceptXForwardedHost"], out var parsedHost) || parsedHost;
        var forwardLimit = int.TryParse(section["ForwardLimit"], out var parsedLimit) && parsedLimit >= 1 && parsedLimit <= 32
            ? parsedLimit
            : 1;

        if (section["ForwardLimit"] is { Length: > 0 } limitText &&
            (!int.TryParse(limitText, out parsedLimit) || parsedLimit < 1 || parsedLimit > 32))
            _warnings.Add($"ForwardLimit '{limitText}' is invalid; using 1.");

        foreach (var item in ReadList(section, "KnownProxies"))
        {
            var normalized = item.Trim();
            if (!IPAddress.TryParse(normalized, out var address))
            {
                _warnings.Add($"KnownProxies entry '{normalized}' is not a valid IP address and was ignored.");
                continue;
            }

            _knownProxies.Add(Normalize(address));
        }

        foreach (var item in ReadList(section, "KnownNetworks"))
        {
            var normalized = item.Trim();
            if (!NetIPNetwork.TryParse(normalized, out var network) || network.PrefixLength <= 0)
            {
                _warnings.Add($"KnownNetworks entry '{normalized}' is invalid or would trust all addresses and was ignored.");
                continue;
            }

            _knownNetworks.Add(network);
        }

        if (enabled && _knownProxies.Count == 0 && _knownNetworks.Count == 0)
            _warnings.Add("ForwardedHeaders are enabled but no valid KnownProxies/KnownNetworks are configured; trust is disabled (fail-closed).");

        Enabled = enabled && (_knownProxies.Count > 0 || _knownNetworks.Count > 0);
        AcceptXForwardedFor = Enabled && acceptFor;
        AcceptXForwardedProto = Enabled && acceptProto;
        AcceptXForwardedHost = Enabled && acceptHost;
        ForwardLimit = forwardLimit;

        foreach (var warning in _warnings)
            logger.LogWarning("TARA forwarded headers: {Warning}", warning);
    }

    public bool IsTrustedProxy(IPAddress? address)
    {
        if (!Enabled || address is null)
            return false;

        var normalized = Normalize(address);
        if (_knownProxies.Contains(normalized))
            return true;

        foreach (var network in _knownNetworks)
        {
            if (network.Contains(normalized))
                return true;
        }

        return false;
    }

    public ForwardedHeaders CreateForwardedHeaders()
    {
        if (!Enabled)
            return ForwardedHeaders.None;

        var headers = ForwardedHeaders.None;
        if (AcceptXForwardedFor) headers |= ForwardedHeaders.XForwardedFor;
        if (AcceptXForwardedProto) headers |= ForwardedHeaders.XForwardedProto;
        if (AcceptXForwardedHost) headers |= ForwardedHeaders.XForwardedHost;
        return headers;
    }

    public void ApplyTo(ForwardedHeadersOptions options)
    {
        options.ForwardedHeaders = CreateForwardedHeaders();
        options.ForwardLimit = ForwardLimit;
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        foreach (var proxy in _knownProxies)
            options.KnownProxies.Add(proxy);
        foreach (var network in _knownNetworks)
            options.KnownIPNetworks.Add(network);
    }

    private static IEnumerable<string> ReadList(IConfigurationSection section, string key) =>
        section.GetSection(key).GetChildren()
            .Select(child => child.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!);

    private static IPAddress Normalize(IPAddress address) =>
        address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
}
