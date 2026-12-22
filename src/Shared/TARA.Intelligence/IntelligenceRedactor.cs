using System.Text.RegularExpressions;

namespace TARA.Intelligence;

public static partial class IntelligenceRedactor
{
    public static string Redact(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var value = BearerTokenPattern().Replace(input, "Bearer [REDACTED]");
        value = ApiKeyPattern().Replace(value, "api_key=[REDACTED]");
        value = JwtPattern().Replace(value, "[JWT_REDACTED]");
        return value;
    }

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9\-_\.]+", RegexOptions.IgnoreCase)]
    private static partial Regex BearerTokenPattern();

    [GeneratedRegex(@"api[_-]?key\s*=\s*[^\s&]+", RegexOptions.IgnoreCase)]
    private static partial Regex ApiKeyPattern();

    [GeneratedRegex(@"eyJ[A-Za-z0-9\-_]+\.[A-Za-z0-9\-_]+\.[A-Za-z0-9\-_]+")]
    private static partial Regex JwtPattern();
}