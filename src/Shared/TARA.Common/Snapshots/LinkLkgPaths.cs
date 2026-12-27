namespace TARA.Common.Snapshots;

public static class LinkLkgPaths
{
    public const string LinkFileName = "links.json";
    public const int SnapshotSchemaVersion = 1;

    public static string GetLinksFilePath(string proxyAppFolderName = "TARA.Proxy.Host") =>
        Path.Combine(LkgPaths.GetLkgDirectory(proxyAppFolderName), LinkFileName);
}
