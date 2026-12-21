using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TARA.Common.Snapshots;

public static class SnapshotIntegrity
{
    private static readonly JsonSerializerOptions CanonicalOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
    };

    public static string ComputeSha256Hex(ReadOnlySpan<byte> utf8Payload)
    {
        var hash = SHA256.HashData(utf8Payload);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static byte[] CanonicalUtf8(JsonElement reverseProxyRoot)
    {
        var json = JsonSerializer.Serialize(reverseProxyRoot, CanonicalOptions);
        return Encoding.UTF8.GetBytes(json);
    }

    public static bool MatchesManifest(ReadOnlySpan<byte> utf8Payload, string expectedSha256Hex) =>
        string.Equals(ComputeSha256Hex(utf8Payload), expectedSha256Hex, StringComparison.OrdinalIgnoreCase);
}