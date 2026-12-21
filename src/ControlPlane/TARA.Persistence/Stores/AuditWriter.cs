using TARA.Application.Abstractions;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Stores;

public sealed class AuditWriter(TaraDbContext db) : IAuditWriter
{
    public async Task AppendAsync(
        string actor,
        string action,
        string? targetId,
        string outcome,
        string? traceId,
        CancellationToken cancellationToken = default)
    {
        db.AuditLogs.Add(new AuditLogRecord
        {
            Actor = actor,
            Action = action,
            TargetId = targetId,
            Outcome = outcome,
            TraceId = traceId,
            AtUtc = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}