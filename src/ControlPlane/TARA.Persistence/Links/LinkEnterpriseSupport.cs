using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using TARA.Application.Abstractions;
using TARA.Contracts.Links;

namespace TARA.Persistence.Links;

public sealed class LinkSecretProtector(IConfiguration configuration)
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const string VersionPrefix = "v2|";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(configuration["Tara:Link:Webhooks:SecretEncryptionKey"]);

    public string Protect(string plaintext)
    {
        var (keyId, keyMaterial) = CurrentKey();
        var key = DeriveKey(keyMaterial, "Tara:Link:Webhooks:SecretEncryptionKey");
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plain, cipher, tag);
        var combined = new byte[NonceSize + TagSize + cipher.Length];
        nonce.CopyTo(combined, 0);
        tag.CopyTo(combined, NonceSize);
        cipher.CopyTo(combined, NonceSize + TagSize);
        // v2 format carries key id so a shared key ring can decrypt after key rotation without breaking existing rows.
        return $"{VersionPrefix}{keyId}|{Convert.ToBase64String(combined)}";
    }

    public string Unprotect(string protectedValue)
    {
        if (string.IsNullOrWhiteSpace(protectedValue))
            throw new CryptographicException("Protected secret is empty.");
        if (protectedValue.StartsWith(VersionPrefix, StringComparison.Ordinal))
        {
            var parts = protectedValue.Split('|', 3);
            if (parts.Length != 3 || string.IsNullOrWhiteSpace(parts[1]))
                throw new CryptographicException("Protected secret is malformed.");
            var keyId = parts[1];
            var candidate = KeyRing().FirstOrDefault(k => string.Equals(k.Id, keyId, StringComparison.Ordinal));
            if (candidate.Key is null)
                throw new CryptographicException($"No encryption key is configured for key id '{keyId}'.");
            return DecryptWith(candidate.Key, parts[2]);
        }

        // Legacy L4 rows (pre key-id format): try current key, then previous keys in the shared key ring.
        foreach (var candidate in KeyRing())
        {
            try { return DecryptWith(candidate.Key, protectedValue); }
            catch (CryptographicException) { /* try next key in ring */ }
        }
        throw new CryptographicException("Protected secret could not be decrypted with the configured key ring.");
    }

    /// <summary>
    /// Re-encrypts a stored value with the current key (used during an explicit key-rotation maintenance procedure).
    /// </summary>
    public string Reencrypt(string protectedValue) => Protect(Unprotect(protectedValue));

    private static string DecryptWith(string keyMaterial, string base64)
    {
        var key = DeriveKey(keyMaterial, "Tara:Link:Webhooks:SecretEncryptionKey");
        var combined = Convert.FromBase64String(base64);
        if (combined.Length < NonceSize + TagSize + 1)
            throw new CryptographicException("Protected secret is malformed.");
        var nonce = combined.AsSpan(0, NonceSize);
        var tag = combined.AsSpan(NonceSize, TagSize);
        var cipher = combined.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }

    private (string Id, string Key) CurrentKey()
    {
        var configured = configuration["Tara:Link:Webhooks:SecretEncryptionKey"];
        if (string.IsNullOrWhiteSpace(configured))
            throw new LinkPolicyException(["Tara:Link:Webhooks:SecretEncryptionKey must be configured (secret store, min 24 chars) to store webhook secrets."]);
        var id = configuration["Tara:Link:Webhooks:SecretEncryptionKeyId"];
        return (string.IsNullOrWhiteSpace(id) ? "v1" : id.Trim(), configured);
    }

    private IReadOnlyList<(string Id, string Key)> KeyRing()
    {
        var ring = new List<(string Id, string Key)>();
        var (currentId, currentKey) = CurrentKey();
        ring.Add((currentId, currentKey));
        var previous = configuration["Tara:Link:Webhooks:SecretEncryptionPreviousKeys"];
        if (!string.IsNullOrWhiteSpace(previous))
        {
            foreach (var entry in previous.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var eq = entry.IndexOf('=');
                if (eq <= 0 || eq >= entry.Length - 1) continue;
                var id = entry[..eq].Trim();
                var key = entry[(eq + 1)..].Trim();
                if (id.Length > 0 && key.Length > 0 && ring.All(x => !string.Equals(x.Id, id, StringComparison.Ordinal)))
                    ring.Add((id, key));
            }
        }
        return ring;
    }

    private static byte[] DeriveKey(string configured, string settingName)
    {
        if (string.IsNullOrWhiteSpace(configured) || configured.Length < 24)
            throw new LinkPolicyException([$"{settingName} must be configured (secret store, min 24 chars) to store webhook secrets."]);
        return SHA256.HashData(Encoding.UTF8.GetBytes(configured));
    }
}

public sealed class LinkEventPublisher(IOutboxWriter outbox)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task PublishAsync(
        Guid environmentId,
        Guid? tenantId,
        string eventType,
        Guid? linkId,
        object? data,
        string? correlationId,
        string? subjectId,
        CancellationToken cancellationToken)
        => PublishWithIdAsync(Guid.NewGuid(), environmentId, tenantId, eventType, linkId, data, correlationId, subjectId, cancellationToken);

    public async Task PublishWithIdAsync(
        Guid eventId,
        Guid environmentId,
        Guid? tenantId,
        string eventType,
        Guid? linkId,
        object? data,
        string? correlationId,
        string? subjectId,
        CancellationToken cancellationToken)
    {
        var envelope = new LinkEventEnvelope(
            eventId,
            eventType,
            1,
            tenantId ?? Guid.Empty,
            environmentId,
            linkId,
            DateTime.UtcNow,
            correlationId,
            subjectId,
            data);
        await outbox.EnqueueAsync(eventType, JsonSerializer.Serialize(envelope, JsonOptions), cancellationToken);
    }

    public Task PublishAccessAsync(
        LinkAccessContext access,
        string eventType,
        Guid? tenantId,
        Guid? linkId,
        object? data,
        CancellationToken cancellationToken)
        => PublishAsync(access.EnvironmentId, tenantId, eventType, linkId, data, access.TraceId, linkId?.ToString("D") ?? access.Actor, cancellationToken);
}

public static class LinkEnterpriseJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static T Deserialize<T>(string? json, T fallback)
    {
        if (string.IsNullOrWhiteSpace(json)) return fallback;
        try { return System.Text.Json.JsonSerializer.Deserialize<T>(json, Options) ?? fallback; }
        catch (JsonException) { return fallback; }
    }

    public static string Serialize<T>(T value) => System.Text.Json.JsonSerializer.Serialize(value, Options);

    public static IReadOnlyList<string> ReadStringList(string? json) =>
        Deserialize<List<string>>(json, []);
}
