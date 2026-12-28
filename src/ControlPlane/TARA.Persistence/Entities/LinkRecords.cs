namespace TARA.Persistence.Entities;

public sealed class LinkEnvironmentSettingsRecord
{
    public Guid EnvironmentId { get; set; }
    public int SlugDefaultLength { get; set; } = 8;
    public int SlugMinLength { get; set; } = 8;
    public int SlugMaxLength { get; set; } = 16;
    public string ReservedSlugsJson { get; set; } = "[]";
    public int DefaultRedirectStatus { get; set; } = 302;
    public int ExpiredStatusCode { get; set; } = 410;
    public int AnalyticsRawRetentionDays { get; set; } = 90;
    public int AnalyticsAggregateRetentionMonths { get; set; } = 24;
    public int RateLimitPerMinute { get; set; } = 600;
    public DateTime UpdatedUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public EnvironmentRecord Environment { get; set; } = null!;
}

public sealed class LinkDomainRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public string Host { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
    public bool IsDefaultForTenant { get; set; }
    public bool Enabled { get; set; } = true;
    public string VerificationStatus { get; set; } = "PendingVerification";
    public string? VerificationMethod { get; set; }
    public string DnsStatus { get; set; } = "Unknown";
    public DateTime? LastDnsCheckedUtc { get; set; }
    public string HealthStatus { get; set; } = "Unknown";
    public string? CertificateThumbprint { get; set; }
    public DateTime? CertificateExpiresUtc { get; set; }
    public int? RedirectStatusCodeOverride { get; set; }
    public int? RateLimitPerMinute { get; set; }
    public DateTime? DeletedUtc { get; set; }
    public string? DeletedBy { get; set; }
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public EnvironmentRecord Environment { get; set; } = null!;
    public TenantRecord Tenant { get; set; } = null!;
}

