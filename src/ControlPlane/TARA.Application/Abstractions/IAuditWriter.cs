namespace TARA.Application.Abstractions;

public interface IAuditWriter
{
    Task AppendAsync(
        string actor,
        string action,
        string? targetId,
        string outcome,
        string? traceId,
        CancellationToken cancellationToken = default);
}