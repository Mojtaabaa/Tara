using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkRoutingRuleService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkRoutingHistoryWriter history,
    IConfiguration configuration,
    LinkCacheService? cache = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public const int MaxRulesPerLink = 100;

    private IReadOnlyList<string> AllowedHeaders()
    {
        var configured = configuration.GetSection("Tara:Link:Routing:AllowedHeaders").Get<string[]>();
        return configured is { Length: > 0 } ? configured : LinkRoutingRuleSchema.DefaultAllowedHeaders;
    }

    public async Task<IReadOnlyList<LinkRoutingRuleDto>> ListAsync(
        LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        await FindLinkAsync(access, linkId, cancellationToken);
        var rows = await db.LinkRoutingRules.AsNoTracking()
            .Where(r => r.LinkId == linkId)
            .OrderBy(r => r.Priority).ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<LinkRoutingRuleDto> GetAsync(
        LinkAccessContext access, Guid linkId, Guid ruleId, CancellationToken cancellationToken)
    {
        await FindLinkAsync(access, linkId, cancellationToken);
        var row = await db.LinkRoutingRules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == ruleId && r.LinkId == linkId, cancellationToken)
            ?? throw new LinkNotFoundException("Routing rule was not found.");
        return Map(row);
    }

    public async Task<LinkRoutingRuleDto> CreateAsync(
        LinkAccessContext access,
        Guid linkId,
        SaveLinkRoutingRuleRequest request,
        CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, cancellationToken);
        var count = await db.LinkRoutingRules.CountAsync(r => r.LinkId == linkId, cancellationToken);
        if (count >= MaxRulesPerLink)
            throw new LinkValidationException([$"A link can have at most {MaxRulesPerLink} routing rules."]);

        var errors = ValidateRequest(request);
        if (errors.Count > 0) throw new LinkValidationException(errors);
        await EnsureDestinationAsync(link, request.TargetDestinationId, cancellationToken);

        var now = DateTime.UtcNow;
        var row = new LinkRoutingRuleRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            TenantId = link.TenantId,
            LinkId = linkId,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Priority = request.Priority,
            IsEnabled = request.IsEnabled,
            StartUtc = request.StartUtc,
            EndUtc = request.EndUtc,
            ConditionsJson = JsonSerializer.Serialize(request.Conditions, JsonOptions),
            TargetDestinationId = request.TargetDestinationId!.Value,
            CreatedUtc = now,
            CreatedBy = access.Actor,
            UpdatedUtc = now,
            UpdatedBy = access.Actor,
        };
        db.LinkRoutingRules.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await history.WriteAsync(access, linkId, "RoutingRule", row.Id, "rule_created",
            $"Rule '{row.Name}' priority {row.Priority}", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(access.EnvironmentId, cancellationToken);
        return await GetAsync(access, linkId, row.Id, cancellationToken);
    }

    public async Task<LinkRoutingRuleDto> UpdateAsync(
        LinkAccessContext access,
        Guid linkId,
        Guid ruleId,
        SaveLinkRoutingRuleRequest request,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, cancellationToken);
        var row = await db.LinkRoutingRules.FirstOrDefaultAsync(
            r => r.Id == ruleId && r.LinkId == linkId, cancellationToken)
            ?? throw new LinkNotFoundException("Routing rule was not found.");
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        var errors = ValidateRequest(request);
        if (errors.Count > 0) throw new LinkValidationException(errors);
        await EnsureDestinationAsync(link, request.TargetDestinationId, cancellationToken);

        row.Name = request.Name.Trim();
        row.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        row.Priority = request.Priority;
        row.IsEnabled = request.IsEnabled;
        row.StartUtc = request.StartUtc;
        row.EndUtc = request.EndUtc;
        row.ConditionsJson = JsonSerializer.Serialize(request.Conditions, JsonOptions);
        row.TargetDestinationId = request.TargetDestinationId!.Value;
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The routing rule was modified by another request.");
        }
        await history.WriteAsync(access, linkId, "RoutingRule", row.Id, "rule_updated",
            $"Rule '{row.Name}' updated", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(access.EnvironmentId, cancellationToken);
        return await GetAsync(access, linkId, ruleId, cancellationToken);
    }

    public async Task DeleteAsync(
        LinkAccessContext access, Guid linkId, Guid ruleId, string? ifMatch, CancellationToken cancellationToken)
    {
        await FindLinkAsync(access, linkId, cancellationToken);
        var row = await db.LinkRoutingRules.FirstOrDefaultAsync(
            r => r.Id == ruleId && r.LinkId == linkId, cancellationToken)
            ?? throw new LinkNotFoundException("Routing rule was not found.");
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        db.LinkRoutingRules.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        await history.WriteAsync(access, linkId, "RoutingRule", ruleId, "rule_deleted",
            $"Rule '{row.Name}' deleted", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(access.EnvironmentId, cancellationToken);
    }

    public async Task<IReadOnlyList<LinkRoutingRuleDto>> ReorderAsync(
        LinkAccessContext access,
        Guid linkId,
        ReorderLinkRoutingRulesRequest request,
        CancellationToken cancellationToken)
    {
        await FindLinkAsync(access, linkId, cancellationToken);
        var ids = request.RuleIds?.Distinct().ToList() ?? [];
        if (ids.Count == 0) throw new LinkValidationException(["RuleIds are required."]);
        var rows = await db.LinkRoutingRules.Where(r => r.LinkId == linkId).ToListAsync(cancellationToken);
        if (ids.Count != rows.Count || rows.Any(r => !ids.Contains(r.Id)))
            throw new LinkValidationException(["RuleIds must contain exactly all rules of this link."]);
        for (var i = 0; i < ids.Count; i++)
        {
            var row = rows.First(r => r.Id == ids[i]);
            row.Priority = (i + 1) * 10;
            row.UpdatedUtc = DateTime.UtcNow;
            row.UpdatedBy = access.Actor;
        }
        await db.SaveChangesAsync(cancellationToken);
        await history.WriteAsync(access, linkId, "RoutingRule", null, "rules_reordered",
            $"Routing rules reordered ({ids.Count} rules)", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(access.EnvironmentId, cancellationToken);
        return await ListAsync(access, linkId, cancellationToken);
    }

    private List<string> ValidateRequest(SaveLinkRoutingRuleRequest request)
    {
        var errors = new List<string>();
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 128 || name.Any(char.IsControl))
            errors.Add("Rule name must be between 1 and 128 characters.");
        if (request.Priority is < 0 or > 1_000_000)
            errors.Add("Priority must be between 0 and 1000000.");
        if (!request.TargetDestinationId.HasValue || request.TargetDestinationId == Guid.Empty)
            errors.Add("TargetDestinationId is required.");
        if (request.StartUtc.HasValue && request.EndUtc.HasValue && request.EndUtc <= request.StartUtc)
            errors.Add("EndUtc must be greater than StartUtc.");
        if (request.Description is { Length: > 1000 })
            errors.Add("Description must be at most 1000 characters.");
        errors.AddRange(LinkRoutingRuleSchema.ValidateCondition(
            request.Conditions, AllowedHeaders(),
            Math.Clamp(configuration.GetValue("Tara:Link:Routing:MaxRuleDepth", LinkRoutingRuleSchema.DefaultMaxDepth), 1, 32),
            Math.Clamp(configuration.GetValue("Tara:Link:Routing:MaxRuleConditions", LinkRoutingRuleSchema.DefaultMaxConditions), 1, 512)));
        return errors;
    }

    private async Task EnsureDestinationAsync(LinkRecord link, Guid? destinationId, CancellationToken cancellationToken)
    {
        if (!destinationId.HasValue) return;
        var exists = await db.LinkDestinations.AsNoTracking().AnyAsync(d =>
            d.Id == destinationId.Value && d.LinkId == link.Id, cancellationToken);
        if (!exists) throw new LinkValidationException(["TargetDestinationId does not belong to this link."]);
    }

    private async Task<LinkRecord> FindLinkAsync(LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        return await tenants.ScopeLinks(db.Links, access).Include(l => l.Domain)
                   .FirstOrDefaultAsync(l => l.Id == linkId && l.DeletedUtc == null, cancellationToken)
               ?? throw new LinkNotFoundException("Link was not found.");
    }

    public static LinkRuleCondition ParseConditions(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<LinkRuleCondition>(json, JsonOptions) ?? new LinkRuleCondition();
        }
        catch (JsonException)
        {
            return new LinkRuleCondition();
        }
    }

    public string CurrentEtag(LinkRoutingRuleRecord row) =>
        LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));

    private LinkRoutingRuleDto Map(LinkRoutingRuleRecord row) =>
        new(row.Id, row.LinkId, row.EnvironmentId, row.TenantId, row.Name, row.Description, row.Priority,
            row.IsEnabled, row.StartUtc, row.EndUtc, ParseConditions(row.ConditionsJson), row.TargetDestinationId,
            row.CreatedUtc, row.CreatedBy, row.UpdatedUtc, row.UpdatedBy, CurrentEtag(row));
}
