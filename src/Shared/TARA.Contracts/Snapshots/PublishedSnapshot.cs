namespace TARA.Contracts.Snapshots;

public sealed record PublishedSnapshot(int Version, string Sha256, string LkgDirectory);