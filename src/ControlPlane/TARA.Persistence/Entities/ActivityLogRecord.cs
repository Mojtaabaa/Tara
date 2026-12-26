namespace TARA.Persistence.Entities;

public sealed class ActivityLogRecord
{
    public long Id { get; set; }

    public string Actor { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public string? ResourceType { get; set; }

    public string? ResourceId { get; set; }

    public string? BeforeJson { get; set; }

    public string? AfterJson { get; set; }

    public string? Detail { get; set; }

    public string Outcome { get; set; } = string.Empty;

    public string? TraceId { get; set; }

    public DateTime AtUtc { get; set; }
}