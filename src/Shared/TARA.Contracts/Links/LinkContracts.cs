using System.Text.Json.Serialization;

namespace TARA.Contracts.Links;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public sealed record LinkListItemDto(
    Guid Id,
    string Title,
    string ShortUrl,
    string DestinationUrl,
    string Domain,
    string Status,
    long TotalClicks,
    DateTime CreatedUtc,
    DateTime? ExpiresUtc,
    string CreatedBy,
    Guid? CategoryId,
    IReadOnlyList<Guid> TagIds,
    Guid TenantId,
    string? TenantExternalKey = null,
    Guid? ApplicationId = null,
    string? Owner = null,
    Guid? CampaignId = null);

public sealed record LinkDto(
    Guid Id,
    Guid EnvironmentId,
    Guid TenantId,
    string? TenantExternalKey,
    Guid DomainId,
    string Domain,
    string Slug,
    string ShortUrl,
    string Title,
    string? Description,
    string DestinationUrl,
    int RedirectType,
    string Status,
    bool IsEnabled,
    bool IsPermanent,
    DateTime? ValidFromUtc,
    DateTime? ValidUntilUtc,
    Guid? CategoryId,
    string? CategoryName,
    IReadOnlyList<LinkTagDto> Tags,
    LinkQueryPolicyDto QueryPolicy,
    long TotalClicks,
    DateTime CreatedUtc,
    string CreatedBy,
    DateTime UpdatedUtc,
    string? UpdatedBy,
    DateTime? DeletedUtc,
    [property: JsonPropertyName("etag")] string? ETag,
    bool HasPassword = false,
    DateTime? PasswordUpdatedUtc = null,
    int? UsageLimit = null,
    int UsedCount = 0,
    LinkAccessPolicyDto? AccessPolicy = null,
    int? RateLimitPerMinute = null,
    bool RateLimitDistributed = false,
    bool RateLimitFailOpen = false,
    bool IsQuarantined = false,
    string? QuarantinedReason = null,
    Guid? ApplicationId = null,
    string? Owner = null,
    Guid? CampaignId = null);

public sealed record LinkAccessPolicyDto(
    IReadOnlyList<string>? AllowedCidrs = null,
    IReadOnlyList<string>? DeniedCidrs = null,
    IReadOnlyList<string>? AllowedCountries = null,
    IReadOnlyList<string>? DeniedCountries = null,
    IReadOnlyList<string>? AllowedDevices = null,
    IReadOnlyList<string>? DeniedDevices = null,
    IReadOnlyList<string>? AllowedBrowsers = null,
    IReadOnlyList<string>? DeniedBrowsers = null,
    IReadOnlyList<string>? AllowedOperatingSystems = null,
    IReadOnlyList<string>? DeniedOperatingSystems = null,
    bool BlockBots = false);

public sealed record LinkQueryPolicyDto(
    string Mode = "None",
    IReadOnlyList<string>? AllowedParams = null,
    IReadOnlyDictionary<string, string>? FixedParams = null,
    LinkUtmDto? Utm = null);

public sealed record LinkUtmDto(
    string? Source = null,
    string? Medium = null,
    string? Campaign = null,
    string? Term = null,
    string? Content = null,
    bool Override = false);

public sealed record CreateLinkRequest(
    string Title,
    Guid? DomainId,
    string? Slug,
    string DestinationUrl,
    string? Description = null,
    int RedirectType = 302,
    DateTime? ValidFromUtc = null,
    DateTime? ValidUntilUtc = null,
    Guid? CategoryId = null,
    IReadOnlyList<Guid>? TagIds = null,
    LinkQueryPolicyDto? QueryPolicy = null,
    bool? IsEnabled = null,
    Guid? TenantId = null,
    string? Password = null,
    int? UsageLimit = null,
    LinkAccessPolicyDto? AccessPolicy = null,
    int? RateLimitPerMinute = null,
    bool RateLimitDistributed = false,
    bool RateLimitFailOpen = false);

public sealed record UpdateLinkRequest(
    string? Title = null,
    string? Description = null,
    string? DestinationUrl = null,
    int? RedirectType = null,
    DateTime? ValidFromUtc = null,
    bool ClearValidFrom = false,
    DateTime? ValidUntilUtc = null,
    bool ClearValidUntil = false,
    Guid? CategoryId = null,
    bool ClearCategory = false,
    IReadOnlyList<Guid>? TagIds = null,
    LinkQueryPolicyDto? QueryPolicy = null,
    int? UsageLimit = null,
    bool ClearUsageLimit = false,
    bool ResetUsage = false,
    LinkAccessPolicyDto? AccessPolicy = null,
    bool ClearAccessPolicy = false,
    int? RateLimitPerMinute = null,
    bool ClearRateLimit = false,
    bool RateLimitDistributed = false,
    bool RateLimitFailOpen = false,
    string? Password = null,
    bool ClearPassword = false);

