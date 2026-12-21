namespace TARA.Domain.Environments;

/// <summary>Logical deployment scope (MVP placeholder).</summary>
public sealed class EnvironmentAggregate
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; init; }
    public bool IsProduction { get; init; }
}