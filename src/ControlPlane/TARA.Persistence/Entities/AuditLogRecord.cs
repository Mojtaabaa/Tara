namespace TARA.Persistence.Entities;

public sealed class AuditLogRecord
{
    public long Id { get; set; }

    public string Actor { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public string? TargetId { get; set; }

    public string Outcome { get; set; } = string.Empty;

    public string? TraceId { get; set; }

    public DateTime AtUtc { get; set; }
}