public sealed record BulkLinkIdsRequest(IReadOnlyList<Guid>? LinkIds);

public sealed record BulkOperationFailure(Guid Id, string Code, string Message);

public sealed record BulkOperationResult(IReadOnlyList<Guid> Succeeded, IReadOnlyList<BulkOperationFailure> Failed);

public sealed record DuplicateLinkRequest(string? Slug = null, string? Title = null);

public sealed record LinkDomainDto(
    Guid Id,
    Guid EnvironmentId,
    Guid TenantId,
    string? TenantExternalKey,
    string Host,
    bool IsDefault,
    bool IsDefaultForTenant,
    bool Enabled,
    string VerificationStatus,
    string? VerificationMethod,
    string DnsStatus,
    DateTime? LastDnsCheckedUtc,
    string HealthStatus,
    string? CertificateThumbprint,
    DateTime? CertificateExpiresUtc,
    int LinkCount,
    int EnabledLinkCount,
    int? RedirectStatusCodeOverride,
    int? RateLimitPerMinute,
    string? VerificationRecordName,
    string? VerificationToken,
    DateTime CreatedUtc,
    DateTime UpdatedUtc,
    [property: JsonPropertyName("etag")] string? ETag);

public sealed record CreateLinkDomainRequest(
    string Host,
    Guid? TenantId = null,
    string VerificationMethod = "DnsTxt");

public sealed record UpdateLinkDomainRequest(
    bool? Enabled = null,
    bool? IsDefault = null,
    bool? IsDefaultForTenant = null,
    int? RedirectStatusCodeOverride = null,
    bool ClearRedirectStatusCodeOverride = false,
    int? RateLimitPerMinute = null,
    string? CertificateThumbprint = null,
    DateTime? CertificateExpiresUtc = null,
    string? HealthStatus = null);

public sealed record VerifyLinkDomainRequest(string Method = "DnsTxt", string? Evidence = null);

public sealed record LinkCategoryDto(
    Guid Id,
    Guid EnvironmentId,
    Guid TenantId,
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive,
    int LinkCount);

public sealed record UpsertLinkCategoryRequest(
    string Name,
    string? Description = null,
    int? SortOrder = null,
    bool? IsActive = null);

public sealed record LinkTagDto(Guid Id, Guid EnvironmentId, Guid TenantId, string Name, string? Color);

public sealed record UpsertLinkTagRequest(string Name, string? Color = null);

public sealed record LinkSettingsDto(
    int SlugDefaultLength,
    int SlugMinLength,
    int SlugMaxLength,
    IReadOnlyList<string> ReservedSlugs,
    int DefaultRedirectStatus,
    int ExpiredStatusCode,
    int AnalyticsRawRetentionDays,
    int RateLimitPerMinute,
    [property: JsonPropertyName("etag")] string? ETag = null,
    int AnalyticsAggregateRetentionMonths = 24);

public sealed record UpdateLinkSettingsRequest(
    int? SlugDefaultLength = null,
    int? SlugMinLength = null,
    int? SlugMaxLength = null,
    IReadOnlyList<string>? ReservedSlugs = null,
    int? DefaultRedirectStatus = null,
    int? ExpiredStatusCode = null,
    int? AnalyticsRawRetentionDays = null,
    int? RateLimitPerMinute = null,
    int? AnalyticsAggregateRetentionMonths = null);

public sealed record LinkAnalyticsSummaryDto(
    int TotalLinks,
    int ActiveLinks,
    int DisabledLinks,
    int ExpiredLinks,
    int LinksCreatedToday,
    long ClicksToday,
    long TotalClicks,
    double ErrorRatePercent,
    IReadOnlyList<TopLinkDto> TopLinks,
    IReadOnlyList<LinkAnalyticsPointDto> Timeline,
    IReadOnlyList<LinkAnalyticsBreakdownDto> TopDomains);

public sealed record TopLinkDto(Guid LinkId, string Title, string ShortUrl, long Clicks);

