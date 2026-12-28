using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkRoutingHistoryWriter(
    TaraDbContext db,
    IOutboxWriter outbox)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task WriteAsync(
        LinkAccessContext access,
        Guid? linkId,
        string entityType,
        Guid? entityId,
        string action,
        string? summary,
        CancellationToken cancellationToken)
    {
        db.LinkRoutingHistory.Add(new LinkRoutingHistoryRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            TenantId = access.TenantId,
            LinkId = linkId,
            EntityType = entityType,
            EntityId = entityId,
            Action = action,
            Actor = access.Actor,
            CreatedUtc = DateTime.UtcNow,
            Summary = summary is { Length: > 1000 } ? summary[..1000] : summary,
        });
        await outbox.EnqueueAsync(
            $"tara.link.routing.{action}",
            JsonSerializer.Serialize(new
            {
                environmentId = access.EnvironmentId,
                tenantId = access.TenantId,
                linkId,
                entityType,
                entityId,
                action,
                actor = access.Actor,
                summary,
                utc = DateTime.UtcNow,
            }, JsonOptions),
            cancellationToken);
    }
}

public sealed class LinkDestinationService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkRoutingHistoryWriter history,
    LinkCacheService? cache = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public const int MaxDestinationsPerLink = 20;

    public async Task<IReadOnlyList<LinkDestinationDto>> ListAsync(
        LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, tracking: false, cancellationToken);
        var destinations = await db.LinkDestinations.AsNoTracking()
            .Where(d => d.LinkId == linkId)
            .OrderBy(d => d.Priority).ThenBy(d => d.CreatedUtc)
            .ToListAsync(cancellationToken);
        var ids = destinations.Select(d => d.Id).ToList();
        var states = await db.LinkDestinationHealthStates.AsNoTracking()
            .Where(h => ids.Contains(h.DestinationId))
            .ToListAsync(cancellationToken);
        var health = states.ToDictionary(h => h.DestinationId);
        return destinations.Select(d => Map(link, d, health.GetValueOrDefault(d.Id))).ToList();
    }

    public async Task<LinkDestinationDto> GetAsync(
        LinkAccessContext access, Guid linkId, Guid destinationId, CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, tracking: false, cancellationToken);
        var destination = await db.LinkDestinations.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == destinationId && d.LinkId == linkId, cancellationToken)
            ?? throw new LinkNotFoundException("Destination was not found.");
        var state = await db.LinkDestinationHealthStates.AsNoTracking()
            .FirstOrDefaultAsync(h => h.DestinationId == destinationId, cancellationToken);
        return Map(link, destination, state);
    }

    public async Task<LinkDestinationDto> CreateAsync(
        LinkAccessContext access, Guid linkId, CreateLinkDestinationRequest request, CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, tracking: true, cancellationToken);
        var count = await db.LinkDestinations.CountAsync(d => d.LinkId == linkId, cancellationToken);
        if (count >= MaxDestinationsPerLink)
            throw new LinkValidationException([$"A link can have at most {MaxDestinationsPerLink} destinations."]);

        var name = ValidateName(request.Name);
        ValidateTarget(request.TargetUrl, link, out var url);
        if (request.Priority is < 0 or > 1_000_000)
            throw new LinkValidationException(["Priority must be between 0 and 1000000."]);
        if (request.Weight is < 1 or > 1_000_000)
            throw new LinkValidationException(["Weight must be between 1 and 1000000."]);
        ValidateWindow(request.StartAtUtc, request.ExpiresAtUtc);
        await ValidateHealthPolicyAsync(access, link, request.HealthCheckPolicyId, cancellationToken);
        var tags = NormalizeTags(request.Tags);
        var metadata = NormalizeMetadata(request.Metadata);

        if (request.IsPrimary || count == 0)
        {
            var currentPrimary = await db.LinkDestinations
                .Where(d => d.LinkId == linkId && d.IsPrimary).ToListAsync(cancellationToken);
            foreach (var existing in currentPrimary) existing.IsPrimary = false;
        }
        if (request.IsDefault)
        {
            var currentDefault = await db.LinkDestinations
                .Where(d => d.LinkId == linkId && d.IsDefault).ToListAsync(cancellationToken);
            foreach (var existing in currentDefault) existing.IsDefault = false;
        }

        var now = DateTime.UtcNow;
        var row = new LinkDestinationRecord
        {
            Id = Guid.NewGuid(),
            LinkId = linkId,
            Url = url!.AbsoluteUri,
            Name = name,
            Label = name,
            Description = NormalizeDescription(request.Description),
            Priority = request.Priority,
            Weight = request.Weight,
            IsEnabled = request.IsEnabled,
            IsPrimary = request.IsPrimary || count == 0,
            IsDefault = request.IsDefault || count == 0,
            IsFallback = request.IsFallback,
            ValidFromUtc = request.StartAtUtc,
            ValidUntilUtc = request.ExpiresAtUtc,
            HealthCheckPolicyId = request.HealthCheckPolicyId,
            TagsJson = JsonSerializer.Serialize(tags, JsonOptions),
            MetadataJson = JsonSerializer.Serialize(metadata, JsonOptions),
            CreatedUtc = now,
            CreatedBy = access.Actor,
            UpdatedUtc = now,
            UpdatedBy = access.Actor,
        };
        db.LinkDestinations.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await history.WriteAsync(access, linkId, "Destination", row.Id, "destination_created",
            $"Destination '{name}' created", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateAsync(access.EnvironmentId, cancellationToken);
        return await GetAsync(access, linkId, row.Id, cancellationToken);
    }

    public async Task<LinkDestinationDto> UpdateAsync(
        LinkAccessContext access,
        Guid linkId,
        Guid destinationId,
        UpdateLinkDestinationRequest request,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, tracking: false, cancellationToken);
        var row = await db.LinkDestinations.FirstOrDefaultAsync(
            d => d.Id == destinationId && d.LinkId == linkId, cancellationToken)
            ?? throw new LinkNotFoundException("Destination was not found.");
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));

        if (request.Name is not null)
        {
            row.Name = ValidateName(request.Name);
            row.Label = row.Name;
        }
        if (request.TargetUrl is not null)
        {
            ValidateTarget(request.TargetUrl, link, out var url);
            row.Url = url!.AbsoluteUri;
        }
        if (request.Priority is not null)
        {
            if (request.Priority is < 0 or > 1_000_000)
                throw new LinkValidationException(["Priority must be between 0 and 1000000."]);
            row.Priority = request.Priority.Value;
        }
        if (request.Weight is not null)
        {
            if (request.Weight is < 1 or > 1_000_000)
                throw new LinkValidationException(["Weight must be between 1 and 1000000."]);
            row.Weight = request.Weight.Value;
        }
        if (request.IsEnabled is { } enabled)
        {
            if (!enabled && row.IsEnabled)
            {
                var otherEnabled = await db.LinkDestinations.AnyAsync(d =>
                    d.LinkId == linkId && d.Id != destinationId && d.IsEnabled, cancellationToken);
                if (!otherEnabled)
                    throw new LinkPolicyException(["At least one enabled destination must remain; every link needs a valid destination."]);
            }
            row.IsEnabled = enabled;
        }
        if (request.IsFallback is { } fallback) row.IsFallback = fallback;
        if (request.ClearStartAt) row.ValidFromUtc = null;
        else if (request.StartAtUtc is not null) row.ValidFromUtc = request.StartAtUtc;
        if (request.ClearExpiresAt) row.ValidUntilUtc = null;
        else if (request.ExpiresAtUtc is not null) row.ValidUntilUtc = request.ExpiresAtUtc;
        ValidateWindow(row.ValidFromUtc, row.ValidUntilUtc);
        if (request.ClearHealthCheckPolicy) row.HealthCheckPolicyId = null;
        else if (request.HealthCheckPolicyId is not null)
        {
            await ValidateHealthPolicyAsync(access, link, request.HealthCheckPolicyId, cancellationToken);
            row.HealthCheckPolicyId = request.HealthCheckPolicyId;
        }
        if (request.ClearDescription) row.Description = null;
        else if (request.Description is not null) row.Description = NormalizeDescription(request.Description);
        if (request.Tags is not null) row.TagsJson = JsonSerializer.Serialize(NormalizeTags(request.Tags), JsonOptions);
        if (request.Metadata is not null) row.MetadataJson = JsonSerializer.Serialize(NormalizeMetadata(request.Metadata), JsonOptions);

        if (request.IsPrimary == true)
        {
            var currentPrimary = await db.LinkDestinations
                .Where(d => d.LinkId == linkId && d.Id != destinationId && d.IsPrimary).ToListAsync(cancellationToken);
            foreach (var existing in currentPrimary) existing.IsPrimary = false;
            row.IsPrimary = true;
        }
        else if (request.IsPrimary == false)
        {
            if (row.IsPrimary)
            {
                var other = await db.LinkDestinations.AnyAsync(d => d.LinkId == linkId && d.Id != destinationId && d.IsEnabled, cancellationToken);
                if (!other) throw new LinkPolicyException(["Cannot remove primary flag from the only enabled destination."]);
                row.IsPrimary = false;
            }
        }
        if (request.IsDefault == true)
        {
            var currentDefault = await db.LinkDestinations
                .Where(d => d.LinkId == linkId && d.Id != destinationId && d.IsDefault).ToListAsync(cancellationToken);
            foreach (var existing in currentDefault) existing.IsDefault = false;
            row.IsDefault = true;
        }
        else if (request.IsDefault == false)
        {
            row.IsDefault = false;
        }

        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The destination was modified by another request.");
        }
        await history.WriteAsync(access, linkId, "Destination", row.Id, "destination_updated",
            $"Destination '{row.Name}' updated", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateAsync(access.EnvironmentId, cancellationToken);
        return await GetAsync(access, linkId, destinationId, cancellationToken);
    }

    public async Task DeleteAsync(
        LinkAccessContext access, Guid linkId, Guid destinationId, string? ifMatch, CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, tracking: false, cancellationToken);
        var row = await db.LinkDestinations.FirstOrDefaultAsync(
            d => d.Id == destinationId && d.LinkId == linkId, cancellationToken)
            ?? throw new LinkNotFoundException("Destination was not found.");
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        var count = await db.LinkDestinations.CountAsync(d => d.LinkId == linkId, cancellationToken);
        if (count <= 1)
            throw new LinkPolicyException(["A link must keep at least one destination."]);
        var ruleRefs = await db.LinkRoutingRules.AsNoTracking().AnyAsync(r => r.TargetDestinationId == destinationId, cancellationToken);
        var variantRefs = await db.LinkExperimentVariants.AsNoTracking().AnyAsync(v => v.DestinationId == destinationId, cancellationToken);
        if (ruleRefs || variantRefs)
            throw new LinkConflictException("Destination is referenced by routing rules or experiments.", "destination_in_use");
        if (link is not null && link.ManualDestinationId == destinationId)
        {
            var trackedLink = await db.Links.FirstAsync(l => l.Id == linkId, cancellationToken);
            trackedLink.ManualDestinationId = null;
        }
        db.LinkDestinations.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        if (row.IsPrimary || row.IsDefault)
        {
            var replacement = await db.LinkDestinations
                .Where(d => d.LinkId == linkId)
                .OrderByDescending(d => d.IsEnabled).ThenBy(d => d.Priority).ThenBy(d => d.CreatedUtc)
                .FirstAsync(cancellationToken);
            replacement.IsPrimary = true;
            if (row.IsDefault) replacement.IsDefault = true;
            replacement.UpdatedUtc = DateTime.UtcNow;
            replacement.UpdatedBy = access.Actor;
            await db.SaveChangesAsync(cancellationToken);
        }
        await history.WriteAsync(access, linkId, "Destination", destinationId, "destination_deleted",
            $"Destination '{row.Name}' deleted", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateAsync(access.EnvironmentId, cancellationToken);
    }

    public async Task<LinkRoutingPolicyDto> GetPolicyAsync(
        LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, tracking: false, cancellationToken);
        return new LinkRoutingPolicyDto(
            linkId,
            link.RoutingAlgorithm,
            link.RoutingHealthAware,
            link.RoutingRequireHealthy,
            link.ManualDestinationId,
            LinkEtag.Format(LinkEtag.Compute(link.RowVersion, link.UpdatedUtc, link.Id)));
    }

    public async Task<LinkRoutingPolicyDto> UpdatePolicyAsync(
        LinkAccessContext access,
        Guid linkId,
        UpdateLinkRoutingPolicyRequest request,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, LinkEtag.Compute(link.RowVersion, link.UpdatedUtc, link.Id));
        var algorithm = request.Algorithm is null ? link.RoutingAlgorithm : LinkRoutingAlgorithms.Normalize(request.Algorithm);
        if (!LinkRoutingAlgorithms.All.Contains(algorithm, StringComparer.OrdinalIgnoreCase))
            throw new LinkValidationException([$"Unsupported routing algorithm '{request.Algorithm}'."]);
        link.RoutingAlgorithm = algorithm;
        if (request.HealthAware.HasValue) link.RoutingHealthAware = request.HealthAware.Value;
        if (request.RequireHealthy.HasValue) link.RoutingRequireHealthy = request.RequireHealthy.Value;
        if (request.ClearManualDestination) link.ManualDestinationId = null;
        else if (request.ManualDestinationId.HasValue)
        {
            var exists = await db.LinkDestinations.AnyAsync(d => d.Id == request.ManualDestinationId && d.LinkId == linkId, cancellationToken);
            if (!exists) throw new LinkValidationException(["ManualDestinationId does not belong to this link."]);
            link.ManualDestinationId = request.ManualDestinationId;
        }
        if (string.Equals(algorithm, LinkRoutingAlgorithms.Manual, StringComparison.OrdinalIgnoreCase) && link.ManualDestinationId is null)
            throw new LinkValidationException(["Manual algorithm requires ManualDestinationId."]);
        link.UpdatedUtc = DateTime.UtcNow;
        link.UpdatedBy = access.Actor;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The link was modified by another request.");
        }
        await history.WriteAsync(access, linkId, "RoutingPolicy", linkId, "routing_policy_updated",
            $"Routing algorithm set to {algorithm}", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateAsync(access.EnvironmentId, cancellationToken);
        return await GetPolicyAsync(access, linkId, cancellationToken);
    }

    private async Task<LinkRecord> FindLinkAsync(
        LinkAccessContext access, Guid linkId, bool tracking, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        IQueryable<LinkRecord> query = tenants.ScopeLinks(db.Links, access).Include(l => l.Domain);
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(l => l.Id == linkId && l.DeletedUtc == null, cancellationToken)
               ?? throw new LinkNotFoundException("Link was not found.");
    }

    private static string ValidateName(string? name)
    {
        var value = name?.Trim() ?? string.Empty;
        if (value.Length is 0 or > 128 || value.Any(char.IsControl))
            throw new LinkValidationException(["Destination name must be between 1 and 128 characters."]);
        return value;
    }

    private static void ValidateTarget(string? targetUrl, LinkRecord link, out Uri? uri)
    {
        if (!LinkUrlRules.TryValidateDestinationUrl(targetUrl, out uri, out var errors) || uri is null)
            throw new LinkValidationException(errors.Count > 0 ? errors : ["TargetUrl is required."]);
        if (LinkUrlRules.IsRedirectToSelf(uri, link.Domain?.Host ?? string.Empty, link.Slug))
            throw new LinkValidationException(["Destination must not point to the short link itself."]);
    }

    private static void ValidateWindow(DateTime? start, DateTime? end)
    {
        if (start.HasValue && end.HasValue && end <= start)
            throw new LinkValidationException(["ExpiresAtUtc must be greater than StartAtUtc."]);
    }

    private async Task ValidateHealthPolicyAsync(
        LinkAccessContext access, LinkRecord link, Guid? policyId, CancellationToken cancellationToken)
    {
        if (!policyId.HasValue) return;
        var exists = await db.LinkHealthCheckPolicies.AsNoTracking().AnyAsync(p =>
            p.Id == policyId.Value && p.EnvironmentId == access.EnvironmentId &&
            (p.TenantId == null || p.TenantId == link.TenantId), cancellationToken);
        if (!exists) throw new LinkValidationException(["HealthCheckPolicyId was not found in the accessible scope."]);
    }

    private static string? NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description)) return null;
        var value = description.Trim();
        if (value.Length > 1000) throw new LinkValidationException(["Description must be at most 1000 characters."]);
        return value;
    }

    private static IReadOnlyList<string> NormalizeTags(IReadOnlyList<string>? tags)
    {
        if (tags is null) return [];
        if (tags.Count > 20) throw new LinkValidationException(["At most 20 destination tags are allowed."]);
        var result = new List<string>();
        foreach (var tag in tags)
        {
            var value = tag?.Trim() ?? string.Empty;
            if (value.Length is 0 or > 64 || value.Any(char.IsControl))
                throw new LinkValidationException(["Destination tag must be between 1 and 64 characters."]);
            if (!result.Contains(value, StringComparer.OrdinalIgnoreCase)) result.Add(value);
        }
        return result;
    }

    private static IReadOnlyDictionary<string, string> NormalizeMetadata(IReadOnlyDictionary<string, string>? metadata)
    {
        if (metadata is null) return new Dictionary<string, string>();
        if (metadata.Count > 20) throw new LinkValidationException(["At most 20 metadata entries are allowed."]);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in metadata)
        {
            var k = key?.Trim() ?? string.Empty;
            var v = value?.Trim() ?? string.Empty;
            if (k.Length is 0 or > 64 || v.Length > 512 || k.Any(char.IsControl) || v.Any(char.IsControl))
                throw new LinkValidationException(["Metadata keys must be 1-64 chars and values at most 512 chars without control characters."]);
            result[k] = v;
        }
        return result;
    }

    private async Task InvalidateAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(environmentId, cancellationToken);
    }

    public string CurrentEtag(LinkDestinationRecord row) =>
        LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));

    public LinkDestinationDto Map(LinkRecord link, LinkDestinationRecord row, LinkDestinationHealthRecord? health)
    {
        IReadOnlyList<string> tags;
        try { tags = JsonSerializer.Deserialize<List<string>>(row.TagsJson, JsonOptions) ?? []; }
        catch (JsonException) { tags = []; }
        IReadOnlyDictionary<string, string>? metadata;
        try { metadata = JsonSerializer.Deserialize<Dictionary<string, string>>(row.MetadataJson, JsonOptions); }
        catch (JsonException) { metadata = null; }
        return new LinkDestinationDto(
            row.Id,
            row.LinkId,
            link.EnvironmentId,
            link.TenantId,
            string.IsNullOrWhiteSpace(row.Name) ? (row.Label ?? "Destination") : row.Name,
            row.Url,
            row.Priority,
            row.Weight,
            row.IsEnabled,
            row.IsDefault,
            row.IsFallback,
            row.IsPrimary,
            row.ValidFromUtc,
            row.ValidUntilUtc,
            row.HealthCheckPolicyId,
            row.Description,
            tags,
            metadata,
            health?.Status ?? LinkHealthStatuses.Unknown,
            health?.LastCheckedUtc,
            row.CreatedUtc,
            row.CreatedBy,
            row.UpdatedUtc,
            row.UpdatedBy,
            CurrentEtag(row));
    }
}




