using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace TARA.Common.Security;

/// <summary>
/// Central, fail-closed redaction for logs and audit/activity payloads.
/// Never returns raw input when parsing/redaction cannot be completed safely.
/// </summary>
public static partial class SensitiveDataRedactor
{
    public const string Redacted = "[REDACTED]";
    public const string NonJsonBody = "[REDACTED:NON_JSON_BODY]";
    public const string InvalidJsonBody = "[REDACTED:INVALID_JSON]";
    public const string BodyTooLarge = "[REDACTED:BODY_TOO_LARGE]";
    public const string JsonRedactionFailed = "[REDACTED:REDACTION_FAILED]";

    public const int MaxBodyScanChars = 256_000;

    private static readonly string[] SensitiveKeyTokens =
    [
        "password",
        "passwd",
        "pwd",
        "passphrase",
        "secret",
        "token",
        "apikey",
        "authorization",
        "cookie",
        "credential",
        "connectionstring",
        "privatekey",
        "passwordhash",
        "clientsecret",
        "accesstoken",
        "refreshtoken",
        "idtoken",
        "sessionid",
        "authtoken",
    ];

    private static readonly HashSet<string> SensitiveHeaderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization",
        "Proxy-Authorization",
        "Cookie",
        "Set-Cookie",
        "X-Api-Key",
        "Api-Key",
        "X-Auth-Token",
        "X-Amz-Security-Token",
    };

    private static readonly HashSet<string> SensitiveQueryKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "token",
        "access_token",
        "refresh_token",
        "id_token",
        "api_key",
        "apikey",
        "key",
        "secret",
        "password",
        "passwd",
        "pwd",
        "client_secret",
        "sig",
        "signature",
        "auth",
        "authorization",
        "code",
        "state",
    };

    public static bool IsSensitiveKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return false;

        var normalized = new string(key.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        if (normalized.Length == 0)
            return false;

        foreach (var token in SensitiveKeyTokens)
        {
            if (normalized.Contains(token, StringComparison.Ordinal))
                return true;
        }

        return normalized is "key" or "auth" or "pwd" or "sig" or "cookie";
    }

    public static bool IsSensitiveQueryKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) && SensitiveQueryKeys.Contains(key.Trim());

    public static string? RedactJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return json;

        if (json.Length > MaxBodyScanChars)
            return BodyTooLarge;

        try
        {
            var node = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });
            if (node is null)
                return JsonRedactionFailed;

            var redacted = RedactNode(node);
            return redacted is null
                ? JsonRedactionFailed
                : redacted.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
        }
        catch
        {
            return InvalidJsonBody;
        }
    }

    public static string? RedactBody(string? body, string? contentType)
    {
        if (string.IsNullOrEmpty(body))
            return body;

        if (body.Length > MaxBodyScanChars)
            return BodyTooLarge;

        var isJson = (!string.IsNullOrWhiteSpace(contentType) &&
                      contentType.Contains("json", StringComparison.OrdinalIgnoreCase)) ||
                     body.TrimStart().StartsWith('{') ||
                     body.TrimStart().StartsWith('[');

        if (!isJson)
            return NonJsonBody;

        return RedactJson(body);
    }

    public static string? RedactText(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        try
        {
            var value = text;
            value = BearerRegex().Replace(value, "$1 " + Redacted);
            value = KeyValueRegex().Replace(value, "$1$2" + Redacted);
            value = QueryParamRegex().Replace(value, "$1=" + Redacted);
            value = UserInfoRegex().Replace(value, "://" + Redacted + "@");
            return value;
        }
        catch
        {
            return Redacted;
        }
    }

    public static string? RedactUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return url;

        try
        {
            return RedactText(url);
        }
        catch
        {
            return Redacted;
        }
    }

    public static IReadOnlyDictionary<string, string> RedactHeaders(IEnumerable<KeyValuePair<string, string>> headers)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in headers)
        {
            result[name] = SensitiveHeaderNames.Contains(name) || IsSensitiveKey(name)
                ? Redacted
                : RedactText(value) ?? string.Empty;
        }

        return result;
    }

    private static JsonNode? RedactNode(JsonNode? node)
    {
        switch (node)
        {
            case null:
                return null;
            case JsonObject obj:
            {
                var copy = new JsonObject();
                foreach (var pair in obj)
                {
                    copy[pair.Key] = IsSensitiveKey(pair.Key)
                        ? JsonValue.Create(Redacted)
                        : RedactNode(pair.Value);
                }

                return copy;
            }
            case JsonArray array:
            {
                var copy = new JsonArray();
                foreach (var item in array)
                    copy.Add(RedactNode(item));
                return copy;
            }
            case JsonValue value:
            {
                if (value.TryGetValue<string>(out var text))
                {
                    var redacted = RedactText(text);
                    return JsonValue.Create(redacted);
                }

                return value.DeepClone();
            }
            default:
                return JsonValue.Create(JsonRedactionFailed);
        }
    }

    [GeneratedRegex(@"(?i)\b(Bearer)\s+[A-Za-z0-9._~+/=-]+")]
    private static partial Regex BearerRegex();

    [GeneratedRegex(@"(?i)\b(password|passwd|pwd|secret|token|access_token|refresh_token|id_token|api[_-]?key|apikey|client_secret|connectionstring|passwordHash)\b(\s*[=:]\s*)(?:""[^""]*""|'[^']*'|[^\s&;,""'}]+)")]
    private static partial Regex KeyValueRegex();

    [GeneratedRegex(@"(?i)([?&](?:token|access_token|refresh_token|id_token|api_key|apikey|key|secret|password|passwd|pwd|client_secret|sig|signature|auth|authorization|code|state)=)[^&#\s]*")]
    private static partial Regex QueryParamRegex();

    [GeneratedRegex(@"(?i)(https?://)[^/\s@]+@")]
    private static partial Regex UserInfoRegex();
}
