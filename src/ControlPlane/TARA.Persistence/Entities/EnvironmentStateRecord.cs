namespace TARA.Persistence.Entities;

public sealed class EnvironmentStateRecord
{
    public Guid EnvironmentId { get; set; }

    public int ActiveVersionNumber { get; set; }

    public string ActiveSha256 { get; set; } = string.Empty;

    public EnvironmentRecord Environment { get; set; } = null!;
}