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
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(configuration["Tara:Link:Webhooks:SecretEncryptionKey"]);

    public string Protect(string plaintext)
    {
        var key = DeriveKey();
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
        return Convert.ToBase64String(combined);
    }

    public string Unprotect(string protectedValue)
    {
        var key = DeriveKey();
        var combined = Convert.FromBase64String(protectedValue);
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

    private byte[] DeriveKey()
    {
        var configured = configuration["Tara:Link:Webhooks:SecretEncryptionKey"];
        if (string.IsNullOrWhiteSpace(configured) || configured.Length < 24)
            throw new LinkPolicyException(["Tara:Link:Webhooks:SecretEncryptionKey must be configured (secret store, min 24 chars) to store webhook secrets."]);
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
