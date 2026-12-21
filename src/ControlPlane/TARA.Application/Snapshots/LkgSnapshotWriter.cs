using System.Text.Json;
using System.Text.Json.Nodes;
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
        var directory = LkgPaths.GetLkgDirectory(proxyAppFolderName);
        Directory.CreateDirectory(directory);

        var payload = new JsonObject { ["ReverseProxy"] = JsonNode.Parse(reverseProxyElement.GetRawText()) };
        var snapshotPath = Path.Combine(directory, LkgPaths.SnapshotFileName);
        var tempSnapshot = snapshotPath + ".tmp";

        await File.WriteAllTextAsync(
            tempSnapshot,
            payload.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
            cancellationToken);
        File.Move(tempSnapshot, snapshotPath, overwrite: true);

        var manifest = new LkgManifest
        {
            Version = version,
            Sha256 = sha256,
            File = LkgPaths.SnapshotFileName,
        };

        var manifestPath = LkgPaths.ActiveManifestPath(proxyAppFolderName);
        var tempManifest = manifestPath + ".tmp";
        await File.WriteAllTextAsync(
            tempManifest,
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }),
            cancellationToken);
        File.Move(tempManifest, manifestPath, overwrite: true);
    }
}