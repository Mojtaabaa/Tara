using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Contracts.Intelligence;
using TARA.Contracts.Release;
using TARA.Contracts.Routing;
using TARA.Intelligence;
using TARA.Persistence.Entities;
using TARA.Persistence.Release;
using TARA.Persistence.Stores;

namespace TARA.Persistence.Intelligence;

public sealed class IntelligenceAdminService(
    TaraDbContext db,
    IClusterStore clusters,
    ReleaseAdminService releases,
    ReleaseChangePublisher publisher,
    IAuditWriter audit)
{
    public async Task<IntelligenceSettingsDto> GetSettingsAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var entity = await GetOrCreateSettingsEntityAsync(environmentId, cancellationToken);
        return MapSettings(entity);
    }

    public async Task<IntelligenceSettingsDto> UpdateSettingsAsync(
        Guid environmentId,
        UpsertIntelligenceSettingsRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var entity = await GetOrCreateSettingsEntityAsync(environmentId, cancellationToken);
        if (request.AdaptiveEnabled is bool adaptive) entity.AdaptiveEnabled = adaptive;
        if (request.ShadowMode is bool shadow) entity.ShadowMode = shadow;
        if (request.KillSwitchActive is bool kill) entity.KillSwitchActive = kill;
        if (request.ResourceRoutingEnabled is bool resource) entity.ResourceRoutingEnabled = resource;
        if (request.MinWeight is int min) entity.MinWeight = Math.Clamp(min, 1, 100);
        if (request.MaxWeight is int max) entity.MaxWeight = Math.Clamp(max, entity.MinWeight, 100);
        if (request.CooldownSeconds is int cd) entity.CooldownSeconds = Math.Clamp(cd, 0, 3600);
        if (request.MetricStaleSeconds is int stale) entity.MetricStaleSeconds = Math.Clamp(stale, 5, 3600);
        if (request.AnomalyZScoreThreshold is double z) entity.AnomalyZScoreThreshold = Math.Clamp(z, 0.5, 10);
        await db.SaveChangesAsync(cancellationToken);
        return MapSettings(entity);
    }

    public async Task<IntelligenceRuntimeBundleDto> GetRuntimeBundleAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        var settings = await GetSettingsAsync(environmentId, cancellationToken);
        var overrides = await db.IntelligenceOverrides.AsNoTracking()
            .Where(o => o.EnvironmentId == environmentId)
            .OrderByDescending(o => o.CreatedUtc)
            .Take(50)
            .Select(o => new IntelligenceManualOverrideDto(
                o.Id, o.ClusterId, o.DestinationId, o.Weight, o.CreatedUtc, o.ExpiresUtc))
            .ToListAsync(cancellationToken);
        return new IntelligenceRuntimeBundleDto(settings, overrides);
    }

    public async Task<IReadOnlyList<IntelligenceManualOverrideDto>> ListOverridesAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        return await db.IntelligenceOverrides.AsNoTracking()
            .Where(o => o.EnvironmentId == environmentId)
            .OrderByDescending(o => o.CreatedUtc)
            .Select(o => new IntelligenceManualOverrideDto(
                o.Id, o.ClusterId, o.DestinationId, o.Weight, o.CreatedUtc, o.ExpiresUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<IntelligenceManualOverrideDto> UpsertOverrideAsync(
        Guid environmentId,
        UpsertManualOverrideRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var clusterId = request.ClusterId.Trim();
        var destinationId = request.DestinationId.Trim();
        var existing = await db.IntelligenceOverrides.FirstOrDefaultAsync(
            o => o.EnvironmentId == environmentId && o.ClusterId == clusterId && o.DestinationId == destinationId,
            cancellationToken);
        if (existing is null)
        {
            existing = new IntelligenceOverrideRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = environmentId,
                ClusterId = clusterId,
                DestinationId = destinationId,
                Weight = Math.Clamp(request.Weight, 1, 100),
                CreatedUtc = DateTime.UtcNow,
                ExpiresUtc = request.ExpiresUtc,
            };
            db.IntelligenceOverrides.Add(existing);
        }
        else
        {
            existing.Weight = Math.Clamp(request.Weight, 1, 100);
            existing.ExpiresUtc = request.ExpiresUtc;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new IntelligenceManualOverrideDto(
            existing.Id,
            existing.ClusterId,
            existing.DestinationId,
            existing.Weight,
            existing.CreatedUtc,
            existing.ExpiresUtc);
    }

    public async Task DeleteOverrideAsync(Guid environmentId, Guid overrideId, CancellationToken cancellationToken)
    {
        var entity = await db.IntelligenceOverrides.FirstOrDefaultAsync(
            o => o.Id == overrideId && o.EnvironmentId == environmentId,
            cancellationToken);
        if (entity is not null)
        {
            db.IntelligenceOverrides.Remove(entity);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public AnomalyReplayResultDto ReplayAnomalies(AnomalyReplayRequest request, double zThreshold) =>
        AnomalyDetectionEngine.Replay(request.Samples, zThreshold);

    public async Task<IReadOnlyList<CapacitySuggestionDto>> GetSuggestionsAsync(
        Guid environmentId,
        AnalyticsSummaryDto summary,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        _ = cancellationToken;
        return CapacitySuggestionEngine.BuildSuggestions(
            environmentId,
            summary.LatencyP95Ms,
            summary.RequestCount,
            summary.ServerErrorCount,
            summary.AvailabilityPercent);
    }

    public RcaResultDto AnalyzeRca(RcaRequestDto request) => RuleBasedRootCauseAnalyzer.Analyze(request);

    public async Task<RemedialActionDto> ProposeRemedialAsync(
        Guid environmentId,
        ProposeRemedialActionRequest request,
        string requestedBy,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var settings = await GetSettingsEntityAsync(environmentId, cancellationToken);
        if (settings?.KillSwitchActive == true)
        {
            throw new InvalidOperationException("Intelligence kill switch blocks new remedial actions.");
        }

        var entity = new RemedialActionRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = environmentId,
            ActionType = request.ActionType.Trim(),
            TargetId = request.TargetId.Trim(),
            PayloadJson = request.PayloadJson,
            Status = "PendingApproval",
            RequestedBy = requestedBy.Trim(),
            CreatedUtc = DateTime.UtcNow,
        };
        db.RemedialActions.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return MapRemedial(entity);
    }

    public async Task<RemedialActionDto> ApproveRemedialAsync(
        Guid environmentId,
        Guid actionId,
        string approvedBy,
        CancellationToken cancellationToken)
    {
        var entity = await db.RemedialActions.FirstOrDefaultAsync(
            a => a.Id == actionId && a.EnvironmentId == environmentId,
            cancellationToken) ?? throw new KeyNotFoundException("Remedial action not found.");
        if (!string.Equals(entity.Status, "PendingApproval", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Action status is {entity.Status}.");
        }

        entity.Status = "Approved";
        entity.ApprovedBy = approvedBy.Trim();
        await db.SaveChangesAsync(cancellationToken);
        return MapRemedial(entity);
    }

    public async Task<RemedialActionDto> ExecuteRemedialAsync(
        Guid environmentId,
        Guid actionId,
        string actor,
        CancellationToken cancellationToken)
    {
        var entity = await db.RemedialActions.FirstOrDefaultAsync(
            a => a.Id == actionId && a.EnvironmentId == environmentId,
            cancellationToken) ?? throw new KeyNotFoundException("Remedial action not found.");
        if (!string.Equals(entity.Status, "Approved", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Only approved actions can be executed.");
        }

        var settings = await GetSettingsEntityAsync(environmentId, cancellationToken);
        if (settings?.KillSwitchActive == true)
        {
            throw new InvalidOperationException("Kill switch blocks execution.");
        }

        var republish = false;
        switch (entity.ActionType.ToUpperInvariant())
        {
            case "ROLLBACK_CANARY":
                await releases.RollbackAsync(environmentId, entity.TargetId, cancellationToken);
                republish = true;
                break;
            case "KILL_SWITCH_ON":
                if (settings is not null) settings.KillSwitchActive = true;
                break;
            case "DRAIN_DESTINATION":
                await DrainDestinationAsync(environmentId, entity.TargetId, cancellationToken);
                republish = true;
                break;
            default:
                throw new InvalidOperationException($"Unsupported remedial action '{entity.ActionType}'.");
        }

        if (republish)
        {
            await publisher.RepublishForRemedialAsync(environmentId, cancellationToken);
        }

        entity.Status = "Executed";
        entity.ExecutedUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await audit.AppendAsync(
            actor,
            "Intelligence.Remedial.Execute",
            entity.Id.ToString(),
            entity.ActionType,
            traceId: null,
            cancellationToken);
        return MapRemedial(entity);
    }

    public async Task<IReadOnlyList<RemedialActionDto>> ListRemedialAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        var rows = await db.RemedialActions.AsNoTracking()
            .Where(a => a.EnvironmentId == environmentId)
            .OrderByDescending(a => a.CreatedUtc)
            .Take(30)
            .ToListAsync(cancellationToken);
        return rows.Select(MapRemedial).ToList();
    }

    private async Task DrainDestinationAsync(Guid environmentId, string targetId, CancellationToken cancellationToken)
    {
        var parts = targetId.Split('/', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2)
        {
            throw new ArgumentException("TargetId must be clusterId/destinationId.");
        }

        var cluster = await clusters.GetClusterAsync(environmentId, parts[0], cancellationToken)
            ?? throw new KeyNotFoundException("Cluster not found.");
        var destination = cluster.Destinations.FirstOrDefault(d =>
            string.Equals(d.Id, parts[1], StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException("Destination not found.");

        var updatedDestination = destination with { Draining = true };
        var updatedDestinations = cluster.Destinations
            .Select(d => string.Equals(d.Id, destination.Id, StringComparison.OrdinalIgnoreCase) ? updatedDestination : d)
            .ToList();
        await clusters.UpdateClusterAsync(
            environmentId,
            cluster.Id,
            new UpdateClusterRequest(cluster.Policy, updatedDestinations, cluster.SessionAffinityEnabled),
            cancellationToken);
    }

    private async Task<IntelligenceSettingsRecord> GetOrCreateSettingsEntityAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        var entity = await db.IntelligenceSettings.FirstOrDefaultAsync(
            s => s.EnvironmentId == environmentId,
            cancellationToken);
        if (entity is not null)
        {
            return entity;
        }

        entity = new IntelligenceSettingsRecord { EnvironmentId = environmentId, ShadowMode = true };
        db.IntelligenceSettings.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return entity;
    }

    private async Task<IntelligenceSettingsRecord?> GetSettingsEntityAsync(
        Guid environmentId,
        CancellationToken cancellationToken) =>
        await db.IntelligenceSettings.FirstOrDefaultAsync(s => s.EnvironmentId == environmentId, cancellationToken);

    private static IntelligenceSettingsDto MapSettings(IntelligenceSettingsRecord entity) =>
        new(
            entity.EnvironmentId,
            entity.AdaptiveEnabled,
            entity.ShadowMode,
            entity.KillSwitchActive,
            entity.ResourceRoutingEnabled,
            entity.MinWeight,
            entity.MaxWeight,
            entity.CooldownSeconds,
            entity.MetricStaleSeconds,
            entity.AnomalyZScoreThreshold);

    private static RemedialActionDto MapRemedial(RemedialActionRecord entity) =>
        new(entity.Id, entity.EnvironmentId, entity.ActionType, entity.TargetId, entity.Status, entity.CreatedUtc, entity.ExecutedUtc);

    private async Task EnsureEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (!await db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }
    }
}