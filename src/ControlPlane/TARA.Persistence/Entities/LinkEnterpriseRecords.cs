namespace TARA.Persistence.Entities;

public sealed class LinkEnterprisePolicyRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public string? Name { get; set; }
    public bool ServiceEnabled { get; set; } = true;
    public Guid? DefaultDomainId { get; set; }
    public int? DefaultExpirationDays { get; set; }
    public int? MaxActiveLinks { get; set; }
    public int? MaxLinksPerMinute { get; set; }
    public int? MaxCustomDomains { get; set; }
    public int? MaxBulkImportRows { get; set; }
    public int? ApiRequestsPerMinute { get; set; }
    public int? QrGenerationsPerMonth { get; set; }
    public int? AnalyticsExportsPerMonth { get; set; }
    public int? MaxWebhooks { get; set; }
    public int? MaxDestinationsPerLink { get; set; }
    public int? MaxRulesPerLink { get; set; }
    public int? MaxLinkLifetimeDays { get; set; }
    public string AllowedDestinationDomainsJson { get; set; } = "[]";
    public string BlockedDestinationDomainsJson { get; set; } = "[]";
    public string AllowedRedirectStatusCodesJson { get; set; } = "[]";
    public string AllowedFeaturesJson { get; set; } = "[]";
    public long? AnalyticsEventsPerDay { get; set; }
    public int? AnalyticsRetentionDays { get; set; }
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class LinkApplicationRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ExternalKey { get; set; }
    public string Owner { get; set; } = string.Empty;
    public Guid? DefaultDomainId { get; set; }
    public Guid? DefaultPolicyId { get; set; }
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class LinkApiConsumerRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? ApplicationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public string KeyHash { get; set; } = string.Empty;
    public string ScopesJson { get; set; } = "[]";
    public string AllowedIpCidrsJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? ExpiresUtc { get; set; }
    public DateTime? RevokedUtc { get; set; }
    public DateTime? LastUsedUtc { get; set; }
    public Guid? RotatedFromId { get; set; }
    public long TotalRequests { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class LinkApiConsumerUsageRecord
{
    public Guid Id { get; set; }
    public Guid ConsumerId { get; set; }
    public Guid EnvironmentId { get; set; }
    public DateTime HourUtc { get; set; }
    public long Requests { get; set; }
}

public sealed class LinkWebhookSubscriptionRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? ApplicationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string EventTypesJson { get; set; } = "[]";
    public string Status { get; set; } = "Active";
    public string? Description { get; set; }
    public string SecretProtected { get; set; } = string.Empty;
    public bool AllowPrivateNetwork { get; set; }
    public string AllowedPrivateHostsJson { get; set; } = "[]";
    public int MaxAttempts { get; set; } = 6;
    public int TimeoutSeconds { get; set; } = 10;
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? SecretLastRotatedUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class LinkWebhookDeliveryRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid SubscriptionId { get; set; }
    public Guid EventId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string Payload { get; set; } = "{}";
    public string Status { get; set; } = "Pending";
    public int Attempts { get; set; }
    public int MaxAttempts { get; set; } = 6;
    public int? LastStatusCode { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? LastAttemptUtc { get; set; }
    public DateTime? NextAttemptUtc { get; set; }
    public DateTime? DeliveredUtc { get; set; }
    public Guid? ReplayOfDeliveryId { get; set; }
    public int ConsecutiveFailures { get; set; }
    public string? ClaimedBy { get; set; }
    public Guid? ClaimToken { get; set; }
    public DateTime? ClaimedUntilUtc { get; set; }
}

public sealed class LinkCampaignRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TenantId { get; set; }
    public Guid? ApplicationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Owner { get; set; } = string.Empty;
    public string Status { get; set; } = "Draft";
    public DateTime? StartUtc { get; set; }
    public DateTime? EndUtc { get; set; }
    public string TagsJson { get; set; } = "[]";
    public string GoalsJson { get; set; } = "[]";
    public string DefaultUtmJson { get; set; } = "{}";
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class LinkGoalConversionRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? LinkId { get; set; }
    public Guid? CampaignId { get; set; }
    public Guid? ExperimentId { get; set; }
    public Guid? VariantId { get; set; }
    public string GoalType { get; set; } = "Conversion";
    public string VisitorKeyHash { get; set; } = string.Empty;
    public string? ExternalConversionId { get; set; }
    public string? Value { get; set; }
    public string AttributionModel { get; set; } = "last_click";
    public bool IsLate { get; set; }
    public Guid? AttributedClickEventId { get; set; }
    public DateTime OccurredUtc { get; set; }
    public DateTime ReceivedUtc { get; set; }
    public string? IdempotencyKey { get; set; }
}

