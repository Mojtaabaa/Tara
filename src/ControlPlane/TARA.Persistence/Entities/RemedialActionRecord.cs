namespace TARA.Persistence.Entities;

public sealed class RemedialActionRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public required string ActionType { get; set; }
    public required string TargetId { get; set; }
    public string? PayloadJson { get; set; }
    public required string Status { get; set; }
    public required string RequestedBy { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? ExecutedUtc { get; set; }
}