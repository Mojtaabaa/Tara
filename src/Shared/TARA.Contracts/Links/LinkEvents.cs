namespace TARA.Contracts.Links;

public static class LinkEventTypes
{
    public const string Created = "tara.link.created";
    public const string Updated = "tara.link.updated";
    public const string Enabled = "tara.link.enabled";
    public const string Disabled = "tara.link.disabled";
    public const string Deleted = "tara.link.deleted";
    public const string Restored = "tara.link.restored";
    public const string DomainVerified = "tara.link.domain_verified";
    public const string Clicked = "tara.link.clicked";
}

public sealed record LinkEventEnvelope(
    Guid EventId,
    string EventType,
    int EventVersion,
    Guid TenantId,
    Guid EnvironmentId,
    Guid? LinkId,
    DateTime OccurredUtc,
    string? CorrelationId,
    string? SubjectId,
    object? Data);
