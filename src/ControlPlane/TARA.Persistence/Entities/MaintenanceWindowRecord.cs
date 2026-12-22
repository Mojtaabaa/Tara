namespace TARA.Persistence.Entities;

public sealed class MaintenanceWindowRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public DateTime StartsUtc { get; set; }
    public DateTime EndsUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; }
}