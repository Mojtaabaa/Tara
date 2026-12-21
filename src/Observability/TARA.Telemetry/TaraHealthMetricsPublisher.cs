using System.Diagnostics.Metrics;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TARA.Telemetry;

public sealed class TaraHealthMetricsPublisher : IHealthCheckPublisher
{
    private readonly Counter<long> _checks;

    public TaraHealthMetricsPublisher(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(TaraMeters.Health);
        _checks = meter.CreateCounter<long>("tara.health.checks");
    }

    public Task PublishAsync(HealthReport report, CancellationToken cancellationToken)
    {
        foreach (var (name, entry) in report.Entries)
        {
            _checks.Add(
                1,
                new KeyValuePair<string, object?>("check", name),
                new KeyValuePair<string, object?>("status", entry.Status.ToString()));
        }

        return Task.CompletedTask;
    }
}