using System.Net;
using System.Net.Sockets;

namespace TARA.Common.Links;

public interface ILinkHostResolver
{
    Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken);
}

public static class LinkAddressPolicy
{
    private static readonly HashSet<string> BlockedMetadataHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "metadata", "metadata.google.internal", "instance-data", "169.254.169.254", "fd00:ec2::254",
    };

    public static bool IsBlockedMetadataHost(string host) => BlockedMetadataHosts.Contains(host.Trim().TrimEnd('.').ToLowerInvariant());

    public static (bool Allowed, IPAddress? Address, string? Error) InspectAddresses(
        string host, IReadOnlyList<IPAddress> addresses, bool allowPrivateNetwork, IReadOnlyCollection<string> allowedPrivateHosts)
    {
        var normalizedHost = host.Trim().TrimEnd('.').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedHost))
            return (false, null, "ssrf_missing_host");
        if (BlockedMetadataHosts.Contains(normalizedHost))
            return (false, null, "ssrf_metadata_blocked");
        if (addresses.Count == 0)
            return (false, null, "dns_failure");

        var allowedHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in allowedPrivateHosts)
        {
            var value = item?.Trim().TrimEnd('.').ToLowerInvariant();
            if (!string.IsNullOrEmpty(value)) allowedHosts.Add(value);
        }
        var privateAllowedForHost = allowPrivateNetwork && allowedHosts.Contains(normalizedHost);
        IPAddress? chosen = null;
        foreach (var raw in addresses)
        {
            var address = raw.IsIPv4MappedToIPv6 ? raw.MapToIPv4() : raw;
            if (IsMetadataAddress(address))
                return (false, null, "ssrf_metadata_blocked");
            if (IsAlwaysForbidden(address))
                return (false, null, "ssrf_forbidden_address");
            if (IsPrivate(address))
            {
                if (!privateAllowedForHost ||
                    !(allowedHosts.Contains(normalizedHost) || allowedHosts.Contains(address.ToString())))
                    return (false, null, "ssrf_private_network_blocked");
                chosen ??= address;
            }
            else
            {
                chosen ??= address;
            }
        }
        return chosen is null ? (false, null, "ssrf_no_usable_address") : (true, chosen, null);
    }

    public static bool IsMetadataAddress(IPAddress address) =>
        address.Equals(IPAddress.Parse("169.254.169.254")) ||
        address.Equals(IPAddress.Parse("169.254.170.2")) ||
        address.Equals(IPAddress.Parse("fd00:ec2::254"));

    public static bool IsAlwaysForbidden(IPAddress address)
    {
        if (IPAddress.IsLoopback(address)) return false; // loopback is handled as private + allowlist
        return address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) ||
               address.Equals(IPAddress.Broadcast) || address.IsIPv6Multicast ||
               (address.AddressFamily == AddressFamily.InterNetwork && IsMulticastV4(address));
    }

    public static bool IsPrivate(IPAddress address)
    {
        if (IPAddress.IsLoopback(address)) return true;
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 10 ||
                   (b[0] == 172 && b[1] is >= 16 and <= 31) ||
                   (b[0] == 192 && b[1] == 168) ||
                   (b[0] == 169 && b[1] == 254) ||
                   (b[0] == 100 && b[1] is >= 64 and <= 127) ||
                   b[0] == 127;
        }
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal) return true;
            var b = address.GetAddressBytes();
            return (b[0] & 0xFE) == 0xFC || (b[0] == 0xFE && (b[1] & 0xC0) == 0x80);
        }
        return true;
    }

    private static bool IsMulticastV4(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes.Length == 4 && bytes[0] is >= 224 and <= 239;
    }
}
