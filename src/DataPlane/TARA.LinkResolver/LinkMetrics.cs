using System.Diagnostics.Metrics;
using TARA.Telemetry;

namespace TARA.LinkResolver;

public sealed class LinkMetrics : IDisposable
{
    private readonly Meter _meter = new(TaraMeters.Link);
    public Counter<long> RequestsTotal { get; }
    public Counter<long> RedirectsTotal { get; }
    public Counter<long> ErrorsTotal { get; }
    public Histogram<double> ResolutionDuration { get; }
    public Counter<long> CacheHitsTotal { get; }
    public Counter<long> CacheMissesTotal { get; }
    public Counter<long> ExpiredRequestsTotal { get; }
    public Counter<long> RateLimitedTotal { get; }
    public Counter<long> SecurityBlockedTotal { get; }
    public UpDownCounter<long> AnalyticsQueueDepth { get; }
    public Counter<long> AnalyticsEventsDroppedTotal { get; }
    public Counter<long> UsageConsumedTotal { get; }
    public Counter<long> UsageRejectedTotal { get; }
    public Counter<long> PasswordChallengesTotal { get; }
    public Counter<long> PasswordVerifyFailuresTotal { get; }
    public Counter<long> RateLimitBackendFailuresTotal { get; }
    public Counter<long> RoutingDecisionsTotal { get; }
    public Counter<long> NoDestinationTotal { get; }

    public LinkMetrics()
    {
        RequestsTotal = _meter.CreateCounter<long>("tara_link_requests_total");
        RedirectsTotal = _meter.CreateCounter<long>("tara_link_redirects_total");
        ErrorsTotal = _meter.CreateCounter<long>("tara_link_errors_total");
        ResolutionDuration = _meter.CreateHistogram<double>("tara_link_resolution_duration", unit: "ms");
        CacheHitsTotal = _meter.CreateCounter<long>("tara_link_cache_hits_total");
        CacheMissesTotal = _meter.CreateCounter<long>("tara_link_cache_misses_total");
        ExpiredRequestsTotal = _meter.CreateCounter<long>("tara_link_expired_requests_total");
        RateLimitedTotal = _meter.CreateCounter<long>("tara_link_rate_limited_total");
        SecurityBlockedTotal = _meter.CreateCounter<long>("tara_link_security_blocked_total");
        AnalyticsQueueDepth = _meter.CreateUpDownCounter<long>("tara_link_analytics_queue_depth");
        AnalyticsEventsDroppedTotal = _meter.CreateCounter<long>("tara_link_analytics_events_dropped_total");
        UsageConsumedTotal = _meter.CreateCounter<long>("tara_link_usage_consumed_total");
        UsageRejectedTotal = _meter.CreateCounter<long>("tara_link_usage_rejected_total");
        PasswordChallengesTotal = _meter.CreateCounter<long>("tara_link_password_challenges_total");
        PasswordVerifyFailuresTotal = _meter.CreateCounter<long>("tara_link_password_verify_failures_total");
        RateLimitBackendFailuresTotal = _meter.CreateCounter<long>("tara_link_rate_limit_backend_failures_total");
        RoutingDecisionsTotal = _meter.CreateCounter<long>("tara_link_routing_decisions_total");
        NoDestinationTotal = _meter.CreateCounter<long>("tara_link_no_destination_total");
    }

    public void Dispose() => _meter.Dispose();
}
