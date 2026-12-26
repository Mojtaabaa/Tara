namespace TARA.Persistence.Entities;

public sealed class ErrorLogRecord
{
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public string Message { get; set; } = string.Empty;

    public string? ExceptionType { get; set; }

    public string? StackTrace { get; set; }

    public string? RequestPath { get; set; }

    public string? HttpMethod { get; set; }

    public int? StatusCode { get; set; }

    public string? UserName { get; set; }

    public string? TraceId { get; set; }

    public DateTime AtUtc { get; set; }
}