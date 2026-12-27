using TARA.Contracts.Links;

namespace TARA.UnitTests.Links;

public sealed class LinkSnapshotTests
{
    [Fact]
    public void Snapshot_roundtrip_verifies_checksum()
    {
        var envId = Guid.NewGuid();
        var domainId = Guid.NewGuid();
        var linkId = Guid.NewGuid();
        var document = new LinkResolverDocument(
            envId,
            [new LinkResolverDomain(domainId, "go.example.test", Guid.NewGuid(), true, true, 410, 600, 302)],
            [new LinkResolverLink(linkId, domainId, Guid.NewGuid(), "training", "https://dest.example.test/x", 302, true, false,
                null, null, new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null))],
            new LinkResolverSettings(["api", "health"]));
        var envelope = LinkSnapshotSerializer.CreateEnvelope(7, LinkSnapshotSerializer.CurrentSchemaVersion, document, DateTime.UtcNow);

        var json = LinkSnapshotSerializer.Serialize(envelope);
        Assert.True(LinkSnapshotSerializer.TryDeserializeAndVerify(json, out var parsed, out var reason), reason);
        Assert.NotNull(parsed);
        Assert.Equal(7, parsed!.Version);
        Assert.Equal(envId, parsed.Resolver.EnvironmentId);
        Assert.Equal("training", parsed.Resolver.Links[0].Slug);
    }

    [Fact]
    public void Snapshot_with_tampered_payload_is_rejected()
    {
        var envId = Guid.NewGuid();
        var domainId = Guid.NewGuid();
        var document = new LinkResolverDocument(
            envId,
            [new LinkResolverDomain(domainId, "go.example.test", Guid.NewGuid(), true, true, 410, 600, 302)],
            [],
            new LinkResolverSettings(["api"]));
        var envelope = LinkSnapshotSerializer.CreateEnvelope(1, LinkSnapshotSerializer.CurrentSchemaVersion, document, DateTime.UtcNow);
        var json = LinkSnapshotSerializer.Serialize(envelope).Replace("go.example.test", "evil.example.test");

        Assert.False(LinkSnapshotSerializer.TryDeserializeAndVerify(json, out _, out var reason));
        Assert.Equal("checksum", reason);
    }

    [Fact]
    public void Snapshot_rejects_unsupported_schema_version_and_invalid_json()
    {
        Assert.False(LinkSnapshotSerializer.TryDeserializeAndVerify("{not-json", out _, out var reason));
        Assert.Equal("snapshot-json", reason);

        var envId = Guid.NewGuid();
        var doc = new LinkResolverDocument(envId, [], [], new LinkResolverSettings([]));
        var envelope = new LinkSnapshotEnvelope(1, 999, LinkSnapshotSerializer.ComputePayloadHash(doc), DateTime.UtcNow, doc);
        var json = LinkSnapshotSerializer.Serialize(envelope);
        Assert.False(LinkSnapshotSerializer.TryDeserializeAndVerify(json, out _, out var schemaReason));
        Assert.Equal("schema-version", schemaReason);
    }
}
