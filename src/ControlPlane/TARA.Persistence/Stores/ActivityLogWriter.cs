using TARA.Application.Abstractions;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Stores;

public sealed class ActivityLogWriter(TaraDbContext db) : IActivityLogWriter
{
    private const int JsonMax = 8000;

    public async Task AppendAsync(
        string actor,
        string action,
        string? resourceType,
        string? resourceId,
        string? beforeJson,
        string? afterJson,
        string? detail,
        string outcome,
        string? traceId,
        CancellationToken cancellationToken = default)
    {
        db.ActivityLogs.Add(new ActivityLogRecord
        {
            Actor = Truncate(actor, 128),
            Action = Truncate(action, 256),
            ResourceType = Truncate(resourceType, 64),
            ResourceId = Truncate(resourceId, 128),
            BeforeJson = Truncate(beforeJson, JsonMax),
            AfterJson = Truncate(afterJson, JsonMax),
            Detail = Truncate(detail, JsonMax),
            Outcome = Truncate(outcome, 32),
            TraceId = Truncate(traceId, 64),
            AtUtc = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string? Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
            return value;
        return value.Length <= max ? value : value[..max];
    }
}