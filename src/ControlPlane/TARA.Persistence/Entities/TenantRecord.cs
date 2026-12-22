namespace TARA.Persistence.Entities;

public sealed class TenantRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public required string ExternalKey { get; set; }
    public bool Enabled { get; set; } = true;
    public EnvironmentRecord Environment { get; set; } = null!;
}