using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Release;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Release;

public sealed class PublishApprovalService(TaraDbContext db)
{
    public async Task<PublishApprovalDto> CreateAsync(
        Guid environmentId,
        string requestedBy,
        CancellationToken cancellationToken)
    {
        if (!await db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }

        var entity = new PublishApprovalRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = environmentId,
            RequestedBy = requestedBy.Trim(),
            CreatedUtc = DateTime.UtcNow,
        };
        db.PublishApprovals.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public async Task<bool> TryConsumeAsync(Guid approvalId, Guid environmentId, CancellationToken cancellationToken)
    {
        var entity = await db.PublishApprovals.FirstOrDefaultAsync(
            a => a.Id == approvalId && a.EnvironmentId == environmentId,
            cancellationToken);
        if (entity is null || entity.ConsumedUtc is not null)
        {
            return false;
        }

        entity.ConsumedUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<PublishApprovalDto>> ListAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        return await db.PublishApprovals.AsNoTracking()
            .Where(a => a.EnvironmentId == environmentId)
            .OrderByDescending(a => a.CreatedUtc)
            .Take(20)
            .Select(a => new PublishApprovalDto(a.Id, a.EnvironmentId, a.CreatedUtc, a.ConsumedUtc))
            .ToListAsync(cancellationToken);
    }

    private static PublishApprovalDto Map(PublishApprovalRecord entity) =>
        new(entity.Id, entity.EnvironmentId, entity.CreatedUtc, entity.ConsumedUtc);
}