using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Contracts;
using TARA.Contracts.Security;
using TARA.Persistence;
using TARA.Persistence.Entities;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/environments")]
public sealed class EnvironmentsController(TaraDbContext db, IAppCache? cache = null) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<EnvironmentSummary>>> ListAsync(CancellationToken cancellationToken)
    {
        if (cache is not { Enabled: true })
            return Ok(await LoadEnvironmentsAsync(cancellationToken));

        var items = await cache.GetOrCreateAsync(
            "environments:list",
            _ => LoadEnvironmentsAsync(cancellationToken),
            new CacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1),
                Tags = [CacheTags.Environments],
            },
            cancellationToken);

        return Ok(items ?? []);
    }

    private async Task<List<EnvironmentSummary>> LoadEnvironmentsAsync(CancellationToken cancellationToken) =>
        await db.Environments
            .AsNoTracking()
            .OrderBy(e => e.Name)
            .Select(e => new EnvironmentSummary(e.Id, e.Name, e.IsProduction))
            .ToListAsync(cancellationToken);

    [HttpPost]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(typeof(EnvironmentSummary), StatusCodes.Status201Created)]
    public async Task<ActionResult<EnvironmentSummary>> CreateAsync(
        [FromBody] CreateEnvironmentRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new { title = "Environment name is required." });
        }

        var name = request.Name.Trim();
        if (await db.Environments.AnyAsync(e => e.Name == name, cancellationToken))
        {
            return Conflict(new { title = $"Environment '{name}' already exists." });
        }

        var entity = new EnvironmentRecord
        {
            Id = Guid.NewGuid(),
            Name = name,
            IsProduction = request.IsProduction,
        };

        db.Environments.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        InvalidateEnvironments();
        var summary = new EnvironmentSummary(entity.Id, entity.Name, entity.IsProduction);
        return StatusCode(StatusCodes.Status201Created, summary);
    }

    [HttpPatch("{environmentId:guid}")]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(typeof(EnvironmentSummary), StatusCodes.Status200OK)]
    public async Task<ActionResult<EnvironmentSummary>> PatchAsync(
        Guid environmentId,
        [FromBody] PatchEnvironmentRequest request,
        CancellationToken cancellationToken)
    {
        var entity = await db.Environments.FirstOrDefaultAsync(e => e.Id == environmentId, cancellationToken);
        if (entity is null)
        {
            return NotFound(new { title = $"Environment '{environmentId}' was not found." });
        }

        if (request.IsProduction is { } production)
        {
            entity.IsProduction = production;
        }

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            var name = request.Name.Trim();
            if (await db.Environments.AnyAsync(
                    e => e.Id != environmentId && e.Name == name,
                    cancellationToken))
            {
                return Conflict(new { title = $"Environment '{name}' already exists." });
            }

            entity.Name = name;
        }

        await db.SaveChangesAsync(cancellationToken);
        InvalidateEnvironments();
        return Ok(new EnvironmentSummary(entity.Id, entity.Name, entity.IsProduction));
    }

    [HttpDelete("{environmentId:guid}")]
    [Authorize(Policy = TaraPolicies.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteAsync(
        Guid environmentId,
        [FromQuery] bool cascade = false,
        CancellationToken cancellationToken = default)
    {
        var entity = await db.Environments.FirstOrDefaultAsync(e => e.Id == environmentId, cancellationToken);
        if (entity is null)
        {
            return NotFound(new { title = $"Environment '{environmentId}' was not found." });
        }

        if (await db.Environments.CountAsync(cancellationToken) <= 1)
        {
            return Conflict(new { title = "At least one environment must remain." });
        }

        var dependencies = await CountDependenciesAsync(environmentId, cancellationToken);
        if (dependencies.HasAny && !cascade)
        {
            return Conflict(new
            {
                title = "Environment has dependent configuration.",
                detail = "Remove dependents or confirm cascade delete.",
                dependencies,
            });
        }

        db.Environments.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);
        InvalidateEnvironments();
        if (cache is { Enabled: true })
        {
            cache.RemoveByTag(CacheTags.Environment(environmentId));
            cache.RemoveByTag(CacheTags.EnvironmentClusters(environmentId));
            cache.RemoveByTag(CacheTags.EnvironmentRoutes(environmentId));
            cache.RemoveByTag(CacheTags.EnvironmentHealth(environmentId));
            cache.RemoveByTag(CacheTags.EnvironmentAnalytics(environmentId));
        }
        return NoContent();
    }

    private void InvalidateEnvironments()
    {
        if (cache is { Enabled: true })
            cache.RemoveByTag(CacheTags.Environments);
    }

    private async Task<EnvironmentDependencyCounts> CountDependenciesAsync(
        Guid environmentId,
        CancellationToken cancellationToken) =>
        new(
            await db.Clusters.CountAsync(c => c.EnvironmentId == environmentId, cancellationToken),
            await db.Routes.CountAsync(r => r.EnvironmentId == environmentId, cancellationToken),
            await db.ProxyNodes.CountAsync(n => n.EnvironmentId == environmentId, cancellationToken),
            await db.ConfigurationVersions.CountAsync(v => v.EnvironmentId == environmentId, cancellationToken),
            await db.ReleasePolicies.CountAsync(r => r.EnvironmentId == environmentId, cancellationToken),
            await db.LinkDomains.CountAsync(d => d.EnvironmentId == environmentId, cancellationToken),
            await db.Links.CountAsync(l => l.EnvironmentId == environmentId, cancellationToken));
}

public sealed record EnvironmentSummary(Guid Id, string Name, bool IsProduction);
public sealed record CreateEnvironmentRequest(string Name, bool IsProduction = false);
public sealed record PatchEnvironmentRequest(string? Name, bool? IsProduction);

public sealed record EnvironmentDependencyCounts(
    int Clusters,
    int Routes,
    int Nodes,
    int ConfigurationVersions,
    int ReleasePolicies,
    int LinkDomains = 0,
    int Links = 0)
{
    public bool HasAny =>
        Clusters > 0 || Routes > 0 || Nodes > 0 || ConfigurationVersions > 0 || ReleasePolicies > 0 ||
        LinkDomains > 0 || Links > 0;
}