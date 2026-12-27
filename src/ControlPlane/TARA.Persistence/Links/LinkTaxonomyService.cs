using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkTaxonomyService(TaraDbContext db, LinkTenantStore tenants)
{
    public async Task<IReadOnlyList<LinkCategoryDto>> ListCategoriesAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkCategories.AsNoTracking()
            .Where(c => c.EnvironmentId == access.EnvironmentId && c.DeletedUtc == null);
        if (access.IsTenantScoped)
        {
            var tenantId = access.TenantId ?? Guid.Empty;
            query = query.Where(c => c.TenantId == tenantId);
        }

        var rows = await query.OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(cancellationToken);
        var ids = rows.Select(r => r.Id).ToList();
        var counts = await db.Links.AsNoTracking()
            .Where(l => l.CategoryId != null && ids.Contains(l.CategoryId!.Value) && l.DeletedUtc == null)
            .GroupBy(l => l.CategoryId!.Value)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, cancellationToken);
        return rows.Select(c => new LinkCategoryDto(c.Id, c.EnvironmentId, c.TenantId, c.Name, c.Description, c.SortOrder, c.IsActive, counts.GetValueOrDefault(c.Id))).ToList();
    }

    public async Task<LinkCategoryDto> CreateCategoryAsync(
        LinkAccessContext access,
        UpsertLinkCategoryRequest request,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var tenant = await tenants.ResolveForRequestAsync(access.EnvironmentId, access, null, cancellationToken);
        var name = NormalizeName(request.Name, 128, "Category name");
        var normalized = name.ToLowerInvariant();
        if (await db.LinkCategories.AnyAsync(c =>
                c.EnvironmentId == access.EnvironmentId && c.TenantId == tenant.Id &&
                c.NormalizedName == normalized && c.DeletedUtc == null, cancellationToken))
            throw new LinkConflictException("A category with this name already exists.");

        var now = DateTime.UtcNow;
        var category = new LinkCategoryRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            TenantId = tenant.Id,
            Name = name,
            NormalizedName = normalized,
            Description = TrimOrNull(request.Description, 512),
            SortOrder = request.SortOrder ?? 0,
            IsActive = request.IsActive ?? true,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        db.LinkCategories.Add(category);
        await db.SaveChangesAsync(cancellationToken);
        return new LinkCategoryDto(category.Id, category.EnvironmentId, category.TenantId, category.Name, category.Description, category.SortOrder, category.IsActive, 0);
    }

    public async Task<LinkCategoryDto> UpdateCategoryAsync(
        LinkAccessContext access,
        Guid categoryId,
        UpsertLinkCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var category = await FindCategoryAsync(access, categoryId, cancellationToken);
        var name = NormalizeName(request.Name, 128, "Category name");
        var normalized = name.ToLowerInvariant();
        if (await db.LinkCategories.AnyAsync(c =>
                c.EnvironmentId == category.EnvironmentId && c.TenantId == category.TenantId &&
                c.NormalizedName == normalized && c.Id != category.Id && c.DeletedUtc == null, cancellationToken))
            throw new LinkConflictException("A category with this name already exists.");

        category.Name = name;
        category.NormalizedName = normalized;
        if (request.Description is not null) category.Description = TrimOrNull(request.Description, 512);
        if (request.SortOrder is not null) category.SortOrder = request.SortOrder.Value;
        if (request.IsActive is not null) category.IsActive = request.IsActive.Value;
        category.UpdatedUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        var count = await db.Links.CountAsync(l => l.CategoryId == category.Id && l.DeletedUtc == null, cancellationToken);
        return new LinkCategoryDto(category.Id, category.EnvironmentId, category.TenantId, category.Name, category.Description, category.SortOrder, category.IsActive, count);
    }

    public async Task DeleteCategoryAsync(LinkAccessContext access, Guid categoryId, CancellationToken cancellationToken)
    {
        var category = await FindCategoryAsync(access, categoryId, cancellationToken);
        var now = DateTime.UtcNow;
        var links = await db.Links.Where(l => l.CategoryId == category.Id && l.DeletedUtc == null).ToListAsync(cancellationToken);
        foreach (var link in links)
        {
            link.CategoryId = null;
            link.UpdatedUtc = now;
            link.UpdatedBy = access.Actor;
        }

        category.DeletedUtc = now;
        category.DeletedBy = access.Actor;
        category.UpdatedUtc = now;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LinkTagDto>> ListTagsAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkTags.AsNoTracking().Where(t => t.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
        {
            var tenantId = access.TenantId ?? Guid.Empty;
            query = query.Where(t => t.TenantId == tenantId);
        }

        return await query.OrderBy(t => t.Name)
            .Select(t => new LinkTagDto(t.Id, t.EnvironmentId, t.TenantId, t.Name, t.Color))
            .ToListAsync(cancellationToken);
    }

    public async Task<LinkTagDto> CreateTagAsync(
        LinkAccessContext access,
        UpsertLinkTagRequest request,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var tenant = await tenants.ResolveForRequestAsync(access.EnvironmentId, access, null, cancellationToken);
        var name = NormalizeName(request.Name, 64, "Tag name");
        var normalized = name.ToLowerInvariant();
        if (await db.LinkTags.AnyAsync(t =>
                t.EnvironmentId == access.EnvironmentId && t.TenantId == tenant.Id && t.NormalizedName == normalized,
                cancellationToken))
            throw new LinkConflictException("A tag with this name already exists.");
        var color = request.Color?.Trim();
        if (!string.IsNullOrEmpty(color) &&
            (color.Length > 16 || color.Any(ch => !(Uri.IsHexDigit(ch) || ch == '#'))))
            throw new LinkValidationException(["Tag color is invalid."]);

        var tag = new LinkTagRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            TenantId = tenant.Id,
            Name = name,
            NormalizedName = normalized,
            Color = string.IsNullOrEmpty(color) ? null : color,
            CreatedUtc = DateTime.UtcNow,
        };
        db.LinkTags.Add(tag);
        await db.SaveChangesAsync(cancellationToken);
        return new LinkTagDto(tag.Id, tag.EnvironmentId, tag.TenantId, tag.Name, tag.Color);
    }

    public async Task DeleteTagAsync(LinkAccessContext access, Guid tagId, CancellationToken cancellationToken)
    {
        var query = db.LinkTags.AsNoTracking().Where(t => t.Id == tagId && t.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
        {
            var tenantId = access.TenantId ?? Guid.Empty;
            query = query.Where(t => t.TenantId == tenantId);
        }

        var tag = await query.FirstOrDefaultAsync(cancellationToken) ?? throw new LinkNotFoundException("Tag was not found.");
        if (await db.LinkTagMappings.AnyAsync(m => m.TagId == tagId, cancellationToken))
            throw new LinkConflictException("Tag is in use by links.", "tag_in_use");
        var entity = await db.LinkTags.FirstAsync(t => t.Id == tagId, cancellationToken);
        db.LinkTags.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<LinkCategoryRecord> FindCategoryAsync(LinkAccessContext access, Guid categoryId, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkCategories.Where(c =>
            c.Id == categoryId && c.EnvironmentId == access.EnvironmentId && c.DeletedUtc == null);
        if (access.IsTenantScoped)
        {
            var tenantId = access.TenantId ?? Guid.Empty;
            query = query.Where(c => c.TenantId == tenantId);
        }

        return await query.FirstOrDefaultAsync(cancellationToken) ?? throw new LinkNotFoundException("Category was not found.");
    }

    private static string NormalizeName(string? input, int maxLength, string label)
    {
        var value = input?.Trim() ?? string.Empty;
        if (value.Length is 0 || value.Length > maxLength || value.Any(char.IsControl))
            throw new LinkValidationException([$"{label} must be between 1 and {maxLength} characters."]);
        return value;
    }

    private static string? TrimOrNull(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var trimmed = value.Trim();
        if (trimmed.Length > maxLength || trimmed.Any(char.IsControl))
            throw new LinkValidationException([$"Value must be at most {maxLength} characters."]);
        return trimmed;
    }
}
