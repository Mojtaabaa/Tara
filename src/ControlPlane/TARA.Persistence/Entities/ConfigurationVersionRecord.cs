namespace TARA.Persistence.Entities;

public sealed class ConfigurationVersionRecord
{
    public Guid Id { get; set; }

    public Guid EnvironmentId { get; set; }

    public int VersionNumber { get; set; }

    public string Sha256 { get; set; } = string.Empty;

    public string PayloadJson { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public EnvironmentRecord Environment { get; set; } = null!;
}