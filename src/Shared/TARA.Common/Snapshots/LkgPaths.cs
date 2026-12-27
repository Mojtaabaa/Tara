using TARA.Common.Sandbox;

namespace TARA.Common.Snapshots;

public static class LkgPaths
{
    public const string LkgFolderName = "lkg";
    public const string ActiveManifestFileName = "active.json";
    public const string SnapshotFileName = "snapshot.json";

    public static string GetLkgDirectory(string proxyAppFolderName = "TARA.Proxy.Host") =>
        Path.Combine(SandboxPathResolver.GetAppConfigurationDirectory(proxyAppFolderName), LkgFolderName);

    public static string DefaultSnapshotPath(string proxyAppFolderName = "TARA.Proxy.Host") =>
        Path.Combine(GetLkgDirectory(proxyAppFolderName), SnapshotFileName);

    /// <summary>
    /// Immutable per-version snapshot filename. Publishing a new version never overwrites the
    /// previous version's file, so a crash before the manifest swap leaves the last known good snapshot intact.
    /// </summary>
    public static string SnapshotFileNameFor(int version)
    {
        if (version < 1)
            throw new ArgumentOutOfRangeException(nameof(version), "Snapshot version must be positive.");
        return $"snapshot.v{version}.json";
    }

    public static string SnapshotPathFor(int version, string proxyAppFolderName = "TARA.Proxy.Host") =>
        Path.Combine(GetLkgDirectory(proxyAppFolderName), SnapshotFileNameFor(version));

    public static bool IsAllowedSnapshotFileName(string? fileName, int version) =>
        string.Equals(fileName, SnapshotFileName, StringComparison.Ordinal) ||
        string.Equals(fileName, SnapshotFileNameFor(version), StringComparison.Ordinal);

    public static string ActiveManifestPath(string proxyAppFolderName = "TARA.Proxy.Host") =>
        Path.Combine(GetLkgDirectory(proxyAppFolderName), ActiveManifestFileName);
}