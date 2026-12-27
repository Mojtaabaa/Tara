using System.Text;

namespace TARA.Common.Links;

public static class LinkQueryModes
{
    public const string None = "None";
    public const string AllowList = "AllowList";
    public const string All = "All";

    public static readonly string[] Allowed = [None, AllowList, All];

    public static bool IsValid(string? mode) =>
        Allowed.Contains(mode, StringComparer.OrdinalIgnoreCase);

    public static string Normalize(string? mode)
    {
        if (string.Equals(mode, AllowList, StringComparison.OrdinalIgnoreCase))
            return AllowList;
        if (string.Equals(mode, All, StringComparison.OrdinalIgnoreCase))
            return All;
        return None;
    }
}

/// <summary>Pure query-string policy used by both Control and Data Plane.</summary>
public sealed record LinkQueryPolicySpec
{
    public string Mode { get; init; } = LinkQueryModes.None;
    public IReadOnlyList<string> AllowedParams { get; init; } = [];
    public IReadOnlyDictionary<string, string> FixedParams { get; init; } = new Dictionary<string, string>();
    public LinkUtmSpec? Utm { get; init; }
}

public sealed record LinkUtmSpec
{
    public string? Source { get; init; }
    public string? Medium { get; init; }
    public string? Campaign { get; init; }
    public string? Term { get; init; }
    public string? Content { get; init; }
    public bool Override { get; init; }
}

public static class LinkQueryStringBuilder
{
    public static IReadOnlyList<string> ValidatePolicy(LinkQueryPolicySpec policy)
    {
        var errors = new List<string>();
        if (!LinkQueryModes.IsValid(policy.Mode))
            errors.Add("Query policy mode must be None, AllowList or All.");

        foreach (var name in policy.AllowedParams)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 64 || !IsSafeParamName(name))
                errors.Add($"Query parameter name '{name}' is invalid.");
        }

        foreach (var pair in policy.FixedParams)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || pair.Key.Length > 64 || !IsSafeParamName(pair.Key))
                errors.Add($"Fixed query parameter name '{pair.Key}' is invalid.");
            if (pair.Value.Length > 256 || pair.Value.Any(c => c < 0x20 || c == 0x7f))
                errors.Add($"Fixed query parameter '{pair.Key}' value is invalid.");
        }

        if (policy.Utm is { } utm)
        {
            foreach (var (name, value) in new[]
                     {
                         ("utm_source", utm.Source), ("utm_medium", utm.Medium), ("utm_campaign", utm.Campaign),
                         ("utm_term", utm.Term), ("utm_content", utm.Content),
                     })
            {
                if (value is { Length: > 128 } || value?.Any(c => c < 0x20 || c == 0x7f) == true)
                    errors.Add($"UTM parameter '{name}' is invalid.");
            }
        }

        return errors;
    }

    public static Uri Apply(Uri destination, LinkQueryPolicySpec policy, IEnumerable<KeyValuePair<string, string>> incomingQuery)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in ParseEncodedQuery(destination.Query))
            result[pair.Key] = pair.Value;

        var mode = LinkQueryModes.Normalize(policy.Mode);
        if (mode != LinkQueryModes.None)
        {
            var allowed = policy.AllowedParams.Count == 0
                ? null
                : new HashSet<string>(policy.AllowedParams, StringComparer.OrdinalIgnoreCase);

            foreach (var pair in incomingQuery)
            {
                if (mode == LinkQueryModes.AllowList &&
                    (allowed is null || !allowed.Contains(pair.Key)))
                    continue;

                if (string.IsNullOrWhiteSpace(pair.Key) || pair.Key.Length > 64 || !IsSafeParamName(pair.Key))
                    continue;

                if (pair.Value is not null && pair.Value.Any(c => c < 0x20 || c == 0x7f))
                    continue;

                result[pair.Key] = pair.Value;
            }
        }

        if (policy.Utm is { } utm)
        {
            ApplyUtm(result, "utm_source", utm.Source, utm.Override);
            ApplyUtm(result, "utm_medium", utm.Medium, utm.Override);
            ApplyUtm(result, "utm_campaign", utm.Campaign, utm.Override);
            ApplyUtm(result, "utm_term", utm.Term, utm.Override);
            ApplyUtm(result, "utm_content", utm.Content, utm.Override);
        }

        foreach (var pair in policy.FixedParams)
        {
            if (!string.IsNullOrWhiteSpace(pair.Key) && IsSafeParamName(pair.Key))
                result[pair.Key] = pair.Value;
        }

        var builder = new UriBuilder(destination)
        {
            Query = BuildEncodedQuery(result),
        };
        return builder.Uri;
    }

    public static bool IsSafeParamName(string name) =>
        name.Length is > 0 and <= 64 &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.' or '[' or ']');

    private static void ApplyUtm(Dictionary<string, string> target, string key, string? value, bool overwrite)
    {
        if (string.IsNullOrEmpty(value))
            return;
        if (overwrite || !target.ContainsKey(key))
            target[key] = value;
    }

    private static IEnumerable<KeyValuePair<string, string>> ParseEncodedQuery(string query)
    {
        if (string.IsNullOrEmpty(query))
            yield break;
        var trimmed = query.StartsWith('?') ? query[1..] : query;
        foreach (var part in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = part.IndexOf('=');
            var key = idx < 0 ? part : part[..idx];
            var value = idx < 0 ? string.Empty : part[(idx + 1)..];
            yield return new KeyValuePair<string, string>(Uri.UnescapeDataString(key.Replace('+', ' ')), Uri.UnescapeDataString(value.Replace('+', ' ')));
        }
    }

    private static string BuildEncodedQuery(Dictionary<string, string> values)
    {
        if (values.Count == 0)
            return string.Empty;
        var sb = new StringBuilder();
        foreach (var pair in values)
        {
            if (sb.Length > 0)
                sb.Append('&');
            sb.Append(Uri.EscapeDataString(pair.Key));
            sb.Append('=');
            sb.Append(Uri.EscapeDataString(pair.Value));
        }

        return sb.ToString();
    }
}
