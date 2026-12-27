using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace TARA.Common.Links;

public static partial class LinkUrlRules
{
    public const int MaxUrlLength = 2048;
    public const int MaxHostLength = 253;

    private static readonly string[] BlockedHostNames =
    [
        "localhost",
        "metadata.google.internal",
        "metadata",
        "instance-data",
    ];

    public static bool TryNormalizeHost(string? input, out string normalized, out string? error)
    {
        normalized = string.Empty;
        error = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            error = "Host is required.";
            return false;
        }

        var host = input.Trim().TrimEnd('.');
        if (host.Length == 0 || host.Length > MaxHostLength)
        {
            error = "Host length is invalid.";
            return false;
        }

        if (host.Contains("://", StringComparison.Ordinal) ||
            host.Contains('/') || host.Contains('\\') || host.Contains('@') ||
            host.Contains(':') && !host.StartsWith('[') ||
            ControlCharsRegex().IsMatch(host) ||
            host.Any(char.IsWhiteSpace))
        {
            error = "Host is invalid.";
            return false;
        }

        try
        {
            host = new IdnMapping().GetAscii(host).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            error = "Host is not a valid DNS name.";
            return false;
        }

        if (IPAddress.TryParse(host.Trim('[', ']'), out _))
        {
            error = "IP address is not allowed as a link domain.";
            return false;
        }

        if (!HostNameRegex().IsMatch(host) || !host.Contains('.'))
        {
            error = "Host is not a valid DNS name.";
            return false;
        }

        normalized = host;
        return true;
    }

    public static bool TryValidateDestinationUrl(
        string? input,
        out Uri? uri,
        out IReadOnlyList<string> errors,
        bool allowPrivateNetwork = false)
    {
        var list = new List<string>();
        uri = null;
        var raw = input?.Trim() ?? string.Empty;

        if (raw.Length == 0)
        {
            list.Add("Destination URL is required.");
            errors = list;
            return false;
        }

        if (raw.Length > MaxUrlLength)
            list.Add($"Destination URL must not exceed {MaxUrlLength} characters.");

        if (raw.Any(c => c < 0x20 || c == 0x7f) || ControlCharsRegex().IsMatch(raw))
            list.Add("Destination URL contains invalid control characters.");

        if (!Uri.TryCreate(raw, UriKind.Absolute, out var parsed))
        {
            list.Add("Destination URL must be an absolute URL.");
            errors = list;
            return false;
        }

        if (parsed.Scheme is not ("http" or "https"))
            list.Add("Only http and https URLs are allowed.");

        if (!string.IsNullOrEmpty(parsed.UserInfo))
            list.Add("Destination URL must not include credentials.");

        if (string.IsNullOrWhiteSpace(parsed.Host))
            list.Add("Destination host is required.");

        if (parsed.HostNameType == UriHostNameType.Unknown)
            list.Add("Destination host is invalid.");

        if (list.Count > 0)
        {
            errors = list;
            return false;
        }

        if (!allowPrivateNetwork && IsForbiddenDestination(parsed))
            list.Add("Destination URL points to a disallowed internal or metadata address.");

        if (list.Count > 0)
        {
            errors = list;
            return false;
        }

        uri = parsed;
        errors = list;
        return true;
    }

    public static bool IsForbiddenDestination(Uri uri)
    {
        var host = uri.Host.TrimEnd('.').ToLowerInvariant();
        var hostNoBrackets = host.Trim('[', ']');

        if (BlockedHostNames.Contains(host) || host.EndsWith(".localhost", StringComparison.Ordinal))
            return true;

        if (IPAddress.TryParse(hostNoBrackets, out var ip))
            return IsPrivateOrReserved(ip);

        // Numeric/hex/octal IPv4 obfuscation that Uri may canonicalize to dotted form is handled above.
        if (host.StartsWith("0x", StringComparison.Ordinal) || host.All(c => char.IsDigit(c) || c == '.'))
            return true;

        return false;
    }

    public static bool IsPrivateOrReserved(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 10 ||
                   (b[0] == 172 && b[1] is >= 16 and <= 31) ||
                   (b[0] == 192 && b[1] == 168) ||
                   (b[0] == 127) ||
                   (b[0] == 0) ||
                   (b[0] == 169 && b[1] == 254) ||
                   (b[0] == 100 && b[1] is >= 64 and <= 127) ||
                   b[0] >= 224;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return address.IsIPv6LinkLocal ||
                   address.IsIPv6SiteLocal ||
                   IPAddress.IsLoopback(address) ||
                   (address.GetAddressBytes()[0] & 0xfe) == 0xfc ||
                   address.Equals(IPAddress.IPv6Any) ||
                   address.Equals(IPAddress.IPv6None) ||
                   address.Equals(IPAddress.IPv6Loopback);
        }

        return true;
    }

    public static bool IsRedirectToSelf(Uri destination, string shortHost, string slug)
    {
        var destHost = destination.Host.TrimEnd('.').ToLowerInvariant();
        var destPath = destination.AbsolutePath.TrimEnd('/');
        var expected = "/" + LinkSlugRules.Normalize(slug);
        return string.Equals(destHost, shortHost.TrimEnd('.').ToLowerInvariant(), StringComparison.OrdinalIgnoreCase) &&
               string.Equals(destPath, expected, StringComparison.OrdinalIgnoreCase);
    }

    public static string EscapeHtml(string? value) =>
        WebUtility.HtmlEncode(value ?? string.Empty);

    [GeneratedRegex(@"[\x00-\x1F\x7F]", RegexOptions.CultureInvariant)]
    private static partial Regex ControlCharsRegex();

    [GeneratedRegex(@"^(?!-)[a-z0-9-]{1,63}(?<!-)(\.(?!-)[a-z0-9-]{1,63}(?<!-))+$", RegexOptions.CultureInvariant)]
    private static partial Regex HostNameRegex();
}
