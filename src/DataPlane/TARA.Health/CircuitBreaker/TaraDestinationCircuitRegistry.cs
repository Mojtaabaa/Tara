using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace TARA.Health.CircuitBreaker;

public sealed class TaraDestinationCircuitRegistry(IOptions<TaraCircuitBreakerOptions> options)
{
    private readonly ConcurrentDictionary<string, CircuitEntry> _entries = new(StringComparer.Ordinal);

    public bool IsOpen(string destinationId)
    {
        if (!options.Value.Enabled)
        {
            return false;
        }

        if (!_entries.TryGetValue(destinationId, out var entry))
        {
            return false;
        }

        if (entry.OpenUntilUtc is null)
        {
            return false;
        }

        if (DateTime.UtcNow >= entry.OpenUntilUtc.Value)
        {
            return false;
        }

        return true;
    }

    public void RecordSuccess(string destinationId)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        _entries.AddOrUpdate(
            destinationId,
            _ => new CircuitEntry(0, null),
            (_, existing) => new CircuitEntry(0, null));
    }

    public void RecordFailure(string destinationId)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        var threshold = Math.Max(1, options.Value.FailureThreshold);
        var cooldown = TimeSpan.FromSeconds(Math.Max(1, options.Value.CooldownSeconds));

        _entries.AddOrUpdate(
            destinationId,
            _ => CreateAfterFailure(1, threshold, cooldown),
            (_, existing) =>
            {
                var failures = existing.ConsecutiveFailures + 1;
                return CreateAfterFailure(failures, threshold, cooldown);
            });
    }

    private static CircuitEntry CreateAfterFailure(int failures, int threshold, TimeSpan cooldown)
    {
        if (failures >= threshold)
        {
            return new CircuitEntry(failures, DateTime.UtcNow.Add(cooldown));
        }

        return new CircuitEntry(failures, null);
    }

    private sealed record CircuitEntry(int ConsecutiveFailures, DateTime? OpenUntilUtc);
}