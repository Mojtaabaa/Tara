using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Application.Configuration;
using TARA.Contracts.Configuration;
using TARA.Contracts.Health;
using TARA.Contracts.Nodes;
using TARA.Common.Security;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;
using TARA.Persistence.Links;

namespace TARA.Persistence.Nodes;

public sealed class ProxyNodeSyncService(
    TaraDbContext db,
    ConfigurationPortabilityService configurationExport,
    ICacheInvalidationPublisher? cacheInvalidation = null)
{
    private static readonly TimeSpan OnlineWindow = TimeSpan.FromSeconds(90);

    public async Task<IReadOnlyList<NodeListItem>> ListAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (!await db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }

        var nodes = await db.ProxyNodes
            .AsNoTracking()
            .Where(n => n.EnvironmentId == environmentId && n.Enabled)
            .ToListAsync(cancellationToken);

        return nodes.Select(MapListItem).ToList();
    }

    public async Task<ProxyNodeDto> RegisterAsync(
        Guid environmentId,
        RegisterProxyNodeRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new ArgumentException("Node name is required.");
        }

        if (!await db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }

        var name = request.Name.Trim();
        if (await db.ProxyNodes.AnyAsync(
                n => n.EnvironmentId == environmentId && n.Name == name,
                cancellationToken))
        {
            throw new InvalidOperationException($"A node named '{name}' already exists in this environment.");
        }

        var node = new ProxyNodeRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = environmentId,
            Name = name,
        };

        db.ProxyNodes.Add(node);
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateHealthAsync(environmentId, cancellationToken);
        return MapDto(node);
    }

    public async Task<ProxyNodeDto> SetClientCertificateThumbprintAsync(
        Guid environmentId,
        Guid nodeId,
        UpdateProxyNodeClientCertificateRequest request,
        CancellationToken cancellationToken)
    {
        var node = await db.ProxyNodes.FirstOrDefaultAsync(
            n => n.Id == nodeId && n.EnvironmentId == environmentId && n.Enabled,
            cancellationToken)
            ?? throw new KeyNotFoundException($"Node '{nodeId}' was not found.");

        string? normalized = null;
        if (!string.IsNullOrWhiteSpace(request.Thumbprint))
        {
            if (!NodeMtlsCertificateRules.IsValidSha1Thumbprint(request.Thumbprint))
            {
                throw new ArgumentException("Thumbprint must be a 40-character SHA-1 hex string.");
            }

            normalized = NodeMtlsCertificateRules.NormalizeThumbprint(request.Thumbprint);
            var conflict = await db.ProxyNodes.AsNoTracking()
                .FirstOrDefaultAsync(
                    n => n.Id != nodeId &&
                         n.ClientCertificateThumbprint != null &&
                         n.ClientCertificateThumbprint == normalized,
                    cancellationToken);
            if (conflict is not null)
            {
                throw new InvalidOperationException(
                    $"Thumbprint is already assigned to node '{conflict.Name}' ({conflict.Id:D}).");
            }
        }

        node.ClientCertificateThumbprint = normalized;
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateHealthAsync(environmentId, cancellationToken);
        return MapDto(node);
    }

    public async Task<Guid?> ResolveNodeIdByClientCertificateThumbprintAsync(
        string thumbprint,
        CancellationToken cancellationToken)
    {
        var normalized = NodeMtlsCertificateRules.NormalizeThumbprint(thumbprint);
        if (!NodeMtlsCertificateRules.IsValidSha1Thumbprint(normalized))
        {
            return null;
        }

        var nodeId = await db.ProxyNodes.AsNoTracking()
            .Where(n => n.Enabled && n.ClientCertificateThumbprint == normalized)
            .Select(n => (Guid?)n.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return nodeId;
    }

    public async Task RecordHeartbeatAsync(
        Guid nodeId,
        NodeHeartbeatRequest request,
        CancellationToken cancellationToken)
    {
        var node = await db.ProxyNodes.FirstOrDefaultAsync(n => n.Id == nodeId && n.Enabled, cancellationToken)
            ?? throw new KeyNotFoundException($"Node '{nodeId}' was not found.");

        var now = DateTime.UtcNow;
        node.LastSeenUtc = now;
        node.ReportedAppliedVersion = request.AppliedVersion;
        node.ReportedState = NormalizeHeartbeatState(request.State);

        if (request.Destinations is { Count: > 0 } destinations)
        {
            foreach (var destination in destinations)
            {
                var clusterId = destination.ClusterId.Trim();
                var destinationId = destination.DestinationId.Trim();
                if (clusterId.Length == 0 || destinationId.Length == 0)
                {
                    continue;
                }

                var status = NormalizeProbeStatus(destination.Status);
                var row = await db.NodeDestinationHealthRecords.FirstOrDefaultAsync(
                    r => r.NodeId == nodeId && r.ClusterId == clusterId && r.DestinationId == destinationId,
                    cancellationToken);
                if (row is null)
                {
                    db.NodeDestinationHealthRecords.Add(new NodeDestinationHealthRecord
                    {
                        NodeId = nodeId,
                        ClusterId = clusterId,
                        DestinationId = destinationId,
                        Status = status,
                        ObservedUtc = now,
                    });
                }
                else
                {
                    row.Status = status;
                    row.ObservedUtc = now;
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await InvalidateHealthAsync(node.EnvironmentId, cancellationToken);
    }

    public async Task<NodeSnapshotPullResult> PullSnapshotAsync(
        Guid nodeId,
        string? ifNoneMatch,
        CancellationToken cancellationToken)
    {
        var node = await db.ProxyNodes.AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == nodeId && n.Enabled, cancellationToken)
            ?? throw new KeyNotFoundException($"Node '{nodeId}' was not found.");

        var state = await db.EnvironmentStates.AsNoTracking()
            .FirstOrDefaultAsync(s => s.EnvironmentId == node.EnvironmentId, cancellationToken);

        if (state is null || state.ActiveVersionNumber <= 0)
        {
            throw new InvalidOperationException("No active configuration version is published for this environment.");
        }

        var version = await db.ConfigurationVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.EnvironmentId == node.EnvironmentId && v.VersionNumber == state.ActiveVersionNumber,
                cancellationToken)
            ?? throw new InvalidOperationException("Active configuration version metadata is missing.");

        // The ETag must change for every immutable snapshot version, including link-only publishes
        // where the reverse-proxy SHA may be unchanged. Otherwise Node Agents return 304 and keep stale links.
        var etag = FormatEtag(version.VersionNumber, version.Sha256);
        if (ETagMatches(ifNoneMatch, etag))
        {
            return NodeSnapshotPullResult.Unchanged(etag);
        }

        EnvironmentConfigurationExport draft = await configurationExport.ExportAsync(node.EnvironmentId, cancellationToken);
        using var payload = JsonDocument.Parse(version.PayloadJson);
        if (!payload.RootElement.TryGetProperty("ReverseProxy", out var reverseProxy))
        {
            throw new InvalidOperationException("Published payload does not contain ReverseProxy configuration.");
        }

        var config = new SnapshotDraftPayload(
            draft.SchemaVersion,
            draft.Routes,
            draft.Clusters);

        var linkDocument = LinkSnapshotCompiler.EmptyDocument(node.EnvironmentId);
        if (payload.RootElement.TryGetProperty("Links", out var linksElement) && linksElement.ValueKind == JsonValueKind.Object)
        {
            try
            {
                linkDocument = linksElement.Deserialize<LinkResolverDocument>(new JsonSerializerOptions(JsonSerializerDefaults.Web))
                               ?? linkDocument;
            }
            catch (JsonException)
            {
                linkDocument = LinkSnapshotCompiler.EmptyDocument(node.EnvironmentId);
            }
        }

        var linksEnvelope = LinkSnapshotCompiler.CreateEnvelope(node.EnvironmentId, version.VersionNumber, linkDocument);
        var linksSnapshotJson = LinkSnapshotSerializer.Serialize(linksEnvelope);

        return NodeSnapshotPullResult.Ok(
            version.VersionNumber,
            version.Sha256,
            etag,
            config,
            reverseProxy.Clone(),
            linksSnapshotJson);
    }

    public async Task AckVersionAsync(
        Guid nodeId,
        int versionNumber,
        NodeAckRequest request,
        CancellationToken cancellationToken)
    {
        var node = await db.ProxyNodes.FirstOrDefaultAsync(n => n.Id == nodeId && n.Enabled, cancellationToken)
            ?? throw new KeyNotFoundException($"Node '{nodeId}' was not found.");

        if (!await db.ConfigurationVersions.AnyAsync(
                v => v.EnvironmentId == node.EnvironmentId && v.VersionNumber == versionNumber,
                cancellationToken))
        {
            throw new KeyNotFoundException($"Configuration version '{versionNumber}' was not found.");
        }

        var state = NormalizeAckState(request.State);
        var row = await db.NodeConfigurationStates.FindAsync([nodeId, versionNumber], cancellationToken);
        if (row is null)
        {
            db.NodeConfigurationStates.Add(new NodeConfigurationStateRecord
            {
                NodeId = nodeId,
                VersionNumber = versionNumber,
                State = state,
                AppliedUtc = state == NodeAckStates.Applied ? DateTime.UtcNow : null,
                ErrorCode = request.ErrorCode,
            });
        }
        else
        {
            row.State = state;
            row.ErrorCode = request.ErrorCode;
            row.AppliedUtc = state == NodeAckStates.Applied ? row.AppliedUtc ?? DateTime.UtcNow : row.AppliedUtc;
        }

        if (state == NodeAckStates.Applied)
        {
            node.ReportedAppliedVersion = versionNumber;
        }

        await db.SaveChangesAsync(cancellationToken);
        await InvalidateHealthAsync(node.EnvironmentId, cancellationToken);
    }

    private Task InvalidateHealthAsync(Guid environmentId, CancellationToken cancellationToken) =>
        cacheInvalidation is null
            ? Task.CompletedTask
            : cacheInvalidation.PublishAsync(
                new CacheInvalidationMessage
                {
                    Aggregate = "Node",
                    EntityId = environmentId.ToString("N"),
                    Tags = [CacheTags.EnvironmentHealth(environmentId)],
                },
                cancellationToken);

    public async Task<(string Name, Guid EnvironmentId)?> GetNodeIdentityAsync(
        Guid nodeId,
        CancellationToken cancellationToken)
    {
        var node = await db.ProxyNodes.AsNoTracking()
            .Where(n => n.Id == nodeId && n.Enabled)
            .Select(n => new { n.Name, n.EnvironmentId })
            .FirstOrDefaultAsync(cancellationToken);

        return node is null ? null : (node.Name, node.EnvironmentId);
    }

    private static NodeListItem MapListItem(ProxyNodeRecord node) =>
        new(
            node.Id,
            node.Name,
            node.ReportedAppliedVersion,
            node.LastSeenUtc,
            ResolvePresenceState(node),
            node.ClientCertificateThumbprint);

    private static ProxyNodeDto MapDto(ProxyNodeRecord node) =>
        new(
            node.Id,
            node.Name,
            node.ReportedAppliedVersion,
            node.LastSeenUtc,
            ResolvePresenceState(node));

    private static string ResolvePresenceState(ProxyNodeRecord node)
    {
        if (node.LastSeenUtc is null)
        {
            return NodePresenceStates.Offline;
        }

        var age = DateTime.UtcNow - node.LastSeenUtc.Value;
        if (age > OnlineWindow)
        {
            return NodePresenceStates.Offline;
        }

        return node.ReportedState is NodePresenceStates.Degraded or NodePresenceStates.Online
            ? node.ReportedState
            : NodePresenceStates.Online;
    }

    private static string NormalizeHeartbeatState(string state) =>
        state switch
        {
            NodePresenceStates.Online => NodePresenceStates.Online,
            NodePresenceStates.Degraded => NodePresenceStates.Degraded,
            _ => NodePresenceStates.Unknown,
        };

    private static string NormalizeAckState(string state) =>
        state switch
        {
            NodeAckStates.Applied => NodeAckStates.Applied,
            NodeAckStates.Failed => NodeAckStates.Failed,
            NodeAckStates.Superseded => NodeAckStates.Superseded,
            _ => NodeAckStates.Failed,
        };

    private static string NormalizeProbeStatus(string status) =>
        status switch
        {
            DestinationRuntimeStatuses.Healthy => DestinationRuntimeStatuses.Healthy,
            DestinationRuntimeStatuses.Unhealthy => DestinationRuntimeStatuses.Unhealthy,
            DestinationRuntimeStatuses.CircuitOpen => DestinationRuntimeStatuses.CircuitOpen,
            DestinationRuntimeStatuses.OutlierEjected => DestinationRuntimeStatuses.OutlierEjected,
            DestinationRuntimeStatuses.Unknown => DestinationRuntimeStatuses.Unknown,
            _ => DestinationRuntimeStatuses.Unknown,
        };

    private static string FormatEtag(int versionNumber, string sha256) => $"\"{versionNumber}-{sha256}\"";

    private static bool ETagMatches(string? ifNoneMatch, string etag)
    {
        if (string.IsNullOrWhiteSpace(ifNoneMatch))
        {
            return false;
        }

        var trimmed = ifNoneMatch.Trim();
        foreach (var part in trimmed.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var token = part;
            if (token.StartsWith("W/", StringComparison.Ordinal))
            {
                token = token[2..].Trim();
            }

            if (string.Equals(token, etag, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(token.Trim('"'), etag.Trim('"'), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}

public sealed record NodeListItem(
    Guid Id,
    string Name,
    int AppliedVersion,
    DateTime? LastSeenUtc,
    string State,
    string? ClientCertificateThumbprint);

public sealed record SnapshotDraftPayload(
    int SchemaVersion,
    object Routes,
    object Clusters);

public sealed record NodeSnapshotPullResult(
    bool IsNotModified,
    int Version,
    string Sha256,
    string ETag,
    SnapshotDraftPayload? Config,
    JsonElement ReverseProxy,
    string? LinksSnapshotJson = null)
{
    public static NodeSnapshotPullResult Unchanged(string etag) =>
        new(true, 0, string.Empty, etag, null, default);

    public static NodeSnapshotPullResult Ok(
        int version,
        string sha256,
        string etag,
        SnapshotDraftPayload config,
        JsonElement reverseProxy,
        string? linksSnapshotJson = null) =>
        new(false, version, sha256, etag, config, reverseProxy, linksSnapshotJson);
}