public sealed class LinkNotificationRuleRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string Channel { get; set; } = "Email";
    public string Severity { get; set; } = "Medium";
    public string RecipientRefsJson { get; set; } = "[]";
    public string? TemplateRef { get; set; }
    public bool Enabled { get; set; } = true;
    public int DedupWindowSeconds { get; set; } = 300;
    public int CooldownSeconds { get; set; } = 60;
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class LinkNotificationRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? RuleId { get; set; }
    public Guid? EventId { get; set; }
    public string Channel { get; set; } = "Email";
    public string Severity { get; set; } = "Medium";
    public string RecipientRef { get; set; } = string.Empty;
    public string? TemplateRef { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string BodySummary { get; set; } = string.Empty;
    public string DedupKey { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public bool Deduplicated { get; set; }
    public string? Provider { get; set; }
    public string? ProviderMessageId { get; set; }
    public int Attempts { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public string? LastError { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? NextAttemptUtc { get; set; }
    public DateTime? SentUtc { get; set; }
    public string? ClaimedBy { get; set; }
    public Guid? ClaimToken { get; set; }
    public DateTime? ClaimedUntilUtc { get; set; }
}

public sealed class LinkScheduledReportRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Frequency { get; set; } = "Daily";
    public string TimeZone { get; set; } = "UTC";
    public string Scope { get; set; } = "Environment";
    public Guid? ScopeEntityId { get; set; }
    public string Format { get; set; } = "Csv";
    public string Channel { get; set; } = "Rasa";
    public string RecipientRefsJson { get; set; } = "[]";
    public bool Enabled { get; set; } = true;
    public bool Paused { get; set; }
    public DateTime? NextRunUtc { get; set; }
    public DateTime? LastRunUtc { get; set; }
    public string? LastStatus { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public string? ClaimedBy { get; set; }
    public Guid? ClaimToken { get; set; }
    public DateTime? ClaimedUntilUtc { get; set; }
}

public sealed class LinkScheduledReportRunRecord
{
    public Guid Id { get; set; }
    public Guid ReportId { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public string Status { get; set; } = "Succeeded";
    public int RowCount { get; set; }
    public string ContentType { get; set; } = "text/csv";
    public string FileName { get; set; } = "report.csv";
    public byte[] Content { get; set; } = [];
    public int ContentBytes { get; set; }
    public string? Error { get; set; }
    public string TriggeredBy { get; set; } = "System";
    public DateTime StartedUtc { get; set; }
    public DateTime CompletedUtc { get; set; }
}

public sealed class LinkQuotaCounterRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public string CounterType { get; set; } = string.Empty;
    public DateTime PeriodStartUtc { get; set; }
    public long Value { get; set; }
}

public sealed class LinkEventInboxRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid EventId { get; set; }
    public string Handler { get; set; } = string.Empty;
    public DateTime ProcessedUtc { get; set; }
}

public sealed class LinkWorkerLeaseRecord
{
    public Guid Id { get; set; }
    public string WorkerName { get; set; } = string.Empty;
    public string ResourceKey { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public Guid LeaseToken { get; set; }
    public DateTime AcquiredUtc { get; set; }
    public DateTime RenewedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
}
