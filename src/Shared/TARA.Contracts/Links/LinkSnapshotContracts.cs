using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TARA.Contracts.Links;

public sealed record LinkResolverDocument(
    Guid EnvironmentId,
    IReadOnlyList<LinkResolverDomain> Domains,
    IReadOnlyList<LinkResolverLink> Links,
    LinkResolverSettings Settings);

public sealed record LinkResolverDomain(
    Guid Id,
    string Host,
    Guid TenantId,
    bool Enabled,
    bool Verified,
    int ExpiredStatusCode,
    int RateLimitPerMinute,
    int DefaultRedirectStatus);

public sealed record LinkResolverLink(
    Guid Id,
    Guid DomainId,
    Guid TenantId,
    string Slug,
    string DestinationUrl,
    int RedirectType,
    bool IsEnabled,
    bool IsPermanent,
    DateTime? ValidFromUtc,
    DateTime? ValidUntilUtc,
    LinkResolverQueryPolicy QueryPolicy,
    Guid? CategoryId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool HasPassword = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] long PasswordUpdatedTicks = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int UsageLimit = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int UsedCount = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] LinkResolverAccessPolicy? AccessPolicy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int RateLimitPerMinute = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RateLimitDistributed = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RateLimitFailOpen = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<LinkResolverDestination>? Destinations = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] LinkResolverRoutingPolicy? RoutingPolicy = null);

public sealed record LinkResolverAccessPolicy(
    IReadOnlyList<string>? AllowedCidrs = null,
    IReadOnlyList<string>? DeniedCidrs = null,
    IReadOnlyList<string>? AllowedCountries = null,
    IReadOnlyList<string>? DeniedCountries = null,
    IReadOnlyList<string>? AllowedDevices = null,
    IReadOnlyList<string>? DeniedDevices = null,
    IReadOnlyList<string>? AllowedBrowsers = null,
    IReadOnlyList<string>? DeniedBrowsers = null,
    IReadOnlyList<string>? AllowedOperatingSystems = null,
    IReadOnlyList<string>? DeniedOperatingSystems = null,
    bool BlockBots = false);

public sealed record LinkResolverQueryPolicy(
    string Mode,
    IReadOnlyList<string> AllowedParams,
    IReadOnlyDictionary<string, string> FixedParams,
    LinkUtmDto? Utm);

public sealed record LinkResolverSettings(
    IReadOnlyList<string> ReservedSlugs,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string>? AllowedHeaders = null);

public sealed record LinkSnapshotEnvelope(
    int Version,
    int SchemaVersion,
    string Sha256,
    DateTime GeneratedUtc,
    LinkResolverDocument Resolver);

public static class LinkSnapshotSerializer
{
    public const int CurrentSchemaVersion = 1;

    public static readonly JsonSerializerOptions CanonicalOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        WriteIndented = false,
    };

    public static readonly JsonSerializerOptions FileOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    public static string ComputePayloadHash(LinkResolverDocument document)
    {
        var canonical = JsonSerializer.Serialize(document, CanonicalOptions);
        var bytes = Encoding.UTF8.GetBytes(canonical);
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    public static LinkSnapshotEnvelope CreateEnvelope(
        int version,
        int schemaVersion,
        LinkResolverDocument document,
        DateTime generatedUtc)
    {
        var hash = ComputePayloadHash(document);
        return new LinkSnapshotEnvelope(version, schemaVersion, hash, generatedUtc, document);
    }

    public static string Serialize(LinkSnapshotEnvelope envelope) =>
        JsonSerializer.Serialize(envelope, FileOptions);

    public static bool TryDeserializeAndVerify(
        string json,
        out LinkSnapshotEnvelope? envelope,
        out string? failureReason)
    {
        envelope = null;
        failureReason = null;
        try
        {
            var parsed = JsonSerializer.Deserialize<LinkSnapshotEnvelope>(json, FileOptions);
            if (parsed is null || parsed.Resolver is null)
            {
                failureReason = "snapshot-empty";
                return false;
            }

            if (parsed.Version < 1)
            {
                failureReason = "snapshot-version";
                return false;
            }

            if (parsed.SchemaVersion != CurrentSchemaVersion)
            {
                failureReason = "schema-version";
                return false;
            }

            var computed = ComputePayloadHash(parsed.Resolver);
            if (!string.Equals(computed, parsed.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                failureReason = "checksum";
                return false;
            }

            envelope = parsed;
            return true;
        }
        catch (JsonException)
        {
            failureReason = "snapshot-json";
            return false;
        }
        catch (Exception)
        {
            failureReason = "snapshot-invalid";
            return false;
        }
    }
}
