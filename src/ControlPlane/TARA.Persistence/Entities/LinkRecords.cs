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
    public int AnalyticsRawRetentionDays { get; set; } = 30;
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
    public int RedirectType { get; set; } = 302;
    public bool IsPermanent { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime? ValidFromUtc { get; set; }
    public DateTime? ValidUntilUtc { get; set; }
    public string QueryPolicyJson { get; set; } = "{}";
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
    public int Priority { get; set; }
    public int Weight { get; set; } = 100;
    public bool IsPrimary { get; set; } = true;
    public bool IsEnabled { get; set; } = true;
    public DateTime? ValidFromUtc { get; set; }
    public DateTime? ValidUntilUtc { get; set; }
    public string? HealthPolicy { get; set; }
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
    public DateTime OccurredUtc { get; set; }
    public DateTime ReceivedUtc { get; set; }
    public string Outcome { get; set; } = string.Empty;
    public int? RedirectStatus { get; set; }
    public int ResolutionMs { get; set; }
    public string? VisitorKey { get; set; }
    public string? ReferrerHost { get; set; }
    public bool IsBot { get; set; }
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