public sealed class LinkDomainVerificationRecord
{
    public Guid Id { get; set; }
    public Guid DomainId { get; set; }
    public string Method { get; set; } = "DnsTxt";
    public string ChallengeToken { get; set; } = string.Empty;
    public string RecordName { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public DateTime AttemptedUtc { get; set; }
    public DateTime? VerifiedUtc { get; set; }
    public string? VerifiedBy { get; set; }
    public string? Evidence { get; set; }
    public DateTime? ExpiresUtc { get; set; }
    public DateTime CreatedUtc { get; set; }
    public LinkDomainRecord Domain { get; set; } = null!;
}

public sealed class LinkRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public Guid DomainId { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid? CategoryId { get; set; }
    public Guid? CampaignId { get; set; }
    public Guid? ApplicationId { get; set; }
    public string? Owner { get; set; }
    public DateTime? ArchivedUtc { get; set; }
    public int RedirectType { get; set; } = 302;
    public bool IsPermanent { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime? ValidFromUtc { get; set; }
    public DateTime? ValidUntilUtc { get; set; }
    public string QueryPolicyJson { get; set; } = "{}";
    public string? PasswordHash { get; set; }
    public DateTime? PasswordUpdatedUtc { get; set; }
    public int? UsageLimit { get; set; }
    public int UsedCount { get; set; }
    public string AccessPolicyJson { get; set; } = "{}";
    public int? RateLimitPerMinute { get; set; }
    public bool RateLimitDistributed { get; set; }
    public bool RateLimitFailOpen { get; set; }
    public bool IsQuarantined { get; set; }
    public string? QuarantinedReason { get; set; }
    public DateTime? QuarantinedUtc { get; set; }
    public string? QuarantinedBy { get; set; }
    public string RoutingAlgorithm { get; set; } = "Priority";
    public bool RoutingHealthAware { get; set; }
    public bool RoutingRequireHealthy { get; set; }
    public Guid? ManualDestinationId { get; set; }
    public long TotalClicks { get; set; }
    public DateTime? LastAccessedUtc { get; set; }
    public DateTime? DeletedUtc { get; set; }
    public string? DeletedBy { get; set; }
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public EnvironmentRecord Environment { get; set; } = null!;
    public TenantRecord Tenant { get; set; } = null!;
    public LinkDomainRecord Domain { get; set; } = null!;
    public LinkCategoryRecord? Category { get; set; }
    public ICollection<LinkDestinationRecord> Destinations { get; set; } = [];
    public ICollection<LinkTagMappingRecord> TagMappings { get; set; } = [];
}

public sealed class LinkDestinationRecord
{
    public Guid Id { get; set; }
    public Guid LinkId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? Label { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public int Priority { get; set; }
    public int Weight { get; set; } = 100;
    public bool IsPrimary { get; set; } = true;
    public bool IsDefault { get; set; }
    public bool IsFallback { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime? ValidFromUtc { get; set; }
    public DateTime? ValidUntilUtc { get; set; }
    public string? HealthPolicy { get; set; }
    public Guid? HealthCheckPolicyId { get; set; }
    public string TagsJson { get; set; } = "[]";
    public string MetadataJson { get; set; } = "{}";
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public LinkRecord Link { get; set; } = null!;
}

public sealed class LinkCategoryRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? DeletedUtc { get; set; }
    public string? DeletedBy { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public EnvironmentRecord Environment { get; set; } = null!;
}

public sealed class LinkTagRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string? Color { get; set; }
    public DateTime CreatedUtc { get; set; }
    public EnvironmentRecord Environment { get; set; } = null!;
}

public sealed class LinkTagMappingRecord
{
    public Guid LinkId { get; set; }
    public Guid TagId { get; set; }
    public LinkRecord Link { get; set; } = null!;
    public LinkTagRecord Tag { get; set; } = null!;
}

public sealed class LinkTenantPolicyRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public bool ServiceEnabled { get; set; } = true;
    public Guid? DefaultDomainId { get; set; }
    public int? DefaultExpirationDays { get; set; }
    public int? MaxLinks { get; set; }
    public int? MaxLinksPerMinute { get; set; }
    public int? ApiRequestsPerMinute { get; set; }
    public long? AnalyticsEventsPerDay { get; set; }
    public int? AnalyticsRetentionDays { get; set; }
    public string? AllowedDestinationDomainsJson { get; set; }
    public string? AllowedPrivateCidrsJson { get; set; }
    public int? DefaultRedirectStatus { get; set; }
    public string? ReservedSlugsJson { get; set; }
    public string? BlockedDomainsJson { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public EnvironmentRecord Environment { get; set; } = null!;
}

public sealed class LinkClickEventRecord
{
    public Guid EventId { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? LinkId { get; set; }
    public Guid? DomainId { get; set; }
    public Guid? DestinationId { get; set; }
    public Guid? RuleId { get; set; }
    public Guid? ExperimentId { get; set; }
    public Guid? VariantId { get; set; }
    public string? DecisionReason { get; set; }
    public int? PolicyVersion { get; set; }
    public string? CorrelationId { get; set; }
    public DateTime OccurredUtc { get; set; }
    public DateTime ReceivedUtc { get; set; }
    public string Outcome { get; set; } = string.Empty;
    public int? RedirectStatus { get; set; }
    public int ResolutionMs { get; set; }
    public string? VisitorKey { get; set; }
    public string? ReferrerHost { get; set; }
    public bool IsBot { get; set; }
    public string? DeviceType { get; set; }
    public string? Browser { get; set; }
    public string? OperatingSystem { get; set; }
    public string? CountryCode { get; set; }
    public string? UtmSource { get; set; }
    public string? UtmMedium { get; set; }
    public string? UtmCampaign { get; set; }
    public string? UtmTerm { get; set; }
    public string? UtmContent { get; set; }
}

public sealed class LinkIdempotencyKeyRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public string Scope { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string ResponseJson { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
}

/// <summary>SQL-authoritative audit of atomic usage-limit consumption keyed by caller idempotency key.</summary>
public sealed class LinkUsageConsumptionRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid LinkId { get; set; }
    public string ConsumptionKey { get; set; } = string.Empty;
    public DateTime ConsumedUtc { get; set; }
    public string? ClientKeyHash { get; set; }
}

public sealed class LinkQrTemplateRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NameNormalized { get; set; } = string.Empty;
    public string OptionsJson { get; set; } = "{}";
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class LinkJobRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public string JobType { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public string? CreatedBy { get; set; }
    public string? FileName { get; set; }
    public string? Format { get; set; }
    public string? DuplicatePolicy { get; set; }
    public byte[]? Payload { get; set; }
    public int Total { get; set; }
    public int Processed { get; set; }
    public int Succeeded { get; set; }
    public int Failed { get; set; }
    public bool CancelRequested { get; set; }
    public string? ErrorReportJson { get; set; }
    public string? ErrorMessage { get; set; }
    public byte[]? ResultContent { get; set; }
    public string? ResultFileName { get; set; }
    public string? ResultContentType { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? StartedUtc { get; set; }
    public DateTime? CompletedUtc { get; set; }
    public DateTime? ExpiresUtc { get; set; }
    public string? ClaimedBy { get; set; }
    public Guid? ClaimToken { get; set; }
    public DateTime? ClaimedUntilUtc { get; set; }
}

public sealed class LinkHourlyStatisticRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public Guid DomainId { get; set; }
    public Guid LinkId { get; set; }
    public DateTime HourUtc { get; set; }
    public long Clicks { get; set; }
    public long Errors { get; set; }
    public long UniqueVisitorsApprox { get; set; }
    public long ResolutionCount { get; set; }
    public double ResolutionAvgMs { get; set; }
    public double P95ResolutionMs { get; set; }
    public double P99ResolutionMs { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class LinkDailyStatisticRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public Guid DomainId { get; set; }
    public Guid LinkId { get; set; }
    public DateTime DayUtc { get; set; }
    public long Clicks { get; set; }
    public long Errors { get; set; }
    public long UniqueVisitorsApprox { get; set; }
    public long ResolutionCount { get; set; }
    public double ResolutionAvgMs { get; set; }
    public double P95ResolutionMs { get; set; }
    public double P99ResolutionMs { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class LinkDimensionStatisticRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public Guid DomainId { get; set; }
    public Guid LinkId { get; set; }
    public DateTime BucketStartUtc { get; set; }
    public string Granularity { get; set; } = "daily";
    public string DimensionType { get; set; } = string.Empty;
    public string DimensionValue { get; set; } = string.Empty;
    public long Clicks { get; set; }
    public long UniqueVisitorsApprox { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class LinkAnalyticsRollupStateRecord
{
    public Guid EnvironmentId { get; set; }
    public DateTime LastRollupHourUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class LinkBlocklistRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public string Kind { get; set; } = "Domain";
    public string Pattern { get; set; } = string.Empty;
    public string PatternNormalized { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public bool Enabled { get; set; } = true;
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class LinkAbuseReportRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? LinkId { get; set; }
    public string? ReportedUrl { get; set; }
    public string Category { get; set; } = "Other";
    public string Message { get; set; } = string.Empty;
    public string Status { get; set; } = "Open";
    public string? ResolutionNote { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? ReviewedUtc { get; set; }
    public string? ReviewedBy { get; set; }
    public string? ReportedBy { get; set; }
}

public sealed class LinkRoutingRuleRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public Guid LinkId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int Priority { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime? StartUtc { get; set; }
    public DateTime? EndUtc { get; set; }
    public string ConditionsJson { get; set; } = "{}";
    public Guid TargetDestinationId { get; set; }
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public LinkRecord Link { get; set; } = null!;
}

public sealed class LinkExperimentRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public Guid LinkId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = "Draft";
    public string Metric { get; set; } = "Redirects";
    public DateTime? StartUtc { get; set; }
    public DateTime? EndUtc { get; set; }
    public Guid? WinnerVariantId { get; set; }
    public string Salt { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public LinkRecord Link { get; set; } = null!;
    public ICollection<LinkExperimentVariantRecord> Variants { get; set; } = [];
}

public sealed class LinkExperimentVariantRecord
{
    public Guid Id { get; set; }
    public Guid ExperimentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid DestinationId { get; set; }
    public int Weight { get; set; } = 50;
    public bool IsControl { get; set; }
    public bool IsEnabled { get; set; } = true;
    public LinkExperimentRecord Experiment { get; set; } = null!;
}

public sealed class LinkConversionEventRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public Guid LinkId { get; set; }
    public Guid ExperimentId { get; set; }
    public Guid? VariantId { get; set; }
    public string EventName { get; set; } = string.Empty;
    public string VisitorKeyHash { get; set; } = string.Empty;
    public string? Value { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTime OccurredUtc { get; set; }
    public DateTime ReceivedUtc { get; set; }
}

public sealed class LinkHealthCheckPolicyRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool Enabled { get; set; }
    public string Method { get; set; } = "GET";
    public string? HealthCheckPath { get; set; }
    public int TimeoutMs { get; set; } = 3000;
    public int IntervalSeconds { get; set; } = 30;
    public string ExpectedStatusCodesJson { get; set; } = "[200]";
    public int FailureThreshold { get; set; } = 3;
    public int RecoveryThreshold { get; set; } = 2;
    public int CooldownSeconds { get; set; } = 30;
    public int MaxResponseSizeBytes { get; set; } = 65536;
    public bool AllowPrivateNetwork { get; set; }
    public string AllowedPrivateHostsJson { get; set; } = "[]";
    public int? DegradedLatencyMs { get; set; }
    public bool FollowRedirects { get; set; }
    public int MaxRedirects { get; set; }
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class LinkDestinationHealthRecord
{
    public Guid DestinationId { get; set; }
    public string Status { get; set; } = "Unknown";
    public int ConsecutiveFailures { get; set; }
    public int ConsecutiveSuccesses { get; set; }
    public DateTime? LastCheckedUtc { get; set; }
    public DateTime? LastSuccessUtc { get; set; }
    public DateTime? LastFailureUtc { get; set; }
    public int? LastLatencyMs { get; set; }
    public string? LastError { get; set; }
    public DateTime? NextProbeUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public bool LastCheckManual { get; set; }
}

public sealed class LinkDestinationHealthHistoryRecord
{
    public Guid Id { get; set; }
    public Guid DestinationId { get; set; }
    public string Status { get; set; } = "Unknown";
    public string PreviousStatus { get; set; } = "Unknown";
    public DateTime CheckedUtc { get; set; }
    public int? LatencyMs { get; set; }
    public string? Error { get; set; }
    public string Source { get; set; } = "ActiveProbe";
}

public sealed class LinkRoutingHistoryRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? LinkId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid? EntityId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Actor { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; }
    public string? Summary { get; set; }
}

public sealed class LinkAnalyticsDeadLetterRecord
{
    public Guid Id { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public int Attempts { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? ProcessedUtc { get; set; }
}
