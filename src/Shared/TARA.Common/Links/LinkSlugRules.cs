using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace TARA.Common.Links;

public static partial class LinkSlugRules
{
    public const int DefaultLength = 8;
    public const int DefaultMinLength = 8;
    public const int DefaultMaxLength = 16;
    public const int CustomMinLength = 3;
    public const int CustomMaxLength = 64;

    // 32 unambiguous URL-safe characters (lowercase letters without l/o + digits 2-9).
    public const string GeneratedAlphabet = "abcdefghijkmnpqrstuvwxyz23456789";

    public static readonly IReadOnlySet<string> DefaultReservedSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "api", "admin", "health", "metrics", "ops", "auth", "login", "logout",
        "static", "assets", "favicon.ico", "robots.txt", "sitemap.xml",
        "_debug", "__tara", "openapi", "swagger",
    };

    public static readonly string[] ReservedPathPrefixes =
    [
        "/health", "/metrics", "/ops", "/api", "/_debug", "/__tara", "/.well-known",
        "/favicon.ico", "/robots.txt",
    ];

    public static string Normalize(string? slug) => (slug ?? string.Empty).Trim().ToLowerInvariant();

    public static string Generate(int length = DefaultLength, Func<int, int>? nextIndex = null)
    {
        if (length < 1 || length > 64)
            throw new ArgumentOutOfRangeException(nameof(length));

        var pick = nextIndex ?? RandomNumberGenerator.GetInt32;
        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = GeneratedAlphabet[pick(GeneratedAlphabet.Length)];
        }

        return new string(chars);
    }

    public static bool TryValidateCustom(
        string? slug,
        int minLength,
        int maxLength,
        IEnumerable<string>? extraReserved,
        out string normalized,
        out IReadOnlyList<string> errors)
    {
        var list = new List<string>();
        normalized = Normalize(slug);
        minLength = Math.Clamp(minLength, CustomMinLength, CustomMaxLength);
        maxLength = Math.Clamp(maxLength, minLength, CustomMaxLength);

        if (string.IsNullOrEmpty(normalized))
        {
            list.Add("Slug is required.");
            errors = list;
            return false;
        }

        if (normalized.Length < minLength || normalized.Length > maxLength)
            list.Add($"Slug length must be between {minLength} and {maxLength} characters.");

        if (!CustomSlugRegex().IsMatch(normalized))
            list.Add("Slug may contain only lowercase letters, digits, '-' and '_' and must start and end with a letter or digit.");

        var candidate = normalized;
        if (candidate.StartsWith("__", StringComparison.Ordinal) ||
            candidate.StartsWith('_') ||
            DefaultReservedSlugs.Contains(candidate) ||
            (extraReserved?.Any(r => string.Equals(r?.Trim(), candidate, StringComparison.OrdinalIgnoreCase)) ?? false))
        {
            list.Add("Slug is reserved.");
        }

        errors = list;
        return list.Count == 0;
    }

    public static bool IsReservedPath(string path)
    {
        foreach (var prefix in ReservedPathPrefixes)
        {
            if (path.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    [GeneratedRegex(@"^[a-z0-9](?:[a-z0-9_-]{1,62}[a-z0-9])?$", RegexOptions.CultureInvariant)]
    private static partial Regex CustomSlugRegex();
}
