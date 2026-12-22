using System.Collections.Concurrent;
using TARA.Contracts.Intelligence;
using TARA.Intelligence;

namespace TARA.Balancing;

public sealed class IntelligenceRuntimeStore
{
    private readonly ConcurrentDictionary<string, DestinationResourceSnapshot> _resources = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _bundleGate = new();
    private IntelligenceRuntimeBundleDto _bundle = DefaultBundle();
    private DateTime _lastAdjustmentUtc = DateTime.MinValue;
    private readonly ConcurrentDictionary<string, int> _shadowEffectiveWeights = new(StringComparer.OrdinalIgnoreCase);

    public void ApplyBundle(IntelligenceRuntimeBundleDto bundle)
    {
        lock (_bundleGate)
        {
            _bundle = bundle;
        }
    }

    public IntelligenceSettingsDto Settings
    {
        get
        {
            lock (_bundleGate)
            {
                return _bundle.Settings;
            }
        }
    }

    public void ReportResource(DestinationResourceMetricDto metric)
    {
        var key = Key(metric.ClusterId, metric.DestinationId);
        _resources[key] = new DestinationResourceSnapshot(metric.CpuPercent, metric.MemoryPercent, metric.ObservedUtc);
    }

    public bool TryGetOverride(string clusterId, string destinationId, out int weight)
    {
        weight = 0;
        IntelligenceManualOverrideDto[] overrides;
        lock (_bundleGate)
        {
            overrides = _bundle.Overrides.ToArray();
        }

        var now = DateTime.UtcNow;
        foreach (var o in overrides)
        {
            if (!string.Equals(o.ClusterId, clusterId, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(o.DestinationId, destinationId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (o.ExpiresUtc is not null && o.ExpiresUtc <= now)
            {
                continue;
            }

            weight = o.Weight;
            return true;
        }

        return false;
    }

    public int ResolveAdaptiveWeight(
        string clusterId,
        string destinationId,
        int baselineWeight,
        double destinationLatencyMs,
        double clusterMedianLatencyMs)
    {
        var settings = Settings;
        if (TryGetOverride(clusterId, destinationId, out var manual))
        {
            return AdaptiveWeightEngine.ComputeEffectiveWeight(
                baselineWeight,
                destinationLatencyMs,
                clusterMedianLatencyMs,
                settings.MinWeight,
                settings.MaxWeight,
                settings.KillSwitchActive,
                manual);
        }

        if (!settings.AdaptiveEnabled)
        {
            return baselineWeight;
        }

        var now = DateTime.UtcNow;
        if (settings.CooldownSeconds > 0 &&
            _lastAdjustmentUtc != DateTime.MinValue &&
            now - _lastAdjustmentUtc < TimeSpan.FromSeconds(settings.CooldownSeconds))
        {
            var cachedKey = Key(clusterId, destinationId);
            if (_shadowEffectiveWeights.TryGetValue(cachedKey, out var cached))
            {
                return cached;
            }
        }

        var effective = AdaptiveWeightEngine.ComputeEffectiveWeight(
            baselineWeight,
            destinationLatencyMs,
            clusterMedianLatencyMs,
            settings.MinWeight,
            settings.MaxWeight,
            settings.KillSwitchActive,
            manualOverrideWeight: null);

        if (settings.ShadowMode)
        {
            _shadowEffectiveWeights[Key(clusterId, destinationId)] = effective;
            return baselineWeight;
        }

        _lastAdjustmentUtc = now;
        _shadowEffectiveWeights[Key(clusterId, destinationId)] = effective;
        return effective;
    }

    public bool TryPickResourceIndex(
        string clusterId,
        IReadOnlyList<string> destinationIds,
        out int index)
    {
        index = -1;
        var settings = Settings;
        if (!settings.ResourceRoutingEnabled || settings.KillSwitchActive)
        {
            return false;
        }

        var staleAfter = TimeSpan.FromSeconds(Math.Max(5, settings.MetricStaleSeconds));
        var now = DateTime.UtcNow;
        var scores = new List<double>(destinationIds.Count);
        var fresh = new List<bool>(destinationIds.Count);
        foreach (var destinationId in destinationIds)
        {
            if (_resources.TryGetValue(Key(clusterId, destinationId), out var snap))
            {
                var isFresh = ResourceRoutingEngine.IsMetricFresh(snap.ObservedUtc, now, staleAfter);
                fresh.Add(isFresh);
                scores.Add(ResourceRoutingEngine.Score(snap.CpuPercent, snap.MemoryPercent));
            }
            else
            {
                fresh.Add(false);
                scores.Add(double.MaxValue);
            }
        }

        index = ResourceRoutingEngine.PickIndexByScore(scores, useStaleFallback: true, fresh);
        return index >= 0;
    }

    private static string Key(string clusterId, string destinationId) => $"{clusterId}/{destinationId}";

    private static IntelligenceRuntimeBundleDto DefaultBundle() =>
        new(
            new IntelligenceSettingsDto(
                Guid.Empty,
                AdaptiveEnabled: false,
                ShadowMode: true,
                KillSwitchActive: false,
                ResourceRoutingEnabled: false,
                MinWeight: 1,
                MaxWeight: 100,
                CooldownSeconds: 15,
                MetricStaleSeconds: 60,
                AnomalyZScoreThreshold: 3),
            Array.Empty<IntelligenceManualOverrideDto>());

    private readonly record struct DestinationResourceSnapshot(double CpuPercent, double MemoryPercent, DateTime ObservedUtc);
}