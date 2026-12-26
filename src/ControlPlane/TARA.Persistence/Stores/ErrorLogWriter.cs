using TARA.Application.Abstractions;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Stores;

public sealed class ErrorLogWriter(TaraDbContext db) : IErrorLogWriter
{
    public async Task<Guid> LogAsync(
        string message,
        string? exceptionType,
        string? stackTrace,
        string? requestPath,
        string? httpMethod,
        int? statusCode,
        string? userName,
        string? traceId,
        CancellationToken cancellationToken = default)
    {
        var publicId = Guid.NewGuid();
        db.ErrorLogs.Add(new ErrorLogRecord
        {
            PublicId = publicId,
            Message = message.Length > 2000 ? message[..2000] : message,
            ExceptionType = exceptionType?.Length > 256 ? exceptionType[..256] : exceptionType,
            StackTrace = stackTrace,
            RequestPath = requestPath?.Length > 512 ? requestPath[..512] : requestPath,
            HttpMethod = httpMethod?.Length > 16 ? httpMethod[..16] : httpMethod,
            StatusCode = statusCode,
            UserName = userName?.Length > 128 ? userName[..128] : userName,
            TraceId = traceId?.Length > 64 ? traceId[..64] : traceId,
            AtUtc = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);
        return publicId;
    }
}