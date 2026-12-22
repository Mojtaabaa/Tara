namespace TARA.Contracts.Intelligence;

public sealed record IntelligenceSettingsDto(
    Guid EnvironmentId,
    bool AdaptiveEnabled,
    bool ShadowMode,
    bool KillSwitchActive,
    bool ResourceRoutingEnabled,
    int MinWeight,
    int MaxWeight,
    int CooldownSeconds,
    int MetricStaleSeconds,
    double AnomalyZScoreThreshold);

public sealed record UpsertIntelligenceSettingsRequest(
    bool? AdaptiveEnabled,
    bool? ShadowMode,
    bool? KillSwitchActive,
    bool? ResourceRoutingEnabled,
    int? MinWeight,
    int? MaxWeight,
    int? CooldownSeconds,
    int? MetricStaleSeconds,
    double? AnomalyZScoreThreshold);

public sealed record IntelligenceManualOverrideDto(
    Guid Id,
    string ClusterId,
    string DestinationId,
    int Weight,
    DateTime CreatedUtc,
    DateTime? ExpiresUtc);

public sealed record UpsertManualOverrideRequest(
    string ClusterId,
    string DestinationId,
    int Weight,
    DateTime? ExpiresUtc);

public sealed record DestinationResourceMetricDto(
    string ClusterId,
    string DestinationId,
    double CpuPercent,
    double MemoryPercent,
    DateTime ObservedUtc);

public sealed record IntelligenceRuntimeBundleDto(
    IntelligenceSettingsDto Settings,
    IReadOnlyList<IntelligenceManualOverrideDto> Overrides);

public sealed record AnomalyReplayPoint(double Value, DateTime ObservedUtc);

public sealed record AnomalyReplayRequest(IReadOnlyList<AnomalyReplayPoint> Samples);

public sealed record AnomalyReplayResultDto(
    int SampleCount,
    double Mean,
    double StdDev,
    IReadOnlyList<AnomalyFlagDto> Flags);

public sealed record AnomalyFlagDto(int Index, double Value, double ZScore, DateTime ObservedUtc);

public sealed record CapacitySuggestionDto(
    string TargetType,
    string TargetId,
    string Recommendation,
    string Rationale,
    double ConfidencePercent,
    DateTime GeneratedUtc);

public sealed record RcaRequestDto(
    string Symptom,
    double? ErrorRatePercent,
    double? LatencyP95Ms,
    long? RequestCount);

public sealed record RcaResultDto(
    string Summary,
    IReadOnlyList<string> LikelyCauses,
    IReadOnlyList<string> SuggestedChecks,
    double ConfidencePercent);

public sealed record RemedialActionDto(
    Guid Id,
    Guid EnvironmentId,
    string ActionType,
    string TargetId,
    string Status,
    DateTime CreatedUtc,
    DateTime? ExecutedUtc);

public sealed record ProposeRemedialActionRequest(string ActionType, string TargetId, string? PayloadJson);

public sealed record McpToolDescriptorDto(string Name, string Description, bool ReadOnly);

public sealed record McpInvokeRequestDto(string ToolName, IReadOnlyDictionary<string, string>? Arguments);

public sealed record McpInvokeResultDto(string ToolName, object? Result, string RedactionNote);