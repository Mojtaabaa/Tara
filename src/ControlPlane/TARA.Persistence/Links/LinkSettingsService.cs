using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed record EffectiveLinkSettings(
    int SlugDefaultLength,
    int SlugMinLength,
    int SlugMaxLength,
    IReadOnlyList<string> ReservedSlugs,
    int DefaultRedirectStatus,
    int ExpiredStatusCode,
    int AnalyticsRawRetentionDays,
    int RateLimitPerMinute,
    int AnalyticsAggregateRetentionMonths = 24);

public sealed class LinkSettingsService(TaraDbContext db, LinkTenantStore tenants)
{
    private static readonly int[] AllowedRedirects = [301, 302, 303, 307, 308];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<EffectiveLinkSettings> GetEffectiveAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(environmentId, cancellationToken);
        var row = await db.LinkSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.EnvironmentId == environmentId, cancellationToken);
        return MapEffective(row);
    }

    public async Task<LinkSettingsDto> GetAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(environmentId, cancellationToken);
        var row = await db.LinkSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.EnvironmentId == environmentId, cancellationToken);
        var effective = MapEffective(row);
        var etag = row is null ? null : LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.EnvironmentId));
        return new LinkSettingsDto(
            effective.SlugDefaultLength,
            effective.SlugMinLength,
            effective.SlugMaxLength,
            effective.ReservedSlugs,
            effective.DefaultRedirectStatus,
            effective.ExpiredStatusCode,
            effective.AnalyticsRawRetentionDays,
            effective.RateLimitPerMinute,
            etag,
            effective.AnalyticsAggregateRetentionMonths);
    }

    public async Task<LinkSettingsDto> UpdateAsync(
        Guid environmentId,
        UpdateLinkSettingsRequest request,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(environmentId, cancellationToken);
        var row = await db.LinkSettings.FirstOrDefaultAsync(s => s.EnvironmentId == environmentId, cancellationToken);
        var current = MapEffective(row);
        if (row is not null)
        {
            var currentEtag = LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.EnvironmentId);
            LinkEtag.EnsureIfMatch(ifMatch, currentEtag);
        }
        else if (!string.IsNullOrWhiteSpace(ifMatch))
        {
            throw new LinkPreconditionFailedException("No settings resource exists for this environment yet.");
        }

        var min = request.SlugMinLength ?? current.SlugMinLength;
        var max = request.SlugMaxLength ?? current.SlugMaxLength;
        var def = request.SlugDefaultLength ?? current.SlugDefaultLength;
        var reserved = request.ReservedSlugs ?? current.ReservedSlugs;
        var redirect = request.DefaultRedirectStatus ?? current.DefaultRedirectStatus;
        var expired = request.ExpiredStatusCode ?? current.ExpiredStatusCode;
        var retention = request.AnalyticsRawRetentionDays ?? current.AnalyticsRawRetentionDays;
        var aggregateRetention = request.AnalyticsAggregateRetentionMonths ?? current.AnalyticsAggregateRetentionMonths;
        var rate = request.RateLimitPerMinute ?? current.RateLimitPerMinute;

        var errors = new List<string>();
        if (min is < 6 or > 64) errors.Add("SlugMinLength must be between 6 and 64.");
        if (max is < 6 or > 64) errors.Add("SlugMaxLength must be between 6 and 64.");
        if (min > max) errors.Add("SlugMinLength must be less than or equal to SlugMaxLength.");
        if (def < min || def > max) errors.Add("SlugDefaultLength must be between SlugMinLength and SlugMaxLength.");
        if (!AllowedRedirects.Contains(redirect)) errors.Add("DefaultRedirectStatus must be 301, 302, 303, 307 or 308.");
        if (expired is not (404 or 410)) errors.Add("ExpiredStatusCode must be 404 or 410.");
        if (retention is < 1 or > 365) errors.Add("AnalyticsRawRetentionDays must be between 1 and 365.");
        if (aggregateRetention is < 1 or > 120) errors.Add("AnalyticsAggregateRetentionMonths must be between 1 and 120.");
        if (rate is < 1 or > 100000) errors.Add("RateLimitPerMinute must be between 1 and 100000.");
        foreach (var slug in reserved)
        {
            if (string.IsNullOrWhiteSpace(slug) || slug.Length > 64 ||
                !LinkSlugRules.TryValidateCustom(slug, 1, 64, null, out _, out _))
            {
                if (slug.Length > 64 || string.IsNullOrWhiteSpace(slug))
                    errors.Add($"Reserved slug '{slug}' is invalid.");
            }
        }

        if (reserved.Count > 200) errors.Add("At most 200 reserved slugs are allowed.");
        if (errors.Count > 0) throw new LinkValidationException(errors);

        var now = DateTime.UtcNow;
        if (row is null)
        {
            row = new LinkEnvironmentSettingsRecord { EnvironmentId = environmentId };
            db.LinkSettings.Add(row);
        }

        row.SlugDefaultLength = def;
        row.SlugMinLength = min;
        row.SlugMaxLength = max;
        row.ReservedSlugsJson = JsonSerializer.Serialize(
            reserved.Select(s => s.Trim().ToLowerInvariant()).Where(s => s.Length > 0).Distinct().ToArray(),
            JsonOptions);
        row.DefaultRedirectStatus = redirect;
        row.ExpiredStatusCode = expired;
        row.AnalyticsRawRetentionDays = retention;
        row.AnalyticsAggregateRetentionMonths = aggregateRetention;
        row.RateLimitPerMinute = rate;
        row.UpdatedUtc = now;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The settings were modified by another request.");
        }

        var dto = await GetAsync(environmentId, cancellationToken);
        return dto;
    }

    private static EffectiveLinkSettings MapEffective(LinkEnvironmentSettingsRecord? row)
    {
        if (row is null)
        {
            return new EffectiveLinkSettings(
                LinkSlugRules.DefaultLength,
                LinkSlugRules.DefaultMinLength,
                LinkSlugRules.DefaultMaxLength,
                LinkSlugRules.DefaultReservedSlugs.OrderBy(x => x, StringComparer.Ordinal).ToList(),
                302,
                410,
                90,
                600,
                24);
        }

        IReadOnlyList<string> reserved;
        try
        {
            reserved = JsonSerializer.Deserialize<string[]>(row.ReservedSlugsJson, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            reserved = LinkSlugRules.DefaultReservedSlugs.ToList();
        }

        return new EffectiveLinkSettings(
            row.SlugDefaultLength,
            row.SlugMinLength,
            row.SlugMaxLength,
            reserved,
            row.DefaultRedirectStatus,
            row.ExpiredStatusCode,
            row.AnalyticsRawRetentionDays,
            row.RateLimitPerMinute,
            row.AnalyticsAggregateRetentionMonths);
    }
}

