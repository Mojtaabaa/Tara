namespace TARA.Application.Snapshots;

public sealed class SnapshotValidationException(IReadOnlyList<string> errors) : Exception(
    "Snapshot validation failed: " + string.Join("; ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}