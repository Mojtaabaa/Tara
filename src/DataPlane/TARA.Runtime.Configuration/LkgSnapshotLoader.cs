using System.Text.Json;
using Microsoft.Extensions.Logging;
using TARA.Common.Snapshots;

namespace TARA.Runtime.Configuration;

public sealed class LkgSnapshotLoader(ILogger<LkgSnapshotLoader> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public LkgLoadResult TryLoad(string proxyAppFolderName = "TARA.Proxy.Host")
    {
        var manifestPath = LkgPaths.ActiveManifestPath(proxyAppFolderName);
        if (!File.Exists(manifestPath))
        {
            return LkgLoadResult.NotFound();
        }

        LkgManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<LkgManifest>(File.ReadAllText(manifestPath), JsonOptions);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "LKG manifest at {Path} is invalid.", manifestPath);
            return LkgLoadResult.Invalid("manifest-parse");
        }

        if (manifest is null || manifest.Version < 1 || string.IsNullOrWhiteSpace(manifest.Sha256))
        {
            return LkgLoadResult.Invalid("manifest-content");
        }

        var snapshotPath = Path.Combine(LkgPaths.GetLkgDirectory(proxyAppFolderName), manifest.File);
        if (!File.Exists(snapshotPath))
        {
            logger.LogWarning("LKG snapshot file missing: {Path}", snapshotPath);
            return LkgLoadResult.Invalid("snapshot-missing");
        }

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(snapshotPath);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to read LKG snapshot {Path}", snapshotPath);
            return LkgLoadResult.Invalid("snapshot-read");
        }

        if (!SnapshotIntegrity.MatchesManifest(bytes, manifest.Sha256))
        {
            logger.LogWarning("LKG snapshot checksum mismatch for version {Version}", manifest.Version);
            return LkgLoadResult.Invalid("checksum");
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(bytes);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "LKG snapshot JSON invalid for version {Version}", manifest.Version);
            return LkgLoadResult.Invalid("snapshot-json");
        }

        if (!doc.RootElement.TryGetProperty("ReverseProxy", out var reverseProxy))
        {
            return LkgLoadResult.Invalid("reverse-proxy-root");
        }

        return LkgLoadResult.Success(manifest.Version, reverseProxy.Clone());
    }
}

public sealed record LkgLoadResult(
    bool IsSuccess,
    int Version,
    JsonElement ReverseProxy,
    string? FailureReason)
{
    public static LkgLoadResult NotFound() => new(false, 0, default, null);

    public static LkgLoadResult Invalid(string reason) => new(false, 0, default, reason);

    public static LkgLoadResult Success(int version, JsonElement reverseProxy) =>
        new(true, version, reverseProxy, null);
}