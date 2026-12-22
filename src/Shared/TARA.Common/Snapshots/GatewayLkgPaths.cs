namespace TARA.Common.Snapshots;

public static class GatewayLkgPaths
{
    public const string GatewayFileName = "gateway.json";

    public static string GetGatewayFilePath(string proxyAppFolderName = "TARA.Proxy.Host") =>
        Path.Combine(LkgPaths.GetLkgDirectory(proxyAppFolderName), GatewayFileName);
}