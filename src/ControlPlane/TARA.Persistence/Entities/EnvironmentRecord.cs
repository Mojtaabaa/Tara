namespace TARA.Persistence.Entities;

public sealed class EnvironmentRecord
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public bool IsProduction { get; set; }
    public ICollection<ClusterRecord> Clusters { get; set; } = [];
    public ICollection<RouteRecord> Routes { get; set; } = [];
}