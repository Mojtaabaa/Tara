namespace TARA.Application.Abstractions;

public interface IOutboxWriter
{
    Task EnqueueAsync(string eventType, string payloadJson, CancellationToken cancellationToken = default);
}