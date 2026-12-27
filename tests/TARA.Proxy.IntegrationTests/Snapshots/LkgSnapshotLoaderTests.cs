using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using TARA.Common.Snapshots;
using TARA.Runtime.Configuration;

namespace TARA.Tests.ProxyIntegration.Snapshots;

public sealed class LkgSnapshotLoaderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"tara-lkg-{Guid.NewGuid():N}");

    public LkgSnapshotLoaderTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best-effort */ }
    }

    private static string CanonicalSha(string reverseProxyJson)
    {
        using var doc = JsonDocument.Parse(reverseProxyJson);
        return Convert.ToHexString(SHA256.HashData(SnapshotIntegrity.CanonicalUtf8(doc.RootElement))).ToLowerInvariant();
    }

    private void WriteLkg(int version, string file, string reverseProxyJson, string? shaOverride = null)
    {
        var snapshot = new { ReverseProxy = JsonDocument.Parse(reverseProxyJson).RootElement.Clone() };
        File.WriteAllText(Path.Combine(_dir, file), JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
        var manifest = new
        {
            Version = version,
            Sha256 = shaOverride ?? CanonicalSha(reverseProxyJson),
            File = file,
        };
        File.WriteAllText(Path.Combine(_dir, LkgPaths.ActiveManifestFileName), JsonSerializer.Serialize(manifest));
    }

    [Fact]
    public void TryLoadAt_accepts_versioned_snapshot_with_canonical_reverse_proxy_checksum()
    {
        WriteLkg(7, LkgPaths.SnapshotFileNameFor(7), """{"Routes":{"r1":{}},"Clusters":{"c1":{"Destinations":{}}}}""");

        var result = new LkgSnapshotLoader(NullLogger<LkgSnapshotLoader>.Instance).TryLoadAt(_dir);

        Assert.True(result.IsSuccess, result.FailureReason);
        Assert.Equal(7, result.Version);
        Assert.True(result.ReverseProxy.TryGetProperty("Routes", out _));
    }

    [Fact]
    public void TryLoadAt_accepts_legacy_snapshot_filename_with_canonical_checksum()
    {
        WriteLkg(3, LkgPaths.SnapshotFileName, """{"Routes":{},"Clusters":{}}""");

        var result = new LkgSnapshotLoader(NullLogger<LkgSnapshotLoader>.Instance).TryLoadAt(_dir);

        Assert.True(result.IsSuccess, result.FailureReason);
        Assert.Equal(3, result.Version);
    }

    [Fact]
    public void TryLoadAt_rejects_tampered_reverse_proxy_payload()
    {
        var original = """{"Routes":{"r1":{}},"Clusters":{}}""";
        WriteLkg(4, LkgPaths.SnapshotFileNameFor(4), original);
        var snapshotPath = Path.Combine(_dir, LkgPaths.SnapshotFileNameFor(4));
        File.WriteAllText(snapshotPath, File.ReadAllText(snapshotPath).Replace("r1", "tampered"));

        var result = new LkgSnapshotLoader(NullLogger<LkgSnapshotLoader>.Instance).TryLoadAt(_dir);

        Assert.False(result.IsSuccess);
        Assert.Equal("checksum", result.FailureReason);
    }

    [Fact]
    public void TryLoadAt_rejects_manifest_path_traversal_and_version_mismatch()
    {
        WriteLkg(1, LkgPaths.SnapshotFileNameFor(1), """{"Routes":{},"Clusters":{}}""");
        var manifestPath = Path.Combine(_dir, LkgPaths.ActiveManifestFileName);

        File.WriteAllText(manifestPath, JsonSerializer.Serialize(new
        {
            Version = 1,
            Sha256 = CanonicalSha("""{"Routes":{},"Clusters":{}}"""),
            File = "../snapshot.v1.json",
        }));
        var traversal = new LkgSnapshotLoader(NullLogger<LkgSnapshotLoader>.Instance).TryLoadAt(_dir);
        Assert.Equal("manifest-file", traversal.FailureReason);

        File.WriteAllText(manifestPath, JsonSerializer.Serialize(new
        {
            Version = 2,
            Sha256 = CanonicalSha("""{"Routes":{},"Clusters":{}}"""),
            File = LkgPaths.SnapshotFileNameFor(1),
        }));
        var mismatch = new LkgSnapshotLoader(NullLogger<LkgSnapshotLoader>.Instance).TryLoadAt(_dir);
        Assert.Equal("manifest-file", mismatch.FailureReason);
    }

    [Fact]
    public void TryLoadAt_rejects_invalid_json_snapshot()
    {
        File.WriteAllText(Path.Combine(_dir, LkgPaths.SnapshotFileNameFor(5)), "{not-json");
        File.WriteAllText(Path.Combine(_dir, LkgPaths.ActiveManifestFileName), JsonSerializer.Serialize(new
        {
            Version = 5,
            Sha256 = new string('a', 64),
            File = LkgPaths.SnapshotFileNameFor(5),
        }));

        var result = new LkgSnapshotLoader(NullLogger<LkgSnapshotLoader>.Instance).TryLoadAt(_dir);

        Assert.Equal("snapshot-json", result.FailureReason);
    }
}
