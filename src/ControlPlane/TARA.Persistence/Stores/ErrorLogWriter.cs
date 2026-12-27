using TARA.Application.Abstractions;
using TARA.Common.Security;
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
        var safeMessage = SensitiveDataRedactor.RedactText(message) ?? string.Empty;
        var safePath = SensitiveDataRedactor.RedactUrl(requestPath);
        db.ErrorLogs.Add(new ErrorLogRecord
        {
            PublicId = publicId,
            Message = safeMessage.Length > 2000 ? safeMessage[..2000] : safeMessage,
            ExceptionType = exceptionType?.Length > 256 ? exceptionType[..256] : exceptionType,
            StackTrace = SensitiveDataRedactor.RedactText(stackTrace),
            RequestPath = safePath?.Length > 512 ? safePath[..512] : safePath,
            HttpMethod = httpMethod?.Length > 16 ? httpMethod[..16] : httpMethod,
            StatusCode = statusCode,
            UserName = SensitiveDataRedactor.RedactText(userName),
            TraceId = traceId?.Length > 64 ? traceId[..64] : traceId,
            AtUtc = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);
        return publicId;
    }
}
