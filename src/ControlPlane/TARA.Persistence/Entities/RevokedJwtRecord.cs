namespace TARA.Persistence.Entities;

public sealed class RevokedJwtRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public required string JwtId { get; set; }
    public string? TenantExternalKey { get; set; }
    public DateTime RevokedUtc { get; set; }
    public EnvironmentRecord Environment { get; set; } = null!;
}