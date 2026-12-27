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
    string? TenantExternalKey = null);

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
    [property: JsonPropertyName("etag")] string? ETag);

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
    Guid? TenantId = null);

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
    LinkQueryPolicyDto? QueryPolicy = null);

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
    [property: JsonPropertyName("etag")] string? ETag = null);

public sealed record UpdateLinkSettingsRequest(
    int? SlugDefaultLength = null,
    int? SlugMinLength = null,
    int? SlugMaxLength = null,
    IReadOnlyList<string>? ReservedSlugs = null,
    int? DefaultRedirectStatus = null,
    int? ExpiredStatusCode = null,
    int? AnalyticsRawRetentionDays = null,
    int? RateLimitPerMinute = null);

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

public sealed record LinkCapabilitiesDto(bool Enabled, IReadOnlyList<string> Permissions);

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
    Guid? DestinationId = null);
