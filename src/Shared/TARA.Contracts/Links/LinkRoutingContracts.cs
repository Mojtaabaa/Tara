using System.Globalization;
using System.Net;
using System.Text.Json.Serialization;

namespace TARA.Contracts.Links;

// ---------- L3 Management API contracts ----------

public sealed record LinkDestinationDto(
    Guid Id,
    Guid LinkId,
    Guid EnvironmentId,
    Guid TenantId,
    string Name,
    string TargetUrl,
    int Priority,
    int Weight,
    bool IsEnabled,
    bool IsDefault,
    bool IsFallback,
    bool IsPrimary,
    DateTime? StartAtUtc,
    DateTime? ExpiresAtUtc,
    Guid? HealthCheckPolicyId,
    string? Description,
    IReadOnlyList<string> Tags,
    IReadOnlyDictionary<string, string>? Metadata,
    string? HealthStatus,
    DateTime? HealthCheckedUtc,
    DateTime CreatedUtc,
    string CreatedBy,
    DateTime UpdatedUtc,
    string? UpdatedBy,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record CreateLinkDestinationRequest(
    string Name,
    string TargetUrl,
    int Priority = 100,
    int Weight = 100,
    bool IsEnabled = true,
    bool IsDefault = false,
    bool IsFallback = false,
    bool IsPrimary = false,
    DateTime? StartAtUtc = null,
    DateTime? ExpiresAtUtc = null,
    Guid? HealthCheckPolicyId = null,
    string? Description = null,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record UpdateLinkDestinationRequest(
    string? Name = null,
    string? TargetUrl = null,
    int? Priority = null,
    int? Weight = null,
    bool? IsEnabled = null,
    bool? IsDefault = null,
    bool? IsFallback = null,
    bool? IsPrimary = null,
    DateTime? StartAtUtc = null,
    bool ClearStartAt = false,
    DateTime? ExpiresAtUtc = null,
    bool ClearExpiresAt = false,
    Guid? HealthCheckPolicyId = null,
    bool ClearHealthCheckPolicy = false,
    string? Description = null,
    bool ClearDescription = false,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record LinkRoutingPolicyDto(
    Guid LinkId,
    string Algorithm,
    bool HealthAware,
    bool RequireHealthy,
    Guid? ManualDestinationId,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record UpdateLinkRoutingPolicyRequest(
    string? Algorithm = null,
    bool? HealthAware = null,
    bool? RequireHealthy = null,
    Guid? ManualDestinationId = null,
    bool ClearManualDestination = false);

public sealed record LinkRuleCondition
{
    public string Type { get; init; } = "group";
    public string? GroupOperator { get; init; }
    public bool? Not { get; init; }
    public IReadOnlyList<LinkRuleCondition>? Children { get; init; }
    public string? Field { get; init; }
    public string? Operator { get; init; }
    public string? Value { get; init; }
    public string? Value2 { get; init; }
    public IReadOnlyList<string>? Values { get; init; }
    public string? TimeZone { get; init; }
}

public sealed record LinkRoutingRuleDto(
    Guid Id,
    Guid LinkId,
    Guid EnvironmentId,
    Guid TenantId,
    string Name,
    string? Description,
    int Priority,
    bool IsEnabled,
    DateTime? StartUtc,
    DateTime? EndUtc,
    LinkRuleCondition Conditions,
    Guid? TargetDestinationId,
    DateTime CreatedUtc,
    string CreatedBy,
    DateTime UpdatedUtc,
    string? UpdatedBy,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record SaveLinkRoutingRuleRequest(
    string Name,
    LinkRuleCondition Conditions,
    Guid? TargetDestinationId,
    int Priority = 100,
    bool IsEnabled = true,
    DateTime? StartUtc = null,
    DateTime? EndUtc = null,
    string? Description = null);

public sealed record ReorderLinkRoutingRulesRequest(IReadOnlyList<Guid>? RuleIds);

public sealed record LinkExperimentVariantDto(
    Guid Id,
    string Name,
    Guid DestinationId,
    int Weight,
    bool IsControl,
    bool IsEnabled);

public sealed record SaveLinkExperimentVariantRequest(
    string Name,
    Guid DestinationId,
    int Weight,
    bool IsControl = false,
    bool IsEnabled = true);

public sealed record LinkExperimentDto(
    Guid Id,
    Guid LinkId,
    Guid EnvironmentId,
    Guid TenantId,
    string Name,
    string? Description,
    string Status,
    string Metric,
    DateTime? StartUtc,
    DateTime? EndUtc,
    Guid? WinnerVariantId,
    string Salt,
    IReadOnlyList<LinkExperimentVariantDto> Variants,
    DateTime CreatedUtc,
    string CreatedBy,
    DateTime UpdatedUtc,
    string? UpdatedBy,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record SaveLinkExperimentRequest(
    string Name,
    IReadOnlyList<SaveLinkExperimentVariantRequest>? Variants,
    string? Description = null,
    string? Metric = "Redirects",
    DateTime? StartUtc = null,
    DateTime? EndUtc = null);

public sealed record LinkExperimentWinnerRequest(Guid VariantId);
public sealed record LinkExperimentStatusRequest(string? Reason = null);

public sealed record LinkExperimentVariantAnalyticsDto(
    Guid VariantId,
    string Name,
    bool IsControl,
    int Weight,
    long Redirects,
    long Errors,
    long ApproxUniqueVisitors,
    double ErrorRatePercent,
    double ObservedTrafficPercent,
    long Conversions);

public sealed record LinkExperimentDimensionDto(string Name, long Clicks, long ApproxUniqueVisitors);

public sealed record LinkExperimentAnalyticsDto(
    Guid ExperimentId,
    Guid LinkId,
    string Status,
    string Metric,
    bool ConversionAvailable,
    string ConversionNote,
    DateTime FromUtc,
    DateTime ToUtc,
    long TotalRedirects,
    long TotalErrors,
    IReadOnlyList<LinkExperimentVariantAnalyticsDto> Variants,
    IReadOnlyList<LinkExperimentDimensionDto> ByDevice,
    IReadOnlyList<LinkExperimentDimensionDto> ByCountry,
    IReadOnlyList<LinkExperimentDimensionDto> ByDay);

public sealed record CreateConversionEventRequest(
    string EventName,
    string? VisitorKey = null,
    Guid? VariantId = null,
    string? Value = null,
    string? IdempotencyKey = null);

public sealed record LinkConversionEventDto(Guid Id, Guid ExperimentId, Guid? VariantId, string EventName, DateTime OccurredUtc, bool Duplicate);

public sealed record LinkHealthCheckPolicyDto(
    Guid Id,
    Guid EnvironmentId,
    Guid? TenantId,
    string Name,
    bool Enabled,
    string Method,
    string? HealthCheckPath,
    int TimeoutMs,
    int IntervalSeconds,
    IReadOnlyList<int> ExpectedStatusCodes,
    int FailureThreshold,
    int RecoveryThreshold,
    int CooldownSeconds,
    int MaxResponseSizeBytes,
    bool AllowPrivateNetwork,
    IReadOnlyList<string> AllowedPrivateHosts,
    int? DegradedLatencyMs,
    bool FollowRedirects,
    int MaxRedirects,
    DateTime CreatedUtc,
    string CreatedBy,
    DateTime UpdatedUtc,
    string? UpdatedBy,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record SaveLinkHealthCheckPolicyRequest(
    string Name,
    bool Enabled = false,
    string Method = "GET",
    string? HealthCheckPath = null,
    int TimeoutMs = 3000,
    int IntervalSeconds = 30,
    IReadOnlyList<int>? ExpectedStatusCodes = null,
    int FailureThreshold = 3,
    int RecoveryThreshold = 2,
    int CooldownSeconds = 30,
    int MaxResponseSizeBytes = 65536,
    bool AllowPrivateNetwork = false,
    IReadOnlyList<string>? AllowedPrivateHosts = null,
    int? DegradedLatencyMs = null,
    bool FollowRedirects = false,
    int MaxRedirects = 0,
    Guid? TenantId = null);

public sealed record LinkDestinationHealthDto(
    Guid DestinationId,
    Guid LinkId,
    string Status,
    int ConsecutiveFailures,
    int ConsecutiveSuccesses,
    DateTime? LastCheckedUtc,
    DateTime? LastSuccessUtc,
    DateTime? LastFailureUtc,
    int? LastLatencyMs,
    string? LastError,
    DateTime? NextProbeUtc,
    DateTime UpdatedUtc,
    bool LastCheckManual);

public sealed record LinkHealthOverrideRequest(string Status, string? Reason = null);

public sealed record LinkDestinationHealthHistoryDto(
    Guid Id,
    Guid DestinationId,
    string Status,
    string PreviousStatus,
    DateTime CheckedUtc,
    int? LatencyMs,
    string? Error,
    string Source);

public sealed record LinkDestinationHealthOverviewDto(
    Guid DestinationId,
    Guid LinkId,
    string LinkTitle,
    string DestinationName,
    string TargetUrl,
    bool IsEnabled,
    bool IsFallback,
    Guid? HealthCheckPolicyId,
    string HealthStatus,
    DateTime? LastCheckedUtc,
    int? LastLatencyMs,
    string? LastError);

public sealed record LinkRoutingHistoryDto(
    Guid Id,
    Guid? LinkId,
    string EntityType,
    Guid? EntityId,
    string Action,
    string Actor,
    DateTime CreatedUtc,
    string? Summary);

public sealed record LinkRoutingTraceDto(
    Guid EventId,
    string? CorrelationId,
    Guid? LinkId,
    Guid? RuleId,
    Guid? DestinationId,
    Guid? ExperimentId,
    Guid? VariantId,
    string DecisionReason,
    int PolicyVersion,
    int ResolutionMs,
    DateTime OccurredUtc,
    string Outcome);

public sealed record LinkRoutingValidationResponse(bool Valid, int LinkCount, string? Message = null);

public sealed record LinkRoutingSimulationRequest(
    Guid LinkId,
    string? Country = null,
    string? Region = null,
    string? Language = null,
    string? Device = null,
    string? Browser = null,
    string? OperatingSystem = null,
    string? UserAgent = null,
    string? IpAddress = null,
    DateTime? TimeUtc = null,
    IReadOnlyDictionary<string, string>? QueryParameters = null,
    string? Referrer = null,
    IReadOnlyDictionary<string, string>? Headers = null,
    IReadOnlyDictionary<Guid, string>? DestinationHealthOverrides = null);

public sealed record LinkConditionEvaluationDto(
    string Path,
    string? Field,
    string? Operator,
    bool Matched,
    string? Reason,
    IReadOnlyList<LinkConditionEvaluationDto>? Children = null);

public sealed record LinkRuleEvaluationDto(
    Guid? RuleId,
    string? RuleName,
    int Priority,
    bool ScheduleActive,
    bool Matched,
    string Reason,
    IReadOnlyList<LinkConditionEvaluationDto> Conditions);

public sealed record LinkDestinationDecisionDto(
    Guid DestinationId,
    string Name,
    bool Eligible,
    string? ExclusionReason,
    int Priority,
    int Weight,
    string HealthStatus);

public sealed record LinkRoutingSimulationResponse(
    Guid LinkId,
    Guid? SelectedDestinationId,
    string? SelectedDestinationName,
    string? SelectedDestinationTargetUrl,
    Guid? AppliedRuleId,
    string? AppliedRuleName,
    Guid? ExperimentId,
    Guid? VariantId,
    string DecisionReason,
    string? FallbackReason,
    string? WeightDecision,
    string? HealthDecision,
    string PolicyVersion,
    IReadOnlyList<LinkRuleEvaluationDto> RuleEvaluations,
    IReadOnlyList<LinkDestinationDecisionDto> DestinationDecisions);

// ---------- Versioned snapshot (Data Plane) routing contracts ----------

public sealed record LinkResolverDestinationHealth(string Status, DateTime? CheckedUtc, int ValidForSeconds);

public sealed record LinkResolverDestination(
    Guid Id,
    string Name,
    string TargetUrl,
    int Priority,
    int Weight,
    bool IsEnabled,
    bool IsDefault,
    bool IsFallback,
    bool IsPrimary,
    DateTime? ValidFromUtc,
    DateTime? ValidUntilUtc,
    bool HasHealthPolicy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] LinkResolverDestinationHealth? Health = null);

public sealed record LinkResolverRoutingRule(
    Guid Id,
    string Name,
    int Priority,
    bool IsEnabled,
    DateTime? StartUtc,
    DateTime? EndUtc,
    LinkRuleCondition Conditions,
    Guid TargetDestinationId);

public sealed record LinkResolverExperimentVariant(Guid Id, string Name, Guid DestinationId, int Weight, bool IsControl, bool IsEnabled);

public sealed record LinkResolverExperiment(
    Guid Id,
    string Name,
    string Status,
    DateTime? StartUtc,
    DateTime? EndUtc,
    string Metric,
    Guid? WinnerVariantId,
    string Salt,
    IReadOnlyList<LinkResolverExperimentVariant> Variants);

public sealed record LinkResolverRoutingPolicy(
    string Algorithm,
    bool HealthAware,
    bool RequireHealthy,
    Guid? ManualDestinationId = null,
    IReadOnlyList<LinkResolverRoutingRule>? Rules = null,
    LinkResolverExperiment? Experiment = null);

public static class LinkRoutingAlgorithms
{
    public const string FirstMatch = "FirstMatch";
    public const string Priority = "Priority";
    public const string RoundRobin = "RoundRobin";
    public const string WeightedRandom = "WeightedRandom";
    public const string WeightedRoundRobin = "WeightedRoundRobin";
    public const string ConsistentHash = "ConsistentHash";
    public const string StableVisitor = "StableVisitor";
    public const string Percentage = "Percentage";
    public const string TimeBased = "TimeBased";
    public const string HealthAware = "HealthAware";
    public const string Manual = "Manual";

    public static readonly IReadOnlyList<string> All =
    [
        FirstMatch, Priority, RoundRobin, WeightedRandom, WeightedRoundRobin, ConsistentHash,
        StableVisitor, Percentage, TimeBased, HealthAware, Manual,
    ];

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Priority;
        foreach (var candidate in All)
        {
            if (string.Equals(candidate, value.Trim(), StringComparison.OrdinalIgnoreCase))
                return candidate;
        }
        return value.Trim();
    }
}

public static class LinkHealthStatuses
{
    public const string Unknown = "Unknown";
    public const string Healthy = "Healthy";
    public const string Degraded = "Degraded";
    public const string Unhealthy = "Unhealthy";
    public const string Disabled = "Disabled";

    public static readonly IReadOnlyList<string> All = [Unknown, Healthy, Degraded, Unhealthy, Disabled];

    public static string Normalize(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return Unknown;
        foreach (var candidate in All)
        {
            if (string.Equals(candidate, status.Trim(), StringComparison.OrdinalIgnoreCase))
                return candidate;
        }
        return Unknown;
    }
}

public static class LinkRoutingRuleSchema
{
    public const int DefaultMaxDepth = 8;
    public const int DefaultMaxConditions = 64;
    public const int MaxValueLength = 256;

    public static readonly IReadOnlyList<string> DefaultAllowedHeaders = ["x-tara-segment", "x-tara-cohort", "accept-language"];

    public static readonly IReadOnlyList<string> Fields =
    [
        "country", "region", "language", "device", "browser", "os", "user_agent", "ip", "trusted_network",
        "date", "time", "day_of_week", "business_hours", "referrer_domain",
        "utm_source", "utm_medium", "utm_campaign",
    ];

    public static readonly IReadOnlyList<string> Operators =
    [
        "equals", "not_equals", "contains", "not_contains", "starts_with", "ends_with",
        "in", "not_in", "gt", "lt", "between", "cidr_match", "exists", "not_exists",
    ];

    public static readonly IReadOnlySet<string> ReservedDeviceTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "Desktop", "Mobile", "Tablet", "Bot", "Other", "Unknown" };

    public static bool IsAllowedField(string? field, IReadOnlyCollection<string>? allowedHeaders, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(field))
        {
            error = "Condition field is required.";
            return false;
        }

        var normalized = field.Trim().ToLowerInvariant();
        if (Fields.Contains(normalized, StringComparer.Ordinal)) return true;
        if (normalized.StartsWith("query.", StringComparison.Ordinal))
            return normalized.Length > 6 && normalized[6..].All(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.');
        if (normalized.StartsWith("header.", StringComparison.Ordinal))
        {
            var name = normalized[7..];
            if (name.Length == 0) return false;
            var headers = allowedHeaders is { Count: > 0 } ? allowedHeaders : DefaultAllowedHeaders;
            if (headers.Any(h => string.Equals(h, name, StringComparison.OrdinalIgnoreCase))) return true;
            error = $"Header '{name}' is not in the allowed header list.";
            return false;
        }

        error = $"Unsupported condition field '{field}'.";
        return false;
    }

    public static IReadOnlyList<string> ValidateCondition(
        LinkRuleCondition? condition,
        IReadOnlyCollection<string>? allowedHeaders = null,
        int maxDepth = DefaultMaxDepth,
        int maxConditions = DefaultMaxConditions)
    {
        var errors = new List<string>();
        var count = 0;
        ValidateNode(condition, 1, maxDepth, maxConditions, allowedHeaders, errors, ref count, "root");
        if (count > maxConditions)
            errors.Add($"Condition tree allows at most {maxConditions} nodes.");
        return errors;
    }

    private static void ValidateNode(
        LinkRuleCondition? node,
        int depth,
        int maxDepth,
        int maxConditions,
        IReadOnlyCollection<string>? allowedHeaders,
        List<string> errors,
        ref int count,
        string path)
    {
        count++;
        if (depth > maxDepth)
        {
            errors.Add($"Condition nesting depth exceeds {maxDepth} at {path}.");
            return;
        }
        if (node is null)
        {
            errors.Add($"Condition node is null at {path}.");
            return;
        }

        var type = (node.Type ?? string.Empty).Trim().ToLowerInvariant();
        if (type == "group")
        {
            var groupOp = (node.GroupOperator ?? "and").Trim().ToLowerInvariant();
            if (groupOp is not ("and" or "or"))
                errors.Add($"Group operator must be 'and' or 'or' at {path}.");
            if (node.Children is null || node.Children.Count == 0)
            {
                errors.Add($"Condition group must contain at least one child at {path}.");
                return;
            }
            if (node.Children.Count > maxConditions)
            {
                errors.Add($"Condition group has too many children at {path}.");
                return;
            }
            for (var i = 0; i < node.Children.Count; i++)
                ValidateNode(node.Children[i], depth + 1, maxDepth, maxConditions, allowedHeaders, errors, ref count, $"{path}.children[{i}]");
            return;
        }

        if (type != "condition")
        {
            errors.Add($"Condition type must be 'group' or 'condition' at {path}.");
            return;
        }

        if (!IsAllowedField(node.Field, allowedHeaders, out var fieldError))
            errors.Add($"{fieldError} ({path})");
        var op = (node.Operator ?? string.Empty).Trim().ToLowerInvariant();
        if (!Operators.Contains(op, StringComparer.Ordinal))
            errors.Add($"Unsupported operator '{node.Operator}' at {path}.");
        if (!string.IsNullOrWhiteSpace(node.TimeZone))
        {
            try
            {
                _ = TimeZoneInfo.FindSystemTimeZoneById(node.TimeZone.Trim());
            }
            catch (Exception)
            {
                errors.Add($"Unknown time zone '{node.TimeZone}' at {path}.");
            }
        }

        if (node.Value is { Length: > MaxValueLength } || node.Value2 is { Length: > MaxValueLength } ||
            node.Values is { Count: > 50 } || node.Values?.Any(v => v is null || v.Length > MaxValueLength) == true)
        {
            errors.Add($"Condition value exceeds allowed limits at {path}.");
        }

        if (op is "in" or "not_in")
        {
            if (node.Values is null || node.Values.Count == 0 || node.Values.Any(string.IsNullOrWhiteSpace))
                errors.Add($"Operator '{op}' requires a non-empty values list at {path}.");
        }
        else if (op == "between")
        {
            if (string.IsNullOrWhiteSpace(node.Value) || string.IsNullOrWhiteSpace(node.Value2))
                errors.Add($"Operator 'between' requires value and value2 at {path}.");
            else if (!TryParseComparable(node.Value, out _) || !TryParseComparable(node.Value2, out _))
                errors.Add($"Operator 'between' requires numeric or date/time values at {path}.");
        }
        else if (op == "cidr_match")
        {
            if (!TryParseCidr(node.Value, out _))
                errors.Add($"Operator 'cidr_match' requires a valid IPv4/IPv6 CIDR at {path}.");
        }
        else if (op is not ("exists" or "not_exists") && string.IsNullOrEmpty(node.Value))
        {
            errors.Add($"Operator '{op}' requires a value at {path}.");
        }
    }

    public static bool TryParseComparable(string? value, out double number)
    {
        number = 0;
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (double.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out number))
            return !double.IsNaN(number) && !double.IsInfinity(number);
        if (DateTime.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dt))
        {
            number = dt.Ticks;
            return true;
        }
        if (TimeSpan.TryParse(value.Trim(), CultureInfo.InvariantCulture, out var ts))
        {
            number = ts.Ticks;
            return true;
        }
        return false;
    }

    public static bool TryParseCidr(string? value, out (IPAddress Network, int Prefix) cidr)
    {
        cidr = default;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var text = value.Trim();
        var slash = text.IndexOf('/');
        if (slash < 0) return false;
        if (!IPAddress.TryParse(text[..slash], out var address)) return false;
        if (!int.TryParse(text[(slash + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var prefix))
            return false;
        var max = address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 32 : 128;
        if (prefix < 0 || prefix > max) return false;
        cidr = (address, prefix);
        return true;
    }

    public static bool CidrContains(IPAddress address, IPAddress network, int prefix)
    {
        var a = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        var n = network.IsIPv4MappedToIPv6 ? network.MapToIPv4() : network;
        if (a.AddressFamily != n.AddressFamily) return false;
        var ab = a.GetAddressBytes();
        var nb = n.GetAddressBytes();
        var full = prefix / 8;
        var rem = prefix % 8;
        for (var i = 0; i < full; i++)
            if (ab[i] != nb[i]) return false;
        if (rem == 0) return true;
        var mask = (byte)(0xFF << (8 - rem));
        return (ab[full] & mask) == (nb[full] & mask);
    }
}
