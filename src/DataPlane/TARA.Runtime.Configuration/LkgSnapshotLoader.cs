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

    public LkgLoadResult TryLoad(string proxyAppFolderName = "TARA.Proxy.Host") =>
        TryLoadAt(LkgPaths.GetLkgDirectory(proxyAppFolderName));

    public LkgLoadResult TryLoadAt(string lkgDirectory)
    {
        var manifestPath = Path.Combine(lkgDirectory, LkgPaths.ActiveManifestFileName);
        if (!File.Exists(manifestPath))
        {
            return LkgLoadResult.NotFound();
        }

        LkgManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<LkgManifest>(TARA.Common.IO.AtomicFile.ReadAllText(manifestPath), JsonOptions);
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

        if (!LkgPaths.IsAllowedSnapshotFileName(manifest.File, manifest.Version))
        {
            logger.LogWarning("LKG manifest at {Path} references an invalid snapshot filename.", manifestPath);
            return LkgLoadResult.Invalid("manifest-file");
        }

        var fullDirectory = Path.GetFullPath(lkgDirectory);
        var snapshotPath = Path.GetFullPath(Path.Combine(fullDirectory, manifest.File));
        if (!snapshotPath.StartsWith(fullDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return LkgLoadResult.Invalid("manifest-file");
        }

        if (!File.Exists(snapshotPath))
        {
            logger.LogWarning("LKG snapshot file missing: {Path}", snapshotPath);
            return LkgLoadResult.Invalid("snapshot-missing");
        }

        byte[] bytes;
        try
        {
            using (var stream = new FileStream(
                snapshotPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 16 * 1024,
                options: FileOptions.SequentialScan))
            {
                bytes = new byte[stream.Length];
                stream.ReadExactly(bytes);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to read LKG snapshot {Path}", snapshotPath);
            return LkgLoadResult.Invalid("snapshot-read");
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

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                !doc.RootElement.TryGetProperty("ReverseProxy", out var reverseProxy) ||
                reverseProxy.ValueKind != JsonValueKind.Object)
            {
                return LkgLoadResult.Invalid("reverse-proxy-root");
            }

            // ConfigurationVersion.Sha256 is the canonical hash of the ReverseProxy payload (not the
            // pretty-printed wrapper file bytes), so validate the parsed canonical payload against the manifest.
            var canonical = SnapshotIntegrity.CanonicalUtf8(reverseProxy);
            if (!SnapshotIntegrity.MatchesManifest(canonical, manifest.Sha256))
            {
                logger.LogWarning("LKG snapshot checksum mismatch for version {Version}", manifest.Version);
                return LkgLoadResult.Invalid("checksum");
            }

            return LkgLoadResult.Success(manifest.Version, reverseProxy.Clone());
        }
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