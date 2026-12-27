using TARA.Application.Abstractions;
using TARA.Common.Security;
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
            Actor = Truncate(SensitiveDataRedactor.RedactText(actor), 128) ?? string.Empty,
            Action = Truncate(SensitiveDataRedactor.RedactText(action), 256) ?? string.Empty,
            ResourceType = Truncate(SensitiveDataRedactor.RedactText(resourceType), 64),
            ResourceId = Truncate(SensitiveDataRedactor.RedactText(resourceId), 128),
            BeforeJson = Truncate(SensitiveDataRedactor.RedactJson(beforeJson), JsonMax),
            AfterJson = Truncate(SensitiveDataRedactor.RedactJson(afterJson), JsonMax),
            Detail = Truncate(SensitiveDataRedactor.RedactText(detail), JsonMax),
            Outcome = Truncate(outcome, 32) ?? string.Empty,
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
