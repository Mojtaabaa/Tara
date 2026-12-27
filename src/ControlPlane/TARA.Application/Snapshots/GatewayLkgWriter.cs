using System.Text.Json;
using System.Text.Json.Nodes;
using TARA.Common.IO;
using TARA.Common.Snapshots;

namespace TARA.Application.Snapshots;

public static class GatewayLkgWriter
{
    public static async Task WriteAsync(
        JsonObject gateway,
        CancellationToken cancellationToken = default,
        string proxyAppFolderName = "TARA.Proxy.Host")
    {
        var path = GatewayLkgPaths.GetGatewayFilePath(proxyAppFolderName);
        await AtomicFile.WriteAllTextAsync(
            path,
            gateway.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
            cancellationToken);
    }
}