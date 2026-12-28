using System.Text.Json.Serialization;

namespace TARA.Contracts.Links;

// ---------- L4 Enterprise Policies / Quotas ----------

public sealed record LinkEnterprisePolicyDto(
    Guid Id,
    Guid EnvironmentId,
    Guid? TenantId,
    string? Name,
    bool ServiceEnabled,
    Guid? DefaultDomainId,
    int? DefaultExpirationDays,
    int? MaxActiveLinks,
    int? MaxLinksPerMinute,
    int? MaxCustomDomains,
    int? MaxBulkImportRows,
    int? ApiRequestsPerMinute,
    int? QrGenerationsPerMonth,
    int? AnalyticsExportsPerMonth,
    int? MaxWebhooks,
    int? MaxDestinationsPerLink,
    int? MaxRulesPerLink,
    int? MaxLinkLifetimeDays,
    IReadOnlyList<string> AllowedDestinationDomains,
    IReadOnlyList<string> BlockedDestinationDomains,
    IReadOnlyList<int> AllowedRedirectStatusCodes,
    IReadOnlyList<string> AllowedFeatures,
    long? AnalyticsEventsPerDay,
    int? AnalyticsRetentionDays,
    DateTime CreatedUtc,
    DateTime UpdatedUtc,
    string CreatedBy,
    string? UpdatedBy,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record SaveLinkEnterprisePolicyRequest(
    string? Name = null,
    Guid? TenantId = null,
    bool ServiceEnabled = true,
    Guid? DefaultDomainId = null,
    int? DefaultExpirationDays = null,
    int? MaxActiveLinks = null,
    int? MaxLinksPerMinute = null,
    int? MaxCustomDomains = null,
    int? MaxBulkImportRows = null,
    int? ApiRequestsPerMinute = null,
    int? QrGenerationsPerMonth = null,
    int? AnalyticsExportsPerMonth = null,
    int? MaxWebhooks = null,
    int? MaxDestinationsPerLink = null,
    int? MaxRulesPerLink = null,
    int? MaxLinkLifetimeDays = null,
    IReadOnlyList<string>? AllowedDestinationDomains = null,
    IReadOnlyList<string>? BlockedDestinationDomains = null,
    IReadOnlyList<int>? AllowedRedirectStatusCodes = null,
    IReadOnlyList<string>? AllowedFeatures = null,
    long? AnalyticsEventsPerDay = null,
    int? AnalyticsRetentionDays = null,
    bool ClearDefaultDomain = false,
    bool ClearDefaultExpiration = false);

public sealed record LinkQuotaUsageDto(
    Guid EnvironmentId,
    Guid? TenantId,
    int ActiveLinks,
    int LimitsLinks,
    int LinksCreatedLastMinute,
    int CustomDomains,
    int Webhooks,
    int ApiConsumers,
    long ApiRequestsLast24h,
    long AnalyticsEventsLast24h,
    DateTime ComputedUtc,
    LinkEnterprisePolicyDto EffectivePolicy,
    IReadOnlyDictionary<string, string> Utilization);

public sealed record LinkQuotaExceededNotice(
    string Quota,
    int? Limit,
    int Current,
    string? TenantExternalKey = null);

// ---------- Applications / Ownership ----------

public sealed record LinkApplicationDto(
    Guid Id,
    Guid EnvironmentId,
    Guid TenantId,
    string Name,
    string? ExternalKey,
    string Owner,
    Guid? DefaultDomainId,
    Guid? DefaultPolicyId,
    DateTime CreatedUtc,
    DateTime UpdatedUtc,
    string CreatedBy,
    string? UpdatedBy,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record SaveLinkApplicationRequest(
    string Name,
    string? ExternalKey = null,
    string? Owner = null,
    Guid? DefaultDomainId = null,
    Guid? DefaultPolicyId = null,
    bool ClearDefaultDomain = false,
    bool ClearDefaultPolicy = false);

public sealed record UpdateLinkOwnershipRequest(Guid? ApplicationId, string? Owner, bool ClearApplication = false);

public sealed record LinkOwnershipDto(
    Guid LinkId,
    Guid? ApplicationId,
    string? ApplicationName,
    string? Owner,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record LinkCampaignUtmApplyResultDto(int Updated);

public sealed record LinkInactiveLinkDto(
    Guid Id,
    string Title,
    string Slug,
    DateTime? LastAccessedUtc,
    DateTime CreatedUtc);

// ---------- API Consumers ----------

public sealed record LinkApiConsumerDto(
    Guid Id,
    Guid EnvironmentId,
    Guid? TenantId,
    Guid? ApplicationId,
    string Name,
    string KeyPrefix,
    IReadOnlyList<string> Scopes,
    IReadOnlyList<string> AllowedIpCidrs,
    bool IsActive,
    DateTime CreatedUtc,
    DateTime? ExpiresUtc,
    DateTime? RevokedUtc,
    DateTime? LastUsedUtc,
    string CreatedBy,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record LinkApiConsumerCreatedDto(LinkApiConsumerDto Consumer, string Secret);

public sealed record CreateLinkApiConsumerRequest(
    string Name,
    IReadOnlyList<string>? Scopes = null,
    Guid? TenantId = null,
    Guid? ApplicationId = null,
    IReadOnlyList<string>? AllowedIpCidrs = null,
    DateTime? ExpiresUtc = null);

public sealed record UpdateLinkApiConsumerRequest(
    string? Name = null,
    IReadOnlyList<string>? Scopes = null,
    IReadOnlyList<string>? AllowedIpCidrs = null,
    DateTime? ExpiresUtc = null,
    bool ClearExpires = false,
    Guid? ApplicationId = null,
    bool ClearApplication = false);

public sealed record RotateLinkApiConsumerRequest(DateTime? NewExpiresUtc = null);

public sealed record LinkApiConsumerUsageDto(
    Guid ConsumerId,
    string Name,
    long TotalRequests,
    long RequestsLast24h,
    DateTime? LastUsedUtc,
    IReadOnlyList<LinkApiConsumerUsageBucketDto> RecentBuckets,
    int QuotaPerMinute,
    string? EffectivePolicySummary);

public sealed record LinkApiConsumerUsageBucketDto(DateTime HourUtc, long Requests);

// ---------- Events / Webhooks ----------

public static class LinkEventCatalog
{
    public const string LinkCreated = "tara.link.created";
    public const string LinkUpdated = "tara.link.updated";
    public const string LinkDeleted = "tara.link.deleted";
    public const string LinkRestored = "tara.link.restored";
    public const string LinkPublished = "tara.link.snapshot_published";
    public const string LinkExpired = "tara.link.expired";
    public const string LinkDisabled = "tara.link.disabled";
    public const string LinkQuarantined = "tara.link.security.quarantined";
    public const string LinkUsageLimitReached = "tara.link.usage.limit_reached";
    public const string DestinationUnhealthy = "tara.link.destination.health.unhealthy";
    public const string DestinationRecovered = "tara.link.destination.health.recovered";
    public const string DomainVerified = "tara.link.domain_verified";
    public const string AbuseReported = "tara.link.security.abuse_reported";
    public const string QuotaExceeded = "tara.link.quota_exceeded";
    public const string ConversionRecorded = "tara.link.conversion.recorded";
    public const string CampaignStarted = "tara.link.campaign.started";
    public const string CampaignEnded = "tara.link.campaign.ended";
    public const string WebhookTest = "tara.link.webhook.test";
    public const string WebhookDeliveryFailed = "tara.link.webhook.delivery_failed";
    public const string BulkJobCompleted = "tara.link.bulk_job.completed";
    public const string BulkJobFailed = "tara.link.bulk_job.failed";
    public const string All = "*";

    public static readonly IReadOnlyList<string> Supported =
    [
        LinkCreated, LinkUpdated, LinkDeleted, LinkRestored, LinkPublished, LinkExpired, LinkDisabled, LinkQuarantined,
        LinkUsageLimitReached, DestinationUnhealthy, DestinationRecovered, DomainVerified, AbuseReported, QuotaExceeded,
        ConversionRecorded, CampaignStarted, CampaignEnded, WebhookTest, WebhookDeliveryFailed, BulkJobCompleted,
        BulkJobFailed, All,
    ];

    public static bool IsSupported(string eventType) =>
        Supported.Contains(eventType, StringComparer.OrdinalIgnoreCase) ||
        eventType.StartsWith("tara.link.", StringComparison.OrdinalIgnoreCase);
}

public sealed record LinkWebhookSubscriptionDto(
    Guid Id,
    Guid EnvironmentId,
    Guid? TenantId,
    Guid? ApplicationId,
    string Name,
    string Url,
    IReadOnlyList<string> EventTypes,
    string Status,
    string? Description,
    bool AllowPrivateNetwork,
    IReadOnlyList<string> AllowedPrivateHosts,
    int MaxAttempts,
    int TimeoutSeconds,
    DateTime CreatedUtc,
    DateTime UpdatedUtc,
    string CreatedBy,
    string? UpdatedBy,
    DateTime? SecretLastRotatedUtc,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record LinkWebhookSubscriptionCreatedDto(LinkWebhookSubscriptionDto Subscription, string Secret);

public sealed record SaveLinkWebhookSubscriptionRequest(
    string Name,
    string Url,
    IReadOnlyList<string> EventTypes,
    string? Description = null,
    Guid? TenantId = null,
    Guid? ApplicationId = null,
    bool AllowPrivateNetwork = false,
    IReadOnlyList<string>? AllowedPrivateHosts = null,
    int MaxAttempts = 6,
    int TimeoutSeconds = 10);

public sealed record LinkWebhookDeliveryDto(
    Guid Id,
    Guid SubscriptionId,
    Guid EventId,
    string EventType,
    string Status,
    int Attempts,
    int MaxAttempts,
    int? LastStatusCode,
    string? LastError,
    DateTime CreatedUtc,
    DateTime? LastAttemptUtc,
    DateTime? NextAttemptUtc,
    DateTime? DeliveredUtc,
    Guid? ReplayOfDeliveryId = null);

public sealed record LinkWebhookDeliveryDetailDto(
    LinkWebhookDeliveryDto Delivery,
    string PayloadPreview,
    string PayloadSha256);

public sealed record LinkWebhookStatsDto(
    int ActiveSubscriptions,
    int PausedSubscriptions,
    long Pending,
    long Retrying,
    long Succeeded,
    long DeadLettered,
    double SuccessRatePercent,
    DateTime ComputedUtc);

public sealed record LinkWebhookTestResultDto(bool Success, int? StatusCode, string? Error, Guid DeliveryId, TimeSpan Duration);

// ---------- Campaigns / UTM / Conversions ----------

public sealed record LinkUtmParametersDto(
    string? Source = null,
    string? Medium = null,
    string? Campaign = null,
    string? Term = null,
    string? Content = null,
    bool Override = false);

public sealed record LinkCampaignDto(
    Guid Id,
    Guid EnvironmentId,
    Guid TenantId,
    Guid? ApplicationId,
    string Name,
    string? Description,
    string Owner,
    string Status,
    DateTime? StartUtc,
    DateTime? EndUtc,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> Goals,
    LinkUtmParametersDto DefaultUtm,
    DateTime CreatedUtc,
    DateTime UpdatedUtc,
    string CreatedBy,
    string? UpdatedBy,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record SaveLinkCampaignRequest(
    string Name,
    string? Description = null,
    string? Owner = null,
    Guid? ApplicationId = null,
    DateTime? StartUtc = null,
    DateTime? EndUtc = null,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? Goals = null,
    LinkUtmParametersDto? DefaultUtm = null);

public sealed record LinkCampaignLinkDto(Guid LinkId, string Title, string ShortUrl, DateTime? ValidUntilUtc, string Status);

public sealed record AttachCampaignLinksRequest(IReadOnlyList<Guid> LinkIds, bool ApplyDefaultUtm = false);

public sealed record LinkCampaignAnalyticsDto(
    Guid CampaignId,
    string Name,
    string Status,
    DateTime FromUtc,
    DateTime ToUtc,
    long TotalClicks,
    long ValidRedirects,
    long Errors,
    long EstimatedUniqueVisitors,
    long HumanClicks,
    long BotClicks,
    int TotalLinks,
    int ActiveLinks,
    int ExpiredLinks,
    bool ConversionAvailable,
    string ConversionNote,
    long Conversions,
    double? ConversionRatePercent,
    IReadOnlyList<LinkCampaignBreakdownDto> ByDevice,
    IReadOnlyList<LinkCampaignBreakdownDto> ByReferrer,
    IReadOnlyList<LinkCampaignBreakdownDto> ByUtmSource,
    IReadOnlyList<LinkCampaignBreakdownDto> ByUtmMedium,
    IReadOnlyList<LinkCampaignBreakdownDto> ByUtmCampaign,
    IReadOnlyList<LinkCampaignBreakdownDto> ByCountry,
    IReadOnlyList<LinkCampaignBreakdownDto> ByLink,
    IReadOnlyList<LinkCampaignBreakdownDto> ByVariant);

public sealed record LinkCampaignBreakdownDto(string Name, long Clicks, long UniqueApprox);

public sealed record LinkGoalConversionDto(
    Guid Id,
    Guid EnvironmentId,
    Guid? TenantId,
    Guid? LinkId,
    Guid? CampaignId,
    Guid? ExperimentId,
    Guid? VariantId,
    string GoalType,
    string? ExternalConversionId,
    string? Value,
    string AttributionModel,
    bool IsLate,
    Guid? AttributedClickEventId,
    DateTime OccurredUtc,
    DateTime ReceivedUtc);

public sealed record CreateLinkGoalConversionRequest(
    string GoalType,
    string VisitorKey,
    Guid? LinkId = null,
    Guid? CampaignId = null,
    string? ExternalConversionId = null,
    string? Value = null,
    DateTime? OccurredUtc = null,
    string AttributionModel = "last_click",
    int? AttributionWindowDays = null,
    string? IdempotencyKey = null);

public sealed record LinkUtmPreviewRequest(
    string BaseUrl,
    LinkUtmParametersDto Utm,
    IReadOnlyDictionary<string, string>? ExistingQuery = null,
    bool PreserveExisting = true);

public sealed record LinkUtmPreviewResult(string Url, IReadOnlyList<string> AppliedParameters, IReadOnlyList<string> ConflictingParameters);

// ---------- Notifications (RASA) ----------

public sealed record LinkNotificationRuleDto(
    Guid Id,
    Guid EnvironmentId,
    Guid? TenantId,
    string Name,
    string EventType,
    string Channel,
    string Severity,
    IReadOnlyList<string> RecipientRefs,
    string? TemplateRef,
    bool Enabled,
    int DedupWindowSeconds,
    int CooldownSeconds,
    DateTime CreatedUtc,
    DateTime UpdatedUtc,
    string CreatedBy,
    string? UpdatedBy,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record SaveLinkNotificationRuleRequest(
    string Name,
    string EventType,
    string Channel = "Email",
    string Severity = "Medium",
    IReadOnlyList<string>? RecipientRefs = null,
    string? TemplateRef = null,
    bool Enabled = true,
    int DedupWindowSeconds = 300,
    int CooldownSeconds = 60,
    Guid? TenantId = null);

public sealed record LinkNotificationDto(
    Guid Id,
    Guid EnvironmentId,
    Guid? TenantId,
    Guid? RuleId,
    Guid? EventId,
    string Channel,
    string Severity,
    string RecipientRef,
    string? TemplateRef,
    string Subject,
    string Status,
    bool Deduplicated,
    string? Provider,
    string? ProviderMessageId,
    int Attempts,
    string? LastError,
    DateTime CreatedUtc,
    DateTime? SentUtc);

// ---------- Scheduled Reports ----------

public sealed record LinkScheduledReportDto(
    Guid Id,
    Guid EnvironmentId,
    Guid? TenantId,
    string Name,
    string Frequency,
    string TimeZone,
    string Scope,
    Guid? ScopeEntityId,
    string Format,
    string Channel,
    IReadOnlyList<string> RecipientRefs,
    bool Enabled,
    bool Paused,
    DateTime? NextRunUtc,
    DateTime? LastRunUtc,
    string? LastStatus,
    string? LastError,
    string CreatedBy,
    DateTime CreatedUtc,
    DateTime UpdatedUtc,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record SaveLinkScheduledReportRequest(
    string Name,
    string Frequency,
    string TimeZone = "UTC",
    string Scope = "Environment",
    Guid? ScopeEntityId = null,
    string Format = "Csv",
    string Channel = "Rasa",
    IReadOnlyList<string>? RecipientRefs = null,
    bool Enabled = true,
    Guid? TenantId = null,
    DateTime? FirstRunUtc = null);

public sealed record LinkScheduledReportRunDto(
    Guid Id,
    Guid ReportId,
    Guid EnvironmentId,
    string Status,
    int RowCount,
    string ContentType,
    string FileName,
    int ContentBytes,
    string? Error,
    DateTime StartedUtc,
    DateTime CompletedUtc);

// ---------- Enterprise Dashboard ----------

public sealed record LinkEnterpriseDashboardDto(
    Guid EnvironmentId,
    DateTime ComputedUtc,
    int LinksTotal,
    int LinksActive,
    int LinksExpired,
    int LinksArchived,
    int LinksSensitive,
    int Tenants,
    int Applications,
    int ApiConsumers,
    int ApiConsumersActive,
    long ApiRequestsLast24h,
    int CustomDomains,
    long RedirectTrafficLast30d,
    int CampaignsActive,
    int CampaignsTotal,
    long GoalConversionsLast30d,
    int HealthyDestinations,
    int UnhealthyDestinations,
    int UnknownHealthDestinations,
    long FailedWebhooks,
    long PendingWebhooks,
    long NotificationFailures,
    int ActiveScheduledReports,
    long ScheduledReportRunsLast30d,
    long AnalyticsEventsStored,
    int ProxyNodesTotal,
    int ProxyNodesHealthy,
    IReadOnlyList<LinkCampaignBreakdownDto> TrafficByTenant,
    IReadOnlyList<LinkQuotaUtilizationRow> QuotaUtilization);

public sealed record LinkQuotaUtilizationRow(
    Guid? TenantId,
    string ScopeName,
    int ActiveLinks,
    int? MaxActiveLinks,
    int ApiConsumers,
    long ApiRequestsLast24h,
    int Webhooks,
    int? MaxWebhooks);

// ---------- SDK / developer info ----------

public sealed record LinkEnterpriseFeatureInfoDto(
    string ApiVersion,
    IReadOnlyList<string> EventTypes,
    IReadOnlyList<string> WebhookHeaders,
    string WebhookSignatureAlgorithm,
    string WebhookSignatureCanonical,
    IReadOnlyList<string> IdempotencyHeaders,
    IReadOnlyList<string> SdkPackages);

public sealed record LinkAutomationRunResultDto(
    Guid EnvironmentId,
    DateTime RunUtc,
    int ExpiredDisabled,
    int ExpiringNotified,
    int Archived,
    int PolicyViolations,
    int Quarantined,
    int InactiveIdentified);
