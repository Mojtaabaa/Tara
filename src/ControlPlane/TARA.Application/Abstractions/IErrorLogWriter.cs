namespace TARA.Application.Abstractions;

public interface IErrorLogWriter
{
    Task<Guid> LogAsync(
        string message,
        string? exceptionType,
        string? stackTrace,
        string? requestPath,
        string? httpMethod,
        int? statusCode,
        string? userName,
        string? traceId,
        CancellationToken cancellationToken = default);
}