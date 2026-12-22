namespace TARA.Persistence.Entities;

public sealed class SecurityPolicyRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public string? RouteId { get; set; }
    public required string PolicyJson { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public EnvironmentRecord Environment { get; set; } = null!;
}