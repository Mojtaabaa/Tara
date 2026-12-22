namespace TARA.Persistence.Entities;

public sealed class GatewayApiKeyRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid? TenantId { get; set; }
    public required string KeyHash { get; set; }
    public required string Prefix { get; set; }
    public string? Label { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? RevokedUtc { get; set; }
    public EnvironmentRecord Environment { get; set; } = null!;
    public TenantRecord? Tenant { get; set; }
}