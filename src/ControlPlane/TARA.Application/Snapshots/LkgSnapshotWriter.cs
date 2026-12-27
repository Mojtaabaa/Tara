using System.Text.Json;
using System.Text.Json.Nodes;
using TARA.Common.IO;
using TARA.Common.Snapshots;

namespace TARA.Application.Snapshots;

public static class LkgSnapshotWriter
{
    public static async Task WriteAsync(
        int version,
        JsonElement reverseProxyElement,
        string sha256,
        CancellationToken cancellationToken = default,
        string proxyAppFolderName = "TARA.Proxy.Host")
    {
        var payload = new JsonObject { ["ReverseProxy"] = JsonNode.Parse(reverseProxyElement.GetRawText()) };
        var snapshotPath = LkgPaths.SnapshotPathFor(version, proxyAppFolderName);
        await AtomicFile.WriteAllTextAsync(
            snapshotPath,
            payload.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
            cancellationToken);

        var manifest = new LkgManifest
        {
            Version = version,
            Sha256 = sha256,
            File = LkgPaths.SnapshotFileNameFor(version),
        };

        var manifestPath = LkgPaths.ActiveManifestPath(proxyAppFolderName);
        await AtomicFile.WriteAllTextAsync(
            manifestPath,
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }),
            cancellationToken);
    }
}