public sealed record LinkAnalyticsBreakdownDto(string Name, long Clicks);

public sealed record LinkAnalyticsPointDto(DateTime BucketStartUtc, long Clicks, long Errors);

public sealed record LinkAnalyticsDto(
    Guid LinkId,
    long TotalClicks,
    long UniqueVisitorsApprox,
    long RedirectSuccess,
    long RedirectFailure,
    long ExpiredRequests,
    long DisabledRequests,
    long InvalidSlugRequests,
    IReadOnlyList<LinkAnalyticsPointDto> ByDay,
    IReadOnlyList<LinkAnalyticsPointDto> ByHour,
    double AverageResolutionMs,
    double P95ResolutionMs,
    double P99ResolutionMs);

public sealed record LinkAnalyticsIngestRequest(string NodeId, IReadOnlyList<LinkClickEventDto>? Events);

public sealed record LinkAnalyticsIngestAcceptedDto(int Accepted);

public sealed record LinkCapabilitiesDto(
    bool Enabled,
    IReadOnlyList<string> Permissions,
    IReadOnlyDictionary<string, bool>? Features = null);

public sealed record LinkClickEventDto(
    Guid EventId,
    Guid EnvironmentId,
    Guid? TenantId,
    Guid? LinkId,
    Guid? DomainId,
    DateTime OccurredUtc,
    string Outcome,
    int? RedirectStatus,
    int ResolutionMs,
    string? VisitorKey,
    string? ReferrerHost,
    bool IsBot,
    Guid? DestinationId = null,
    string? DeviceType = null,
    string? Browser = null,
    string? OperatingSystem = null,
    string? CountryCode = null,
    string? UtmSource = null,
    string? UtmMedium = null,
    string? UtmCampaign = null,
    string? UtmTerm = null,
    string? UtmContent = null,
    Guid? RuleId = null,
    Guid? ExperimentId = null,
    Guid? VariantId = null,
    string? DecisionReason = null,
    int? PolicyVersion = null,
    string? CorrelationId = null);

public sealed record SetLinkPasswordRequest(string Password);

public sealed record LinkUsageSettingsRequest(int? UsageLimit, bool ResetUsage = false);

public sealed record LinkAccessPolicyRequest(LinkAccessPolicyDto? Policy, int? RateLimitPerMinute = null,
    bool RateLimitDistributed = false, bool RateLimitFailOpen = false);

public sealed record LinkSecuritySettingsDto(
    bool HasPassword,
    DateTime? PasswordUpdatedUtc,
    int? UsageLimit,
    int UsedCount,
    LinkAccessPolicyDto? AccessPolicy,
    int? RateLimitPerMinute,
    bool RateLimitDistributed,
    bool RateLimitFailOpen,
    [property: JsonPropertyName("etag")] string? ETag);

public sealed record LinkPasswordVerifyRequest(Guid LinkId, Guid EnvironmentId, string Password, string? ClientKey = null);

public sealed record LinkPasswordVerifyResponse(bool Valid, string? Code = null, int? RetryAfterSeconds = null);

public sealed record LinkUsageConsumeRequest(Guid LinkId, Guid EnvironmentId, string ConsumptionKey);

public sealed record LinkUsageConsumeResponse(bool Consumed, string Code, int UsedCount, int? Remaining);

public sealed record LinkQrOptionsDto(
    string Format = "png",
    int Size = 512,
    string ForegroundColor = "#000000",
    string BackgroundColor = "#FFFFFF",
    bool TransparentBackground = false,
    int QuietZoneModules = 4,
    string ErrorCorrectionLevel = "M",
    string? LogoBase64 = null,
    int LogoSizePercent = 20);

