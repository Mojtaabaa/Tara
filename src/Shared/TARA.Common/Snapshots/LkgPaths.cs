using TARA.Common.Sandbox;

namespace TARA.Common.Snapshots;

public static class LkgPaths
{
    public const string LkgFolderName = "lkg";
    public const string ActiveManifestFileName = "active.json";
    public const string SnapshotFileName = "snapshot.json";

    public static string GetLkgDirectory(string proxyAppFolderName = "TARA.Proxy.Host") =>
        Path.Combine(SandboxPathResolver.GetAppConfigurationDirectory(proxyAppFolderName), LkgFolderName);

    public static string ActiveManifestPath(string proxyAppFolderName = "TARA.Proxy.Host") =>
        Path.Combine(GetLkgDirectory(proxyAppFolderName), ActiveManifestFileName);

    public static string DefaultSnapshotPath(string proxyAppFolderName = "TARA.Proxy.Host") =>
        Path.Combine(GetLkgDirectory(proxyAppFolderName), SnapshotFileName);
}