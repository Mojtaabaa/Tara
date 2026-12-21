namespace TARA.Common.Snapshots;

public sealed class LkgManifest
{
    public required int Version { get; init; }

    public required string Sha256 { get; init; }

    public required string File { get; init; }
}