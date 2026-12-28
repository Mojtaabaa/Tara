using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Links;

namespace TARA.Persistence.Links;

public sealed class LinkRoutingTraceService(TaraDbContext db, LinkTenantStore tenants)
{
    public async Task<IReadOnlyList<LinkRoutingTraceDto>> ListTracesAsync(
        LinkAccessContext access,
        Guid? linkId,
        DateTime? fromUtc,
        DateTime? toUtc,
        int limit,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        if (linkId.HasValue)
        {
            var exists = await tenants.ScopeLinks(db.Links.AsNoTracking(), access)
                .AnyAsync(l => l.Id == linkId.Value, cancellationToken);
            if (!exists) throw new LinkNotFoundException("Link was not found.");
        }
        var now = DateTime.UtcNow;
        var from = (fromUtc ?? now.AddDays(-1)).ToUniversalTime();
        var to = (toUtc ?? now).ToUniversalTime();
        if (to <= from) throw new LinkValidationException(["toUtc must be greater than fromUtc."]);

        var query = db.LinkClickEvents.AsNoTracking()
            .Where(e => e.EnvironmentId == access.EnvironmentId && e.OccurredUtc >= from && e.OccurredUtc <= to &&
                        (e.DestinationId != null || e.RuleId != null || e.DecisionReason != null));
        if (access.IsTenantScoped)
        {
            var tenantId = access.TenantId ?? Guid.Empty;
            query = query.Where(e => e.TenantId == tenantId);
        }
        if (linkId.HasValue)
            query = query.Where(e => e.LinkId == linkId.Value);
        var rows = await query.OrderByDescending(e => e.OccurredUtc)
            .Take(Math.Clamp(limit, 1, 500))
            .ToListAsync(cancellationToken);
        return rows.Select(e => new LinkRoutingTraceDto(
            e.EventId,
            e.CorrelationId,
            e.LinkId,
            e.RuleId,
            e.DestinationId,
            e.ExperimentId,
            e.VariantId,
            e.DecisionReason ?? "unknown",
            e.PolicyVersion ?? 0,
            e.ResolutionMs,
            e.OccurredUtc,
            e.Outcome)).ToList();
    }

    public async Task<IReadOnlyList<LinkRoutingHistoryDto>> ListHistoryAsync(
        LinkAccessContext access,
        Guid? linkId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(pageSize, 1, 100);
        var query = db.LinkRoutingHistory.AsNoTracking().Where(h => h.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
        {
            var tenantId = access.TenantId ?? Guid.Empty;
            query = query.Where(h => h.TenantId == tenantId || (h.LinkId != null &&
                tenants.ScopeLinks(db.Links.AsNoTracking(), access).Any(l => l.Id == h.LinkId)));
        }
        if (linkId.HasValue)
            query = query.Where(h => h.LinkId == linkId.Value);
        var rows = await query.OrderByDescending(h => h.CreatedUtc)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(cancellationToken);
        return rows.Select(h => new LinkRoutingHistoryDto(
            h.Id, h.LinkId, h.EntityType, h.EntityId, h.Action, h.Actor, h.CreatedUtc, h.Summary)).ToList();
    }
}
