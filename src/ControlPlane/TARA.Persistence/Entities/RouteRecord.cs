namespace TARA.Persistence.Entities;

public sealed class RouteRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public required string RouteId { get; set; }
    public required string ClusterId { get; set; }
    public required string MatchPath { get; set; }
    public string? MatchHostsJson { get; set; }
    public int Order { get; set; }
    public string? TransformsJson { get; set; }
    public EnvironmentRecord Environment { get; set; } = null!;
}