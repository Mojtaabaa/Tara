using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Application.Snapshots;
using TARA.Common.Snapshots;
using TARA.Contracts.Links;
using TARA.Contracts.Snapshots;
using TARA.Persistence.Entities;
using TARA.Persistence.Links;
using TARA.Persistence.Release;

namespace TARA.Persistence.Snapshots;

public sealed class SnapshotPublishService(
    IClusterStore clusterStore,
    EnvironmentRouteCatalog routeCatalog,
    TaraDbContext db,
    GatewaySnapshotCompiler gatewayCompiler,
    LinkSnapshotCompiler linkCompiler,
    IOutboxWriter outbox,
    ReleaseAdminService releases,
    ICacheInvalidationPublisher? cacheInvalidation = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<PublishedSnapshot> PublishDevelopmentSnapshotAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default)
    {
        if (!await clusterStore.EnvironmentExistsAsync(environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }

        var dbClusters = await clusterStore.ListClustersAsync(environmentId, cancellationToken);
        var clusters = dbClusters.Count > 0
            ? dbClusters
            : SandboxRouteTemplateProvider.LoadDevelopmentClustersFallback();

        if (clusters.Count == 0)
        {
            throw new SnapshotValidationException(["No clusters available to publish."]);
        }

        var routes = await routeCatalog.GetRoutesAsync(environmentId, cancellationToken);
        var releasePolicies = await releases.ListForCompileAsync(environmentId, cancellationToken);
        clusters = CanaryClusterMerger.Apply(clusters, routes, releasePolicies);
        var reverseProxy = YarpSnapshotCompiler.CompileReverseProxy(routes, clusters);
        var linkDocument = await linkCompiler.CompileDocumentAsync(environmentId, cancellationToken);
        var reverseProxyElement = JsonSerializer.SerializeToElement(reverseProxy);
        var canonical = SnapshotIntegrity.CanonicalUtf8(reverseProxyElement);
        var sha256 = SnapshotIntegrity.ComputeSha256Hex(canonical);

        var nextVersion = await PersistActiveVersionAsync(
            environmentId,
            reverseProxy,
            sha256,
            linkDocument,
            cancellationToken);
        await InvalidateHealthAsync(environmentId, cancellationToken);

        await LkgSnapshotWriter.WriteAsync(nextVersion, reverseProxyElement, sha256, cancellationToken);
        await LinkSnapshotCompiler.WriteAsync(
            LinkSnapshotCompiler.CreateEnvelope(environmentId, nextVersion, linkDocument),
            cancellationToken);
        var gateway = await gatewayCompiler.CompileAsync(environmentId, cancellationToken);
        await GatewayLkgWriter.WriteAsync(gateway, cancellationToken);
        await outbox.EnqueueAsync(
            "Configuration.Published",
            JsonSerializer.Serialize(new { environmentId, version = nextVersion, sha256 }),
            cancellationToken);

        return new PublishedSnapshot(nextVersion, sha256, LkgPaths.GetLkgDirectory());
    }

    public async Task<PublishedSnapshot> ActivatePublishedVersionAsync(
        Guid environmentId,
        int versionNumber,
        CancellationToken cancellationToken = default)
    {
        var version = await db.ConfigurationVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.EnvironmentId == environmentId && v.VersionNumber == versionNumber,
                cancellationToken)
            ?? throw new KeyNotFoundException(
                $"Configuration version {versionNumber} was not found for environment '{environmentId}'.");

        var reverseProxyElement = ExtractReverseProxyElement(version.PayloadJson);
        var linkDocument = ExtractLinkDocument(version.PayloadJson, environmentId);

        await PersistActivatedVersionAsync(environmentId, version.VersionNumber, version.Sha256, cancellationToken);
        await InvalidateHealthAsync(environmentId, cancellationToken);

        await LkgSnapshotWriter.WriteAsync(
            version.VersionNumber,
            reverseProxyElement,
            version.Sha256,
            cancellationToken);
        await LinkSnapshotCompiler.WriteAsync(
            LinkSnapshotCompiler.CreateEnvelope(environmentId, version.VersionNumber, linkDocument),
            cancellationToken);
        var gateway = await gatewayCompiler.CompileAsync(environmentId, cancellationToken);
        await GatewayLkgWriter.WriteAsync(gateway, cancellationToken);
        await outbox.EnqueueAsync(
            "Configuration.Activated",
            JsonSerializer.Serialize(new { environmentId, version = version.VersionNumber, sha256 = version.Sha256 }),
            cancellationToken);

        return new PublishedSnapshot(version.VersionNumber, version.Sha256, LkgPaths.GetLkgDirectory());
    }

    private async Task<int> PersistActiveVersionAsync(
        Guid environmentId,
        JsonObject reverseProxy,
        string sha256,
        LinkResolverDocument linkDocument,
        CancellationToken cancellationToken)
    {
        async Task<int> PersistCoreAsync()
        {
            var nextVersion = await db.ConfigurationVersions
                .Where(v => v.EnvironmentId == environmentId)
                .Select(v => (int?)v.VersionNumber)
                .MaxAsync(cancellationToken) ?? 0;
            nextVersion += 1;

            var payload = new JsonObject
            {
                ["ReverseProxy"] = reverseProxy.DeepClone(),
                ["Links"] = JsonSerializer.SerializeToNode(linkDocument, LinkSnapshotSerializer.CanonicalOptions),
            };
            db.ConfigurationVersions.Add(new ConfigurationVersionRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = environmentId,
                VersionNumber = nextVersion,
                Sha256 = sha256,
                PayloadJson = payload.ToJsonString(),
                CreatedUtc = DateTime.UtcNow,
            });

            var state = await db.EnvironmentStates.FindAsync([environmentId], cancellationToken);
            if (state is null)
            {
                db.EnvironmentStates.Add(new EnvironmentStateRecord
                {
                    EnvironmentId = environmentId,
                    ActiveVersionNumber = nextVersion,
                    ActiveSha256 = sha256,
                });
            }
            else
            {
                state.ActiveVersionNumber = nextVersion;
                state.ActiveSha256 = sha256;
            }

            await db.SaveChangesAsync(cancellationToken);
            return nextVersion;
        }

        if (db.Database.IsRelational())
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var version = await PersistCoreAsync();
            await transaction.CommitAsync(cancellationToken);
            return version;
        }

        return await PersistCoreAsync();
    }

    private async Task PersistActivatedVersionAsync(
        Guid environmentId,
        int versionNumber,
        string sha256,
        CancellationToken cancellationToken)
    {
        async Task PersistCoreAsync()
        {
            var state = await db.EnvironmentStates.FindAsync([environmentId], cancellationToken)
                ?? throw new KeyNotFoundException($"Environment '{environmentId}' has no active state.");

            state.ActiveVersionNumber = versionNumber;
            state.ActiveSha256 = sha256;
            await db.SaveChangesAsync(cancellationToken);
        }

        if (db.Database.IsRelational())
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await PersistCoreAsync();
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        await PersistCoreAsync();
    }

    private Task InvalidateHealthAsync(Guid environmentId, CancellationToken cancellationToken) =>
        cacheInvalidation is null
            ? Task.CompletedTask
            : cacheInvalidation.PublishAsync(
                new CacheInvalidationMessage
                {
                    Aggregate = "Configuration",
                    EntityId = environmentId.ToString("N"),
                    Tags = [CacheTags.EnvironmentHealth(environmentId)],
                },
                cancellationToken);

    private static JsonElement ExtractReverseProxyElement(string payloadJson)
    {
        using var doc = JsonDocument.Parse(payloadJson);
        if (!doc.RootElement.TryGetProperty("ReverseProxy", out var reverseProxy))
        {
            throw new SnapshotValidationException(["Stored payload is missing ReverseProxy."]);
        }

        return reverseProxy.Clone();
    }

    private static LinkResolverDocument ExtractLinkDocument(string payloadJson, Guid environmentId)
    {
        using var doc = JsonDocument.Parse(payloadJson);
        if (!doc.RootElement.TryGetProperty("Links", out var links) || links.ValueKind != JsonValueKind.Object)
            return LinkSnapshotCompiler.EmptyDocument(environmentId);

        var document = links.Deserialize<LinkResolverDocument>(JsonOptions);
        return document ?? LinkSnapshotCompiler.EmptyDocument(environmentId);
    }
}