public sealed record LinkQrTemplateDto(
    Guid Id,
    Guid EnvironmentId,
    Guid? TenantId,
    string Name,
    LinkQrOptionsDto Options,
    DateTime CreatedUtc,
    DateTime UpdatedUtc,
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record UpsertLinkQrTemplateRequest(string Name, LinkQrOptionsDto Options);

public sealed record BulkQrRequest(IReadOnlyList<Guid>? LinkIds, LinkQrOptionsDto? Options = null);

public sealed record LinkBulkCreateRequest(IReadOnlyList<CreateLinkRequest>? Links);

public sealed record LinkBulkCreateResult(IReadOnlyList<LinkDto> Succeeded, IReadOnlyList<BulkOperationFailure> Failed);

public sealed record LinkBulkUpdateRequest(
    IReadOnlyList<Guid>? LinkIds,
    Guid? CategoryId = null,
    bool ClearCategory = false,
    IReadOnlyList<Guid>? AddTagIds = null,
    IReadOnlyList<Guid>? RemoveTagIds = null,
    bool? IsEnabled = null);

public sealed record LinkImportRowPreview(
    int RowNumber,
    string? Title,
    string? Slug,
    string? Host,
    string? DestinationUrl,
    bool Valid,
    string? Error);

public sealed record LinkImportError(int RowNumber, string Field, string Message);

public sealed record LinkImportPreviewDto(
    int TotalRows,
    int ValidRows,
    int InvalidRows,
    IReadOnlyList<LinkImportRowPreview> Rows,
    IReadOnlyList<LinkImportError> Errors);

public sealed record LinkJobDto(
    Guid Id,
    string JobType,
    string Status,
    int Total,
    int Processed,
    int Succeeded,
    int Failed,
    bool CancelRequested,
    string? ErrorMessage,
    DateTime CreatedUtc,
    DateTime? StartedUtc,
    DateTime? CompletedUtc,
    string? ResultFileName,
    int? ResultSizeBytes);

public sealed record LinkJobCreatedDto(Guid Id, string Status);

public sealed record LinkExportRequest(
    string Format = "csv",
    string? Status = null,
    Guid? DomainId = null,
    Guid? TenantId = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null);

public sealed record LinkAdvancedAnalyticsDto(
    Guid EnvironmentId,
    DateTime FromUtc,
    DateTime ToUtc,
    long TotalClicks,
    long ApproxUniqueVisitors,
    long ErrorRequests,
    double ErrorRatePercent,
    double P95ResolutionMs,
    double P99ResolutionMs,
    bool IncludesRawEvents,
    IReadOnlyList<LinkAnalyticsPointDto> ByDay,
    IReadOnlyList<LinkAnalyticsPointDto> ByHour,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByDomain,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByTenant,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByCategory,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByTag,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByBrowser,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByOperatingSystem,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByDevice,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByBot,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByReferrer,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByUtmSource,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByUtmMedium,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByUtmCampaign,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByCountry,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ErrorsByCode,
    IReadOnlyList<LinkAnalyticsBreakdownDto> ByEnvironment);

public sealed record LinkRollupBackfillRequest(DateTime FromUtc, DateTime ToUtc);

public sealed record LinkReconcileRequest(DateTime DayUtc);

public sealed record LinkRetentionRunRequest(DateTime? NowUtc = null);

public sealed record LinkRetentionRunResponse(
    int RawEventsDeleted,
    int HourlyStatsDeleted,
    int DailyStatsDeleted,
    int DimensionStatsDeleted,
    int EventsRolledUp,
    int ExpiredJobPayloadsCleared);

public sealed record LinkRollupChangeResponse(int Changed);

public sealed record LinkCacheStatusDto(bool Enabled, long Hits, long Misses, long Invalidations, long Errors);

public sealed record LinkQuarantineRequest(string Reason);

public sealed record LinkBlocklistEntryDto(
    Guid Id,
    Guid EnvironmentId,
    Guid? TenantId,
    string Kind,
    string Pattern,
    string? Reason,
    bool Enabled,
    DateTime CreatedUtc,
    string CreatedBy);

public sealed record CreateLinkBlocklistEntryRequest(
    string Pattern,
    string Kind = "Domain",
    Guid? TenantId = null,
    string? Reason = null);

public sealed record LinkAbuseReportDto(
    Guid Id,
    Guid EnvironmentId,
    Guid? LinkId,
    string? ReportedUrl,
    string Category,
    string Message,
    string Status,
    string? ResolutionNote,
    DateTime CreatedUtc,
    DateTime? ReviewedUtc,
    string? ReviewedBy);

public sealed record CreateLinkAbuseReportRequest(
    Guid? LinkId = null,
    string? ReportedUrl = null,
    string Category = "Other",
    string Message = "");

public sealed record ResolveLinkAbuseReportRequest(string Status = "Reviewed", string? ResolutionNote = null);

public sealed record LinkAnalyticsPipelineStatusDto(
    long Enqueued,
    long QueueDropped,
    long Published,
    long PublishFailed,
    long Consumed,
    long ConsumerRetried,
    long DeadLettered,
    long FallbackLocal,
    long EventLoss,
    int DeadLetterRows);
