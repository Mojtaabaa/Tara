using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed record LinkDestinationProbeResult(bool Success, int? LatencyMs, string? Error);

public sealed class LinkHealthService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkRoutingHistoryWriter history,
    IOutboxWriter outbox,
    LinkCacheService? cache = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly int[] DefaultExpectedCodes = [200];

    public async Task<IReadOnlyList<LinkHealthCheckPolicyDto>> ListPoliciesAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkHealthCheckPolicies.AsNoTracking().Where(p => p.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
            query = query.Where(p => p.TenantId == null || p.TenantId == access.TenantId);
        var rows = await query.OrderBy(p => p.Name).ToListAsync(cancellationToken);
        return rows.Select(MapPolicy).ToList();
    }

    public async Task<LinkHealthCheckPolicyDto> GetPolicyAsync(LinkAccessContext access, Guid policyId, CancellationToken cancellationToken)
    {
        var row = await db.LinkHealthCheckPolicies.AsNoTracking().FirstOrDefaultAsync(
            p => p.Id == policyId && p.EnvironmentId == access.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("Health check policy was not found.");
        if (access.IsTenantScoped && row.TenantId is not null && row.TenantId != access.TenantId)
            throw new LinkNotFoundException("Health check policy was not found.");
        return MapPolicy(row);
    }

    public async Task<LinkHealthCheckPolicyDto> CreatePolicyAsync(
        LinkAccessContext access, SaveLinkHealthCheckPolicyRequest request, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var tenantId = access.IsTenantScoped ? access.TenantId : request.TenantId;
        if (request.TenantId.HasValue && access.IsTenantScoped && request.TenantId != access.TenantId)
            throw new LinkForbiddenException("Cross-tenant health policy is not allowed.");
        if (tenantId.HasValue)
        {
            var exists = await db.Tenants.AsNoTracking().AnyAsync(t =>
                t.EnvironmentId == access.EnvironmentId && t.Id == tenantId.Value, cancellationToken);
            if (!exists) throw new LinkNotFoundException("Tenant was not found.");
        }
        var (errors, normalized) = await ValidatePolicyAsync(access, request, tenantId, cancellationToken);
        if (errors.Count > 0) throw new LinkValidationException(errors);
        var duplicate = await db.LinkHealthCheckPolicies.AnyAsync(p =>
            p.EnvironmentId == access.EnvironmentId && p.TenantId == tenantId &&
            p.Name == normalized!.Name, cancellationToken);
        if (duplicate) throw new LinkConflictException("A health check policy with this name already exists.", "health_policy_name_conflict");

        var now = DateTime.UtcNow;
        var row = new LinkHealthCheckPolicyRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            TenantId = tenantId,
            Name = normalized!.Name,
            Enabled = normalized.Enabled,
            Method = normalized.Method,
            HealthCheckPath = normalized.HealthCheckPath,
            TimeoutMs = normalized.TimeoutMs,
            IntervalSeconds = normalized.IntervalSeconds,
            ExpectedStatusCodesJson = JsonSerializer.Serialize(normalized.ExpectedStatusCodes, JsonOptions),
            FailureThreshold = normalized.FailureThreshold,
            RecoveryThreshold = normalized.RecoveryThreshold,
            CooldownSeconds = normalized.CooldownSeconds,
            MaxResponseSizeBytes = normalized.MaxResponseSizeBytes,
            AllowPrivateNetwork = normalized.AllowPrivateNetwork,
            AllowedPrivateHostsJson = JsonSerializer.Serialize(normalized.AllowedPrivateHosts, JsonOptions),
            DegradedLatencyMs = normalized.DegradedLatencyMs,
            FollowRedirects = normalized.FollowRedirects,
            MaxRedirects = normalized.MaxRedirects,
            CreatedUtc = now,
            CreatedBy = access.Actor,
            UpdatedUtc = now,
            UpdatedBy = access.Actor,
        };
        db.LinkHealthCheckPolicies.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await history.WriteAsync(access, null, "HealthPolicy", row.Id, "health_policy_created",
            $"Health policy '{row.Name}' created", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetPolicyAsync(access, row.Id, cancellationToken);
    }

    public async Task<LinkHealthCheckPolicyDto> UpdatePolicyAsync(
        LinkAccessContext access,
        Guid policyId,
        SaveLinkHealthCheckPolicyRequest request,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var row = await db.LinkHealthCheckPolicies.FirstOrDefaultAsync(
            p => p.Id == policyId && p.EnvironmentId == access.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("Health check policy was not found.");
        if (access.IsTenantScoped && row.TenantId is not null && row.TenantId != access.TenantId)
            throw new LinkNotFoundException("Health check policy was not found.");
        LinkEtag.EnsureIfMatch(ifMatch, CurrentPolicyEtag(row));
        var tenantId = row.TenantId;
        var (errors, normalized) = await ValidatePolicyAsync(access, request, tenantId, cancellationToken);
        if (errors.Count > 0) throw new LinkValidationException(errors);
        var duplicate = await db.LinkHealthCheckPolicies.AnyAsync(p =>
            p.EnvironmentId == access.EnvironmentId && p.TenantId == tenantId && p.Id != policyId &&
            p.Name == normalized!.Name, cancellationToken);
        if (duplicate) throw new LinkConflictException("A health check policy with this name already exists.", "health_policy_name_conflict");

        row.Name = normalized!.Name;
        row.Enabled = normalized.Enabled;
        row.Method = normalized.Method;
        row.HealthCheckPath = normalized.HealthCheckPath;
        row.TimeoutMs = normalized.TimeoutMs;
        row.IntervalSeconds = normalized.IntervalSeconds;
        row.ExpectedStatusCodesJson = JsonSerializer.Serialize(normalized.ExpectedStatusCodes, JsonOptions);
        row.FailureThreshold = normalized.FailureThreshold;
        row.RecoveryThreshold = normalized.RecoveryThreshold;
        row.CooldownSeconds = normalized.CooldownSeconds;
        row.MaxResponseSizeBytes = normalized.MaxResponseSizeBytes;
        row.AllowPrivateNetwork = normalized.AllowPrivateNetwork;
        row.AllowedPrivateHostsJson = JsonSerializer.Serialize(normalized.AllowedPrivateHosts, JsonOptions);
        row.DegradedLatencyMs = normalized.DegradedLatencyMs;
        row.FollowRedirects = normalized.FollowRedirects;
        row.MaxRedirects = normalized.MaxRedirects;
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The health policy was modified by another request.");
        }
        await history.WriteAsync(access, null, "HealthPolicy", row.Id, "health_policy_updated",
            $"Health policy '{row.Name}' updated", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateAsync(access.EnvironmentId, cancellationToken);
        return await GetPolicyAsync(access, policyId, cancellationToken);
    }

    public async Task DeletePolicyAsync(LinkAccessContext access, Guid policyId, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await db.LinkHealthCheckPolicies.FirstOrDefaultAsync(
            p => p.Id == policyId && p.EnvironmentId == access.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("Health check policy was not found.");
        if (access.IsTenantScoped && row.TenantId is not null && row.TenantId != access.TenantId)
            throw new LinkNotFoundException("Health check policy was not found.");
        LinkEtag.EnsureIfMatch(ifMatch, CurrentPolicyEtag(row));
        var inUse = await db.LinkDestinations.AsNoTracking().AnyAsync(d => d.HealthCheckPolicyId == policyId, cancellationToken);
        if (inUse)
            throw new LinkConflictException("Health policy is referenced by one or more destinations.", "health_policy_in_use");
        db.LinkHealthCheckPolicies.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        await history.WriteAsync(access, null, "HealthPolicy", policyId, "health_policy_deleted",
            $"Health policy '{row.Name}' deleted", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateAsync(access.EnvironmentId, cancellationToken);
    }

    public async Task<LinkDestinationHealthDto> GetDestinationHealthAsync(
        LinkAccessContext access, Guid linkId, Guid destinationId, CancellationToken cancellationToken)
    {
        var destination = await FindDestinationAsync(access, linkId, destinationId, cancellationToken);
        var state = await db.LinkDestinationHealthStates.AsNoTracking()
            .FirstOrDefaultAsync(h => h.DestinationId == destinationId, cancellationToken);
        return MapHealth(destination, state);
    }

    public async Task<IReadOnlyList<LinkDestinationHealthHistoryDto>> GetHealthHistoryAsync(
        LinkAccessContext access, Guid linkId, Guid destinationId, int limit, CancellationToken cancellationToken)
    {
        await FindDestinationAsync(access, linkId, destinationId, cancellationToken);
        var rows = await db.LinkDestinationHealthHistory.AsNoTracking()
            .Where(h => h.DestinationId == destinationId)
            .OrderByDescending(h => h.CheckedUtc)
            .Take(Math.Clamp(limit, 1, 500))
            .ToListAsync(cancellationToken);
        return rows.Select(h => new LinkDestinationHealthHistoryDto(
            h.Id, h.DestinationId, h.Status, h.PreviousStatus, h.CheckedUtc, h.LatencyMs, h.Error, h.Source)).ToList();
    }

    public async Task<IReadOnlyList<LinkDestinationHealthOverviewDto>> GetOverviewAsync(
        LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var links = await tenants.ScopeLinks(db.Links.AsNoTracking(), access)
            .Where(l => l.DeletedUtc == null)
            .Select(l => new { l.Id, l.Title })
            .ToListAsync(cancellationToken);
        var linkIds = links.Select(l => l.Id).ToList();
        var destinations = await db.LinkDestinations.AsNoTracking()
            .Where(d => linkIds.Contains(d.LinkId))
            .OrderBy(d => d.LinkId).ThenBy(d => d.Priority)
            .ToListAsync(cancellationToken);
        var ids = destinations.Select(d => d.Id).ToList();
        var states = await db.LinkDestinationHealthStates.AsNoTracking()
            .Where(h => ids.Contains(h.DestinationId)).ToListAsync(cancellationToken);
        var stateMap = states.ToDictionary(h => h.DestinationId);
        var titleMap = links.ToDictionary(l => l.Id, l => l.Title);
        return destinations.Select(d =>
        {
            stateMap.TryGetValue(d.Id, out var state);
            return new LinkDestinationHealthOverviewDto(
                d.Id, d.LinkId, titleMap.GetValueOrDefault(d.LinkId, string.Empty),
                string.IsNullOrWhiteSpace(d.Name) ? (d.Label ?? "Destination") : d.Name,
                d.Url, d.IsEnabled, d.IsFallback, d.HealthCheckPolicyId,
                state?.Status ?? LinkHealthStatuses.Unknown, state?.LastCheckedUtc, state?.LastLatencyMs, state?.LastError);
        }).ToList();
    }

    public async Task<LinkDestinationHealthDto> OverrideHealthAsync(
        LinkAccessContext access,
        Guid linkId,
        Guid destinationId,
        LinkHealthOverrideRequest request,
        CancellationToken cancellationToken)
    {
        var destination = await FindDestinationAsync(access, linkId, destinationId, cancellationToken);
        if (!LinkHealthStatuses.All.Any(s => string.Equals(s, request.Status?.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new LinkValidationException(["Status must be Unknown, Healthy, Degraded, Unhealthy or Disabled."]);
        var status = LinkHealthStatuses.Normalize(request.Status);
        var state = await db.LinkDestinationHealthStates.FirstOrDefaultAsync(h => h.DestinationId == destinationId, cancellationToken);
        var previous = state?.Status ?? LinkHealthStatuses.Unknown;
        var now = DateTime.UtcNow;
        if (state is null)
        {
            state = new LinkDestinationHealthRecord { DestinationId = destinationId };
            db.LinkDestinationHealthStates.Add(state);
        }
        state.Status = status;
        state.LastCheckedUtc = now;
        state.UpdatedUtc = now;
        state.LastError = request.Reason is { Length: > 512 } ? request.Reason[..512] : request.Reason;
        state.NextProbeUtc = null;
        state.LastCheckManual = true;
        if (status == LinkHealthStatuses.Healthy) state.LastSuccessUtc = now;
        if (status is LinkHealthStatuses.Unhealthy or LinkHealthStatuses.Disabled) state.LastFailureUtc = now;
        db.LinkDestinationHealthHistory.Add(new LinkDestinationHealthHistoryRecord
        {
            Id = Guid.NewGuid(),
            DestinationId = destinationId,
            Status = status,
            PreviousStatus = previous,
            CheckedUtc = now,
            LatencyMs = null,
            Error = state.LastError,
            Source = "ManualOverride",
        });
        await db.SaveChangesAsync(cancellationToken);
        await history.WriteAsync(access, linkId, "DestinationHealth", destinationId, "health_override",
            $"Manual health override set to {status}", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (previous != status) await EmitStatusEventAsync(destination, previous, status, now, cancellationToken);
        await InvalidateAsync(access.EnvironmentId, cancellationToken);
        return MapHealth(destination, state);
    }

    public async Task<IReadOnlyList<(LinkDestinationRecord Destination, LinkHealthCheckPolicyRecord Policy, bool Force)>> GetProbeCandidatesAsync(
        int maxCount, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var destinations = await db.LinkDestinations.AsNoTracking()
            .Where(d => d.IsEnabled && d.HealthCheckPolicyId != null)
            .Join(db.Links.AsNoTracking().Where(l => l.DeletedUtc == null && l.IsEnabled && !l.IsQuarantined),
                d => d.LinkId, l => l.Id, (d, l) => d)
            .ToListAsync(cancellationToken);
        var policyIds = destinations.Select(d => d.HealthCheckPolicyId!.Value).Distinct().ToList();
        var policies = await db.LinkHealthCheckPolicies.AsNoTracking()
            .Where(p => policyIds.Contains(p.Id) && p.Enabled)
            .ToListAsync(cancellationToken);
        var policyMap = policies.ToDictionary(p => p.Id);
        var destIds = destinations.Select(d => d.Id).ToList();
        var states = await db.LinkDestinationHealthStates.AsNoTracking()
            .Where(h => destIds.Contains(h.DestinationId)).ToListAsync(cancellationToken);
        var stateMap = states.ToDictionary(s => s.DestinationId);
        var result = new List<(LinkDestinationRecord, LinkHealthCheckPolicyRecord, bool)>();
        foreach (var destination in destinations)
        {
            if (!policyMap.TryGetValue(destination.HealthCheckPolicyId!.Value, out var policy)) continue;
            stateMap.TryGetValue(destination.Id, out var state);
            if (state is { LastCheckManual: true }) continue;
            if (state?.NextProbeUtc is { } next && next > now) continue;
            if (state?.NextProbeUtc is null && state?.LastCheckedUtc is { } last &&
                last.AddSeconds(policy.IntervalSeconds) > now) continue;
            result.Add((destination, policy, false));
            if (result.Count >= maxCount) break;
        }
        return result;
    }

    public async Task<LinkDestinationRecord> GetDestinationForProbeAsync(Guid destinationId, CancellationToken cancellationToken) =>
        await db.LinkDestinations.AsNoTracking().FirstOrDefaultAsync(d => d.Id == destinationId, cancellationToken)
        ?? throw new LinkNotFoundException("Destination was not found.");

    public async Task<LinkHealthCheckPolicyRecord?> GetPolicyForDestinationAsync(Guid destinationId, CancellationToken cancellationToken)
    {
        var destination = await db.LinkDestinations.AsNoTracking().FirstOrDefaultAsync(d => d.Id == destinationId, cancellationToken);
        if (destination?.HealthCheckPolicyId is null) return null;
        return await db.LinkHealthCheckPolicies.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == destination.HealthCheckPolicyId, cancellationToken);
    }

    public async Task<LinkDestinationHealthDto> RecordProbeResultAsync(
        Guid destinationId,
        LinkDestinationProbeResult result,
        string source,
        bool manualTrigger,
        CancellationToken cancellationToken)
    {
        var destination = await db.LinkDestinations.FirstOrDefaultAsync(d => d.Id == destinationId, cancellationToken)
            ?? throw new LinkNotFoundException("Destination was not found.");
        var policy = destination.HealthCheckPolicyId is null ? null : await db.LinkHealthCheckPolicies.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == destination.HealthCheckPolicyId, cancellationToken);
        if (policy is null) throw new LinkPolicyException(["Destination has no health check policy."]);
        var link = await db.Links.AsNoTracking().FirstOrDefaultAsync(l => l.Id == destination.LinkId, cancellationToken);
        var state = await db.LinkDestinationHealthStates.FirstOrDefaultAsync(h => h.DestinationId == destinationId, cancellationToken);
        var now = DateTime.UtcNow;
        var previous = state?.Status ?? LinkHealthStatuses.Unknown;
        if (state is null)
        {
            state = new LinkDestinationHealthRecord { DestinationId = destinationId };
            db.LinkDestinationHealthStates.Add(state);
        }
        state.LastCheckedUtc = now;
        state.UpdatedUtc = now;
        state.LastLatencyMs = result.LatencyMs;
        state.LastCheckManual = false;

        if (result.Success)
        {
            state.ConsecutiveSuccesses++;
            state.ConsecutiveFailures = 0;
            state.LastSuccessUtc = now;
            state.LastError = null;
            var degraded = policy.DegradedLatencyMs is { } threshold && (result.LatencyMs ?? 0) > threshold;
            if (previous == LinkHealthStatuses.Unhealthy && state.ConsecutiveSuccesses < policy.RecoveryThreshold)
                state.Status = LinkHealthStatuses.Unhealthy;
            else
                state.Status = degraded ? LinkHealthStatuses.Degraded : LinkHealthStatuses.Healthy;
            state.NextProbeUtc = now.AddSeconds(policy.IntervalSeconds);
        }
        else
        {
            state.ConsecutiveFailures++;
            state.ConsecutiveSuccesses = 0;
            state.LastFailureUtc = now;
            state.LastError = string.IsNullOrWhiteSpace(result.Error) ? "probe_failed" : result.Error[..Math.Min(512, result.Error.Length)];
            if (previous == LinkHealthStatuses.Unhealthy)
                state.Status = LinkHealthStatuses.Unhealthy;
            else if (state.ConsecutiveFailures >= policy.FailureThreshold)
                state.Status = LinkHealthStatuses.Unhealthy;
            else
                state.Status = LinkHealthStatuses.Degraded;
            var delay = state.Status == LinkHealthStatuses.Unhealthy
                ? Math.Max(policy.IntervalSeconds, policy.CooldownSeconds)
                : policy.IntervalSeconds;
            state.NextProbeUtc = now.AddSeconds(delay);
        }

        db.LinkDestinationHealthHistory.Add(new LinkDestinationHealthHistoryRecord
        {
            Id = Guid.NewGuid(),
            DestinationId = destinationId,
            Status = state.Status,
            PreviousStatus = previous,
            CheckedUtc = now,
            LatencyMs = result.LatencyMs,
            Error = state.LastError,
            Source = source,
        });
        await db.SaveChangesAsync(cancellationToken);
        if (previous != state.Status)
            await EmitStatusEventAsync(destination, previous, state.Status, now, cancellationToken, link?.EnvironmentId);
        await InvalidateAsync(link?.EnvironmentId, cancellationToken);
        return MapHealth(destination, state);
    }

    private async Task EmitStatusEventAsync(
        LinkDestinationRecord destination,
        string previous,
        string status,
        DateTime utc,
        CancellationToken cancellationToken,
        Guid? environmentId = null)
    {
        if (environmentId is null)
        {
            var link = await db.Links.AsNoTracking().Where(l => l.Id == destination.LinkId)
                .Select(l => new { l.EnvironmentId, l.TenantId }).FirstOrDefaultAsync(cancellationToken);
            environmentId = link?.EnvironmentId;
        }
        var eventType = status == LinkHealthStatuses.Unhealthy
            ? "tara.link.destination.health.unhealthy"
            : status is LinkHealthStatuses.Healthy or LinkHealthStatuses.Degraded
                ? "tara.link.destination.health.recovered"
                : "tara.link.destination.health.changed";
        await outbox.EnqueueAsync(eventType, JsonSerializer.Serialize(new
        {
            environmentId,
            linkId = destination.LinkId,
            destinationId = destination.Id,
            previousStatus = previous,
            status,
            utc,
        }, JsonOptions), cancellationToken);
    }

    private async Task<LinkDestinationRecord> FindDestinationAsync(
        LinkAccessContext access, Guid linkId, Guid destinationId, CancellationToken cancellationToken)
    {
        await FindLinkAsync(access, linkId, cancellationToken);
        return await db.LinkDestinations.AsNoTracking()
                   .FirstOrDefaultAsync(d => d.Id == destinationId && d.LinkId == linkId, cancellationToken)
               ?? throw new LinkNotFoundException("Destination was not found.");
    }

    private async Task<LinkRecord> FindLinkAsync(LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        return await tenants.ScopeLinks(db.Links, access).AsNoTracking()
                   .FirstOrDefaultAsync(l => l.Id == linkId && l.DeletedUtc == null, cancellationToken)
               ?? throw new LinkNotFoundException("Link was not found.");
    }

    private async Task<(List<string> Errors, NormalizedPolicy? Policy)> ValidatePolicyAsync(
        LinkAccessContext access, SaveLinkHealthCheckPolicyRequest request, Guid? tenantId, CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 128 || name.Any(char.IsControl))
            errors.Add("Name must be between 1 and 128 characters.");
        var method = (request.Method ?? "GET").Trim().ToUpperInvariant();
        if (method is not ("GET" or "HEAD")) errors.Add("Method must be GET or HEAD.");
        var path = string.IsNullOrWhiteSpace(request.HealthCheckPath) ? null : request.HealthCheckPath.Trim();
        if (path is not null && (path.Length > 1024 || !path.StartsWith('/') || path.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))))
            errors.Add("HealthCheckPath must be a relative path starting with '/' and at most 1024 characters.");
        if (request.TimeoutMs is < 100 or > 30000) errors.Add("TimeoutMs must be between 100 and 30000.");
        if (request.IntervalSeconds is < 5 or > 3600) errors.Add("IntervalSeconds must be between 5 and 3600.");
        var codes = (request.ExpectedStatusCodes ?? DefaultExpectedCodes).Distinct().ToList();
        if (codes.Count is 0 or > 10 || codes.Any(c => c is < 100 or > 599))
            errors.Add("ExpectedStatusCodes must contain 1-10 HTTP status codes between 100 and 599.");
        if (request.FailureThreshold is < 1 or > 20) errors.Add("FailureThreshold must be between 1 and 20.");
        if (request.RecoveryThreshold is < 1 or > 20) errors.Add("RecoveryThreshold must be between 1 and 20.");
        if (request.CooldownSeconds is < 0 or > 3600) errors.Add("CooldownSeconds must be between 0 and 3600.");
        if (request.MaxResponseSizeBytes is < 1024 or > 1024 * 1024) errors.Add("MaxResponseSizeBytes must be between 1024 and 1048576.");
        if (request.DegradedLatencyMs is < 1 or > 60000) errors.Add("DegradedLatencyMs must be between 1 and 60000.");
        if (request.MaxRedirects is < 0 or > 5) errors.Add("MaxRedirects must be between 0 and 5.");
        if (request.FollowRedirects && (request.MaxRedirects is < 1 or > 5)) errors.Add("FollowRedirects requires MaxRedirects between 1 and 5.");
        var allowedHosts = new List<string>();
        foreach (var raw in request.AllowedPrivateHosts ?? [])
        {
            var host = raw?.Trim().TrimEnd('.').ToLowerInvariant() ?? string.Empty;
            if (host.Length is 0 or > 253 || host.Contains('/') || host.Contains('*') || host.Any(char.IsControl) || host.Any(char.IsWhiteSpace))
            {
                errors.Add($"AllowedPrivateHosts entry '{raw}' is invalid.");
                continue;
            }
            if (!allowedHosts.Contains(host)) allowedHosts.Add(host);
        }
        if (allowedHosts.Count > 20) errors.Add("At most 20 AllowedPrivateHosts entries are allowed.");
        if (errors.Count > 0) return (errors, null);
        var normalized = new NormalizedPolicy(
            name, request.Enabled, method, path, request.TimeoutMs, request.IntervalSeconds, codes,
            request.FailureThreshold, request.RecoveryThreshold, request.CooldownSeconds,
            request.MaxResponseSizeBytes, request.AllowPrivateNetwork, allowedHosts,
            request.DegradedLatencyMs, request.FollowRedirects, request.MaxRedirects);
        return ([], normalized);
    }

    private async Task InvalidateAsync(Guid? environmentId, CancellationToken cancellationToken)
    {
        if (environmentId is { } id && cache is { Enabled: true })
            await cache.InvalidateEnvironmentAsync(id, cancellationToken);
    }

    public string CurrentPolicyEtag(LinkHealthCheckPolicyRecord row) =>
        LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));

    private LinkHealthCheckPolicyDto MapPolicy(LinkHealthCheckPolicyRecord row)
    {
        IReadOnlyList<int> codes;
        try { codes = JsonSerializer.Deserialize<List<int>>(row.ExpectedStatusCodesJson, JsonOptions) ?? [200]; }
        catch (JsonException) { codes = [200]; }
        IReadOnlyList<string> hosts;
        try { hosts = JsonSerializer.Deserialize<List<string>>(row.AllowedPrivateHostsJson, JsonOptions) ?? []; }
        catch (JsonException) { hosts = []; }
        return new LinkHealthCheckPolicyDto(
            row.Id, row.EnvironmentId, row.TenantId, row.Name, row.Enabled, row.Method, row.HealthCheckPath,
            row.TimeoutMs, row.IntervalSeconds, codes, row.FailureThreshold, row.RecoveryThreshold,
            row.CooldownSeconds, row.MaxResponseSizeBytes, row.AllowPrivateNetwork, hosts,
            row.DegradedLatencyMs, row.FollowRedirects, row.MaxRedirects,
            row.CreatedUtc, row.CreatedBy, row.UpdatedUtc, row.UpdatedBy, CurrentPolicyEtag(row));
    }

    private static LinkDestinationHealthDto MapHealth(LinkDestinationRecord destination, LinkDestinationHealthRecord? state) =>
        new(destination.Id, destination.LinkId, state?.Status ?? LinkHealthStatuses.Unknown,
            state?.ConsecutiveFailures ?? 0, state?.ConsecutiveSuccesses ?? 0, state?.LastCheckedUtc,
            state?.LastSuccessUtc, state?.LastFailureUtc, state?.LastLatencyMs, state?.LastError,
            state?.NextProbeUtc, state?.UpdatedUtc ?? DateTime.MinValue, state?.LastCheckManual ?? false);

    private sealed record NormalizedPolicy(
        string Name, bool Enabled, string Method, string? HealthCheckPath, int TimeoutMs, int IntervalSeconds,
        IReadOnlyList<int> ExpectedStatusCodes, int FailureThreshold, int RecoveryThreshold, int CooldownSeconds,
        int MaxResponseSizeBytes, bool AllowPrivateNetwork, IReadOnlyList<string> AllowedPrivateHosts,
        int? DegradedLatencyMs, bool FollowRedirects, int MaxRedirects);
}
