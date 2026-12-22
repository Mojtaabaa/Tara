namespace TARA.Persistence.Entities;

public sealed class TrafficPolicyRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public string? RouteId { get; set; }
    public Guid? TenantId { get; set; }
    public required string PolicyJson { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public EnvironmentRecord Environment { get; set; } = null!;
    public TenantRecord? Tenant { get; set; }
}