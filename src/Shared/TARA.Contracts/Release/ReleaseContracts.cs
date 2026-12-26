namespace TARA.Contracts.Release;

public sealed record ReleasePolicyDto(
    Guid Id,
    string RouteId,
    string CanaryClusterId,
    int CanaryWeightPercent);

public sealed record UpsertReleasePolicyRequest(
    string RouteId,
    string CanaryClusterId,
    int CanaryWeightPercent);

public sealed record PublishPlanDto(
    int NextVersion,
    string Sha256Preview,
    IReadOnlyList<string> ValidationErrors);

public sealed record AnalyticsSummaryDto(
    string Window,
    long RequestCount,
    long ServerErrorCount,
    double AvailabilityPercent,
    double LatencyP50Ms,
    double LatencyP95Ms,
    double LatencyP99Ms);

public sealed record TenantUsageDto(string TenantExternalKey, long RequestCount, long BytesApprox);

public sealed record AnalyticsHistoryPointDto(
    DateTime BucketStartUtc,
    long RequestCount,
    long ServerErrorCount,
    double AvailabilityPercent,
    double LatencyP50Ms,
    double LatencyP95Ms,
    double LatencyP99Ms);

public sealed record CanaryAnalyticsDto(
    string Window,
    long RequestCount,
    long ServerErrorCount,
    double ErrorPercent);

public sealed record PublishApprovalDto(Guid ApprovalId, Guid EnvironmentId, DateTime CreatedUtc, DateTime? ConsumedUtc);