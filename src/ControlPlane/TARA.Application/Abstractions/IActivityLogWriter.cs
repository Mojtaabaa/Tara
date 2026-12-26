namespace TARA.Application.Abstractions;

public interface IActivityLogWriter
{
    Task AppendAsync(
        string actor,
        string action,
        string? resourceType,
        string? resourceId,
        string? beforeJson,
        string? afterJson,
        string? detail,
        string outcome,
        string? traceId,
        CancellationToken cancellationToken = default);
}