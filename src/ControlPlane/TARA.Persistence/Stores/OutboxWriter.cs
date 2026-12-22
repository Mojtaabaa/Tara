using TARA.Application.Abstractions;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Stores;

public sealed class OutboxWriter(TaraDbContext db) : IOutboxWriter
{
    public async Task EnqueueAsync(string eventType, string payloadJson, CancellationToken cancellationToken = default)
    {
        db.Outbox.Add(new OutboxRecord
        {
            EventId = Guid.NewGuid(),
            EventType = eventType,
            Payload = payloadJson,
            Attempts = 0,
            NextAttemptUtc = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}