using System.Net;
using System.Net.Sockets;

namespace TARA.Common.Links;

/// <summary>Strict IPv4/IPv6 CIDR parser and matcher used by Link access policies.</summary>
public static class LinkCidrMatcher
{
    public sealed record CidrBlock(IPAddress Network, int PrefixLength)
    {
        public bool Contains(IPAddress address)
        {
            var normalized = Normalize(address);
            var network = Normalize(Network);
            if (normalized.AddressFamily != network.AddressFamily)
                return false;

            var addressBytes = normalized.GetAddressBytes();
            var networkBytes = network.GetAddressBytes();
            var fullBytes = PrefixLength / 8;
            var remainingBits = PrefixLength % 8;
            for (var i = 0; i < fullBytes; i++)
            {
                if (addressBytes[i] != networkBytes[i])
                    return false;
            }

            if (remainingBits == 0)
                return true;

            var mask = (byte)(0xFF << (8 - remainingBits));
            return (addressBytes[fullBytes] & mask) == (networkBytes[fullBytes] & mask);
        }
    }

    public static bool TryParse(string? value, out CidrBlock? block)
    {
        block = null;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var text = value.Trim();
        var slash = text.IndexOf('/');
        string addressText;
        var prefix = -1;
        if (slash >= 0)
        {
            addressText = text[..slash];
            if (!int.TryParse(text[(slash + 1)..], out prefix))
                return false;
        }
        else
        {
            addressText = text;
        }

        if (!IPAddress.TryParse(addressText, out var address))
            return false;

        var maxPrefix = address.AddressFamily == AddressFamily.InterNetwork ? 32 : 128;
        if (prefix < 0)
            prefix = text.Contains(':') ? 128 : 32;
        if (prefix < 0 || prefix > maxPrefix)
            return false;

        block = new CidrBlock(address, prefix);
        return true;
    }

    public static bool TryParseList(IEnumerable<string>? values, out IReadOnlyList<CidrBlock> blocks, out IReadOnlyList<string> errors)
    {
        var parsed = new List<CidrBlock>();
        var problems = new List<string>();
        if (values is not null)
        {
            foreach (var raw in values)
            {
                if (!TryParse(raw, out var block) || block is null)
                {
                    problems.Add($"Invalid CIDR '{raw}'.");
                    continue;
                }

                parsed.Add(block);
            }
        }

        blocks = parsed;
        errors = problems;
        return problems.Count == 0;
    }

    public static bool MatchesAny(IPAddress? address, IEnumerable<string>? cidrs)
    {
        if (address is null || cidrs is null)
            return false;
        foreach (var cidr in cidrs)
        {
            if (TryParse(cidr, out var block) && block is not null && block.Contains(address))
                return true;
        }

        return false;
    }

    public static IPAddress Normalize(IPAddress address) =>
        address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
}
