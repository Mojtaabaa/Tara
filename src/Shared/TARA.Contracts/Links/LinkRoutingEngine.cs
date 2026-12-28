using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace TARA.Contracts.Links;

public sealed class LinkRoutingContext
{
    public Guid EnvironmentId { get; init; }
    public DateTime UtcNow { get; init; } = DateTime.UtcNow;
    public string? Country { get; init; }
    public string? Region { get; init; }
    public string? Language { get; init; }
    public string? Device { get; init; }
    public string? Browser { get; init; }
    public string? OperatingSystem { get; init; }
    public string? UserAgent { get; init; }
    public string? IpAddress { get; init; }
    public bool TrustedNetwork { get; init; }
    public string? ReferrerDomain { get; init; }
    public string? VisitorKey { get; init; }
    public string? CorrelationId { get; init; }
    public IReadOnlyDictionary<string, string> Query { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, string> Headers { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<Guid, string>? HealthOverrides { get; init; }
}

public interface ILinkRoutingSelectionState
{
    int NextRoundRobin(Guid linkId, int count);
    int NextWeightedRoundRobin(Guid linkId, IReadOnlyList<int> weights);
    int NextRandom(int exclusiveMax);
}

/// <summary>No-side-effect state for simulator/preview.</summary>
public sealed class StatelessLinkRoutingSelectionState : ILinkRoutingSelectionState
{
    public int NextRoundRobin(Guid linkId, int count) => count <= 0 ? 0 : 0;
    public int NextWeightedRoundRobin(Guid linkId, IReadOnlyList<int> weights)
    {
        if (weights.Count == 0) return 0;
        var best = 0;
        for (var i = 1; i < weights.Count; i++)
            if (weights[i] > weights[best]) best = i;
        return best;
    }
    public int NextRandom(int exclusiveMax) => exclusiveMax <= 0 ? 0 : 0;
}

/// <summary>Thread-safe per-node round-robin, smooth weighted round-robin and RNG state.</summary>
public sealed class InMemoryLinkRoutingSelectionState : ILinkRoutingSelectionState
{
    private readonly ConcurrentDictionary<Guid, long> _rr = new();
    private readonly ConcurrentDictionary<Guid, WrrState> _wrr = new();

    public int NextRoundRobin(Guid linkId, int count)
    {
        if (count <= 0) return 0;
        var next = _rr.AddOrUpdate(linkId, 0, (_, current) => unchecked(current + 1));
        return (int)(next % count);
    }

    public int NextWeightedRoundRobin(Guid linkId, IReadOnlyList<int> weights)
    {
        if (weights.Count == 0) return 0;
        var state = _wrr.GetOrAdd(linkId, _ => new WrrState());
        lock (state)
        {
            if (state.Weights is null || state.Weights.Length != weights.Count ||
                !state.Weights.SequenceEqual(weights))
            {
                state.Weights = weights.ToArray();
                state.Current = new long[weights.Count];
            }

            var total = 0L;
            var best = 0;
            for (var i = 0; i < weights.Count; i++)
            {
                var weight = Math.Max(0, weights[i]);
                state.Current[i] += weight;
                total += weight;
                if (state.Current[i] > state.Current[best]) best = i;
            }
            state.Current[best] -= total > 0 ? total : 0;
            return best;
        }
    }

    public int NextRandom(int exclusiveMax) =>
        exclusiveMax <= 1 ? 0 : Random.Shared.Next(exclusiveMax);

    private sealed class WrrState
    {
        public int[]? Weights;
        public long[] Current = [];
    }
}

public sealed record LinkRoutingDestinationDecision(
    LinkResolverDestination Destination,
    string TargetUrl,
    string Name,
    string EffectiveHealth,
    string DecisionReason);

public sealed record LinkRoutingDecision(
    LinkRoutingDestinationDecision? Selected,
    Guid? AppliedRuleId,
    string? AppliedRuleName,
    Guid? ExperimentId,
    Guid? VariantId,
    string DecisionReason,
    string? FallbackReason,
    string? WeightDecision,
    string? HealthDecision,
    IReadOnlyList<LinkRuleEvaluationDto> RuleEvaluations,
    IReadOnlyList<LinkDestinationDecisionDto> DestinationDecisions);

/// <summary>
/// Pure declarative routing engine shared by Management simulator and Data Plane resolver.
/// No dynamic code/expressions/regex; deterministic rule ordering; all evaluation is side-effect free.
/// </summary>
public static class LinkRoutingEngine
{
    public static LinkRoutingDecision Evaluate(
        LinkResolverDocument document,
        LinkResolverLink link,
        LinkRoutingContext context,
        ILinkRoutingSelectionState? state = null,
        string? policyVersionOverride = null)
    {
        state ??= new StatelessLinkRoutingSelectionState();
        var now = context.UtcNow;
        var policy = link.RoutingPolicy;
        var algorithm = LinkRoutingAlgorithms.Normalize(policy?.Algorithm ?? LinkRoutingAlgorithms.Priority);
        var healthAware = policy?.HealthAware == true || string.Equals(algorithm, LinkRoutingAlgorithms.HealthAware, StringComparison.OrdinalIgnoreCase);
        var requireHealthy = policy?.RequireHealthy == true;

        var destinations = link.Destinations is { Count: > 0 }
            ? link.Destinations.ToList()
            : [new LinkResolverDestination(
                link.Id,
                "Primary",
                link.DestinationUrl,
                0,
                100,
                link.IsEnabled,
                true,
                false,
                true,
                link.ValidFromUtc,
                link.ValidUntilUtc,
                false)];

        var evaluations = new List<LinkDestinationDecisionDto>(destinations.Count);
        var eligibleById = new Dictionary<Guid, LinkResolverDestination>();
        var healthStatusById = new Dictionary<Guid, string>();

        foreach (var destination in destinations)
        {
            var healthStatus = EffectiveHealth(destination, context, now, out var isStale);
            healthStatusById[destination.Id] = healthStatus;
            var (eligible, exclusionReason) = EvaluateDestinationEligibility(destination, now, healthStatus, healthAware, requireHealthy, isStale);
            evaluations.Add(new LinkDestinationDecisionDto(
                destination.Id,
                destination.Name,
                eligible,
                exclusionReason,
                destination.Priority,
                destination.Weight,
                healthStatus));
            if (eligible)
                eligibleById[destination.Id] = destination;
        }

        var primaryCandidates = evaluations
            .Where(e => e.Eligible && !destinations.First(d => d.Id == e.DestinationId).IsFallback)
            .Select(e => destinations.First(d => d.Id == e.DestinationId))
            .OrderBy(d => d.Priority)
            .ThenBy(d => d.Id.ToString("N"), StringComparer.Ordinal)
            .ToList();
        var fallbackCandidates = evaluations
            .Where(e => e.Eligible && destinations.First(d => d.Id == e.DestinationId).IsFallback)
            .Select(e => destinations.First(d => d.Id == e.DestinationId))
            .OrderBy(d => d.Priority)
            .ThenBy(d => d.Id.ToString("N"), StringComparer.Ordinal)
            .ToList();

        var ruleEvaluations = new List<LinkRuleEvaluationDto>();
        if (policy?.Rules is { Count: > 0 })
        {
            foreach (var rule in policy.Rules
                         .OrderBy(r => r.Priority)
                         .ThenBy(r => r.Id.ToString("N"), StringComparer.Ordinal))
            {
                if (!rule.IsEnabled)
                {
                    ruleEvaluations.Add(new LinkRuleEvaluationDto(rule.Id, rule.Name, rule.Priority, false, false,
                        "rule_disabled", []));
                    continue;
                }

                var scheduleActive = (rule.StartUtc is null || rule.StartUtc <= now) &&
                                     (rule.EndUtc is null || now < rule.EndUtc);
                if (!scheduleActive)
                {
                    ruleEvaluations.Add(new LinkRuleEvaluationDto(rule.Id, rule.Name, rule.Priority, false, false,
                        "outside_schedule", []));
                    continue;
                }

                var conditionResult = EvaluateConditionTree(rule.Conditions, document, context, "root");
                if (!conditionResult.Matched)
                {
                    ruleEvaluations.Add(new LinkRuleEvaluationDto(rule.Id, rule.Name, rule.Priority, true, false,
                        "conditions_not_matched", conditionResult.Traces));
                    continue;
                }

                if (eligibleById.TryGetValue(rule.TargetDestinationId, out var target))
                {
                    if (destinations.First(d => d.Id == target.Id).IsFallback && primaryCandidates.Count > 0)
                    {
                        ruleEvaluations.Add(new LinkRuleEvaluationDto(rule.Id, rule.Name, rule.Priority, true, false,
                            "target_destination_unavailable", conditionResult.Traces));
                        continue;
                    }
                    ruleEvaluations.Add(new LinkRuleEvaluationDto(rule.Id, rule.Name, rule.Priority, true, true,
                        "matched", conditionResult.Traces));
                    return BuildSelected(link, target, healthStatusById[target.Id], "rule_match", rule.Id, rule.Name,
                        null, null, "rule_target", HealthDecision(healthAware, destinations, evaluations),
                        ruleEvaluations, evaluations);
                }

                ruleEvaluations.Add(new LinkRuleEvaluationDto(rule.Id, rule.Name, rule.Priority, true, false,
                    "target_destination_unavailable", conditionResult.Traces));
            }
        }

        // Active experiment after deterministic rules and before default algorithm.
        var experiment = policy?.Experiment;
        if (experiment is not null)
        {
            var experimentDecision = TrySelectExperiment(link, document, experiment, context, now, eligibleById,
                healthStatusById, healthAware, evaluations, ruleEvaluations, destinations);
            if (experimentDecision is not null)
                return experimentDecision;
        }

        var healthDecision = HealthDecision(healthAware, destinations, evaluations);

        if (primaryCandidates.Count > 0)
        {
            if (string.Equals(algorithm, LinkRoutingAlgorithms.Manual, StringComparison.OrdinalIgnoreCase))
            {
                if (policy?.ManualDestinationId is { } manualId && eligibleById.TryGetValue(manualId, out var manual))
                {
                    return BuildSelected(link, manual, healthStatusById[manual.Id], "manual_override", null, null,
                        null, null, $"manual:{manual.Id:N}", healthDecision, ruleEvaluations, evaluations);
                }
                var fallback = ChooseFallback(fallbackCandidates, healthStatusById);
                if (fallback is not null)
                {
                    return BuildSelected(link, fallback, healthStatusById[fallback.Id], "fallback", null, null,
                        null, null, "fallback_after_manual_unavailable", healthDecision, ruleEvaluations, evaluations)
                        with { FallbackReason = "manual_destination_unavailable" };
                }
                return BuildNoDestination(link, "no_destination", "manual_destination_unavailable", healthDecision,
                    ruleEvaluations, evaluations);
            }

            var selected = SelectByAlgorithm(link, algorithm, primaryCandidates, context, state, out var weightDecision);
            if (selected is not null)
            {
                return BuildSelected(link, selected, healthStatusById[selected.Id], "policy_algorithm", null, null,
                    null, null, weightDecision, healthDecision, ruleEvaluations, evaluations);
            }
        }

        var selectedFallback = ChooseFallback(fallbackCandidates, healthStatusById);
        if (selectedFallback is not null)
        {
            var fallbackReason = primaryCandidates.Count == 0
                ? (evaluations.Any(e => !e.Eligible && e.ExclusionReason is "health_unhealthy" or "health_unknown" or "health_disabled")
                    ? "all_primary_unhealthy_or_unknown"
                    : "no_eligible_primary")
                : "fallback_selected";
            return BuildSelected(link, selectedFallback, healthStatusById[selectedFallback.Id], "fallback", null, null,
                null, null, "fallback", healthDecision, ruleEvaluations, evaluations)
                with { FallbackReason = fallbackReason };
        }

        var noReason = evaluations.Any(e => !e.Eligible && e.ExclusionReason is "health_unhealthy" or "health_unknown" or "health_disabled")
            ? "all_destinations_unhealthy"
            : "no_eligible_destination";
        return BuildNoDestination(link, "no_destination", noReason, healthDecision, ruleEvaluations, evaluations);
    }

    private static LinkRoutingDecision? TrySelectExperiment(
        LinkResolverLink link,
        LinkResolverDocument document,
        LinkResolverExperiment experiment,
        LinkRoutingContext context,
        DateTime now,
        Dictionary<Guid, LinkResolverDestination> eligibleById,
        Dictionary<Guid, string> healthStatusById,
        bool healthAware,
        List<LinkDestinationDecisionDto> evaluations,
        List<LinkRuleEvaluationDto> ruleEvaluations,
        List<LinkResolverDestination> destinations)
    {
        if (experiment.Status == "Running" &&
            (experiment.StartUtc is null || experiment.StartUtc <= now) &&
            (experiment.EndUtc is null || now < experiment.EndUtc))
        {
            var eligibleVariants = experiment.Variants
                .Where(v => v.IsEnabled && v.Weight > 0 && eligibleById.ContainsKey(v.DestinationId) &&
                            IsVariantDestinationAllowed(eligibleById[v.DestinationId], destinations))
                .OrderBy(v => v.Id.ToString("N"), StringComparer.Ordinal)
                .ToList();
            if (eligibleVariants.Count > 0)
            {
                var chosenId = SelectWeightedByHash(
                    eligibleVariants.Select(v => (v.Id, v.Weight)).ToList(),
                    context.VisitorKey ?? context.IpAddress ?? "anonymous",
                    $"{experiment.Salt}:{experiment.Id:N}");
                var chosen = eligibleVariants.FirstOrDefault(v => v.Id == chosenId) ?? eligibleVariants[0];
                var destination = eligibleById[chosen.DestinationId];
                return BuildSelected(link, destination, healthStatusById[destination.Id], "experiment_variant",
                    null, null, experiment.Id, chosen.Id, $"experiment_weight:{chosen.Weight}",
                    HealthDecision(healthAware, destinations, evaluations), ruleEvaluations, evaluations);
            }
            return null;
        }

        if (experiment.Status == "Completed" && experiment.WinnerVariantId is { } winnerId)
        {
            var winner = experiment.Variants.FirstOrDefault(v => v.Id == winnerId && v.IsEnabled);
            if (winner is not null && eligibleById.TryGetValue(winner.DestinationId, out var destination) &&
                IsVariantDestinationAllowed(destination, destinations))
            {
                return BuildSelected(link, destination, healthStatusById[destination.Id], "experiment_winner",
                    null, null, experiment.Id, winner.Id, "manual_winner",
                    HealthDecision(healthAware, destinations, evaluations), ruleEvaluations, evaluations);
            }
        }

        return null;
    }

    private static bool IsVariantDestinationAllowed(LinkResolverDestination destination, List<LinkResolverDestination> all)
    {
        // Variant destinations must be primary/eligible; fallback destinations are handled only through failover.
        return !destination.IsFallback;
    }

    private static LinkResolverDestination? SelectByAlgorithm(
        LinkResolverLink link,
        string algorithm,
        List<LinkResolverDestination> candidates,
        LinkRoutingContext context,
        ILinkRoutingSelectionState state,
        out string? weightDecision)
    {
        weightDecision = null;
        if (string.Equals(algorithm, LinkRoutingAlgorithms.FirstMatch, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(algorithm, LinkRoutingAlgorithms.Priority, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(algorithm, LinkRoutingAlgorithms.TimeBased, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(algorithm, LinkRoutingAlgorithms.HealthAware, StringComparison.OrdinalIgnoreCase))
        {
            weightDecision = $"{algorithm.ToLowerInvariant()}:priority={candidates[0].Priority}";
            return candidates[0];
        }

        if (string.Equals(algorithm, LinkRoutingAlgorithms.RoundRobin, StringComparison.OrdinalIgnoreCase))
        {
            var index = Math.Abs(state.NextRoundRobin(link.Id, candidates.Count)) % candidates.Count;
            weightDecision = $"round_robin:index={index}";
            return candidates[index];
        }

        if (string.Equals(algorithm, LinkRoutingAlgorithms.WeightedRandom, StringComparison.OrdinalIgnoreCase))
        {
            var weights = candidates.Select(d => Math.Max(0, d.Weight)).ToList();
            var total = weights.Sum();
            if (total <= 0)
            {
                weightDecision = "weighted_random:zero_weights_priority_fallback";
                return candidates[0];
            }
            var roll = Math.Abs(state.NextRandom(total)) % total;
            var cumulative = 0;
            for (var i = 0; i < candidates.Count; i++)
            {
                cumulative += weights[i];
                if (roll < cumulative)
                {
                    weightDecision = $"weighted_random:roll={roll},total={total},weight={weights[i]}";
                    return candidates[i];
                }
            }
            return candidates[0];
        }

        if (string.Equals(algorithm, LinkRoutingAlgorithms.WeightedRoundRobin, StringComparison.OrdinalIgnoreCase))
        {
            var weights = candidates.Select(d => Math.Max(0, d.Weight)).ToList();
            var index = Math.Abs(state.NextWeightedRoundRobin(link.Id, weights)) % candidates.Count;
            weightDecision = $"weighted_round_robin:index={index},weight={weights[index]}";
            return candidates[index];
        }

        if (string.Equals(algorithm, LinkRoutingAlgorithms.ConsistentHash, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(algorithm, LinkRoutingAlgorithms.StableVisitor, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(context.VisitorKey))
            {
                weightDecision = "stable_hash:missing_visitor_key_priority_fallback";
                return candidates[0];
            }
            var weighted = candidates.Where(d => d.Weight > 0).ToList();
            if (weighted.Count == 0) weighted = candidates;
            LinkResolverDestination? best = null;
            var bestScore = double.NegativeInfinity;
            foreach (var destination in weighted)
            {
                var hash = SHA256.HashData(Encoding.UTF8.GetBytes(
                    $"{context.VisitorKey}|{link.Id:N}|{destination.Id:N}"));
                var value = BitConverter.ToUInt64(hash, 0) / (double)ulong.MaxValue;
                value = Math.Clamp(value, 1e-12, 1.0 - 1e-12);
                var score = Math.Max(1, destination.Weight) / -Math.Log(value);
                if (score > bestScore ||
                    (Math.Abs(score - bestScore) < double.Epsilon &&
                     string.CompareOrdinal(destination.Id.ToString("N"), best?.Id.ToString("N")) < 0))
                {
                    bestScore = score;
                    best = destination;
                }
            }
            weightDecision = $"rendezvous_hash:weight={best?.Weight}";
            return best ?? candidates[0];
        }

        if (string.Equals(algorithm, LinkRoutingAlgorithms.Percentage, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(context.VisitorKey))
            {
                weightDecision = "percentage:missing_visitor_key_priority_fallback";
                return candidates[0];
            }
            var weights = candidates.Select(d => Math.Max(0, d.Weight)).ToList();
            var total = weights.Sum();
            if (total <= 0)
            {
                weightDecision = "percentage:zero_weights_priority_fallback";
                return candidates[0];
            }
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{context.VisitorKey}|{link.Id:N}|percentage"));
            var bucket = (int)(BitConverter.ToUInt32(hash, 0) % (uint)total);
            var cumulative = 0;
            for (var i = 0; i < candidates.Count; i++)
            {
                cumulative += weights[i];
                if (bucket < cumulative)
                {
                    weightDecision = $"percentage:bucket={bucket},total={total},weight={weights[i]}";
                    return candidates[i];
                }
            }
            return candidates[0];
        }

        weightDecision = $"unknown_algorithm:{algorithm};priority_fallback";
        return candidates[0];
    }

    private static LinkResolverDestination? ChooseFallback(
        List<LinkResolverDestination> fallbackCandidates,
        Dictionary<Guid, string> healthStatusById) =>
        fallbackCandidates
            .OrderBy(d => d.Priority)
            .ThenBy(d => d.Id.ToString("N"), StringComparer.Ordinal)
            .FirstOrDefault();

    private static string HealthDecision(bool healthAware, List<LinkResolverDestination> destinations,
        List<LinkDestinationDecisionDto> evaluations)
    {
        if (!healthAware) return "health_aware=false";
        var healthy = evaluations.Count(e => e.HealthStatus == LinkHealthStatuses.Healthy && e.Eligible);
        var degraded = evaluations.Count(e => e.HealthStatus == LinkHealthStatuses.Degraded && e.Eligible);
        var excludedHealth = evaluations.Count(e => e.ExclusionReason is "health_unhealthy" or "health_unknown" or "health_disabled" or "health_stale");
        return $"health_aware=true;healthy={healthy};degraded={degraded};excluded={excludedHealth}";
    }

    private static string EffectiveHealth(LinkResolverDestination destination, LinkRoutingContext context, DateTime now, out bool isStale)
    {
        isStale = false;
        if (context.HealthOverrides is not null && context.HealthOverrides.TryGetValue(destination.Id, out var overrideStatus))
            return LinkHealthStatuses.Normalize(overrideStatus);
        if (destination.Health is null)
            return LinkHealthStatuses.Unknown;
        var status = LinkHealthStatuses.Normalize(destination.Health.Status);
        if (destination.Health.CheckedUtc is null)
            return LinkHealthStatuses.Unknown;
        var valid = destination.Health.ValidForSeconds > 0
            ? destination.Health.ValidForSeconds
            : 90;
        if (now > destination.Health.CheckedUtc.Value.AddSeconds(valid))
        {
            isStale = true;
            return LinkHealthStatuses.Unknown;
        }
        return status;
    }

    private static (bool Eligible, string? Reason) EvaluateDestinationEligibility(
        LinkResolverDestination destination,
        DateTime now,
        string healthStatus,
        bool healthAware,
        bool requireHealthy,
        bool isStale)
    {
        if (!destination.IsEnabled)
            return (false, "destination_disabled");
        if (destination.ValidFromUtc is { } from && now < from)
            return (false, "destination_not_started");
        if (destination.ValidUntilUtc is { } until && now >= until)
            return (false, "destination_expired");
        if (!string.IsNullOrWhiteSpace(destination.TargetUrl) is false)
            return (false, "destination_url_missing");
        if (healthAware && destination.HasHealthPolicy)
        {
            if (isStale)
                return (false, "health_stale");
            if (healthStatus == LinkHealthStatuses.Unhealthy)
                return (false, "health_unhealthy");
            if (healthStatus == LinkHealthStatuses.Disabled)
                return (false, "health_disabled");
            if (healthStatus is LinkHealthStatuses.Unknown)
                return (false, "health_unknown");
            if (requireHealthy && healthStatus != LinkHealthStatuses.Healthy)
                return (false, "health_not_healthy");
        }
        return (true, null);
    }

    private static LinkRoutingDecision BuildSelected(
        LinkResolverLink link,
        LinkResolverDestination destination,
        string healthStatus,
        string reason,
        Guid? ruleId,
        string? ruleName,
        Guid? experimentId,
        Guid? variantId,
        string? weightDecision,
        string? healthDecision,
        List<LinkRuleEvaluationDto> ruleEvaluations,
        List<LinkDestinationDecisionDto> evaluations) =>
        new(new LinkRoutingDestinationDecision(
                destination,
                destination.TargetUrl,
                destination.Name,
                healthStatus,
                reason),
            ruleId,
            ruleName,
            experimentId,
            variantId,
            reason,
            null,
            weightDecision,
            healthDecision,
            ruleEvaluations,
            evaluations);

    private static LinkRoutingDecision BuildNoDestination(
        LinkResolverLink link,
        string reason,
        string fallbackReason,
        string? healthDecision,
        List<LinkRuleEvaluationDto> ruleEvaluations,
        List<LinkDestinationDecisionDto> evaluations) =>
        new(null, null, null, null, null, reason, fallbackReason, null, healthDecision, ruleEvaluations, evaluations);

    public static (bool Matched, IReadOnlyList<LinkConditionEvaluationDto> Traces) EvaluateConditionTree(
        LinkRuleCondition? condition, LinkResolverDocument document, LinkRoutingContext context, string path)
    {
        var trace = EvaluateCondition(condition, document, context, path);
        return (trace.Matched, [trace]);
    }

    private static LinkConditionEvaluationDto EvaluateCondition(
        LinkRuleCondition? node,
        LinkResolverDocument document,
        LinkRoutingContext context,
        string path)
    {
        if (node is null)
            return new LinkConditionEvaluationDto(path, null, null, false, "missing_condition");

        var type = (node.Type ?? string.Empty).Trim().ToLowerInvariant();
        if (type == "group")
        {
            var children = (node.Children ?? []).Select((child, i) =>
                EvaluateCondition(child, document, context, $"{path}.children[{i}]")).ToList();
            var and = !string.Equals(node.GroupOperator, "or", StringComparison.OrdinalIgnoreCase);
            var combined = and ? children.All(c => c.Matched) : children.Any(c => c.Matched);
            if (node.Not == true) combined = !combined;
            return new LinkConditionEvaluationDto(
                path,
                null,
                node.GroupOperator ?? "and",
                combined,
                node.Not == true ? "group_not" : "group",
                children);
        }

        var exists = TryResolveField(node, document, context, out var actual, out var missingReason);
        var op = (node.Operator ?? string.Empty).Trim().ToLowerInvariant();
        if (op == "exists")
            return new LinkConditionEvaluationDto(path, node.Field, op, exists, exists ? "matched" : "missing_attribute");
        if (op == "not_exists")
            return new LinkConditionEvaluationDto(path, node.Field, op, !exists, !exists ? "missing_attribute" : "matched");
        if (!exists)
            return new LinkConditionEvaluationDto(path, node.Field, op, false, missingReason ?? "missing_attribute");

        var matched = EvaluateOperator(op, actual ?? string.Empty, node);
        return new LinkConditionEvaluationDto(path, node.Field, op, matched, matched ? "matched" : "not_matched");
    }

    private static bool TryResolveField(
        LinkRuleCondition node,
        LinkResolverDocument document,
        LinkRoutingContext context,
        out string? value,
        out string? error)
    {
        value = null;
        error = null;
        var field = (node.Field ?? string.Empty).Trim().ToLowerInvariant();
        if (field.StartsWith("query.", StringComparison.Ordinal))
        {
            var key = field[6..];
            if (context.Query.TryGetValue(key, out value)) return true;
            error = "missing_query_parameter";
            return false;
        }
        if (field.StartsWith("header.", StringComparison.Ordinal))
        {
            var name = field[7..];
            var allowed = document.Settings.AllowedHeaders is { Count: > 0 }
                ? document.Settings.AllowedHeaders
                : LinkRoutingRuleSchema.DefaultAllowedHeaders;
            if (!allowed.Any(h => string.Equals(h, name, StringComparison.OrdinalIgnoreCase)))
            {
                error = "header_not_allowed";
                return false;
            }
            if (context.Headers.TryGetValue(name, out value) && !string.IsNullOrEmpty(value)) return true;
            error = "missing_header";
            return false;
        }

        switch (field)
        {
            case "country": value = context.Country; break;
            case "region": value = context.Region; break;
            case "language": value = context.Language; break;
            case "device": value = context.Device; break;
            case "browser": value = context.Browser; break;
            case "os": value = context.OperatingSystem; break;
            case "user_agent": value = context.UserAgent; break;
            case "ip": value = context.IpAddress; break;
            case "trusted_network": value = context.TrustedNetwork ? "true" : "false"; break;
            case "referrer_domain": value = context.ReferrerDomain; break;
            case "utm_source": value = QueryValue(context, "utm_source"); break;
            case "utm_medium": value = QueryValue(context, "utm_medium"); break;
            case "utm_campaign": value = QueryValue(context, "utm_campaign"); break;
            case "date":
            case "time":
            case "day_of_week":
            case "business_hours":
                var tz = ResolveTimeZone(node.TimeZone);
                var local = TimeZoneInfo.ConvertTimeFromUtc(context.UtcNow.Kind == DateTimeKind.Utc ? context.UtcNow : context.UtcNow.ToUniversalTime(), tz);
                if (field == "date") value = local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                else if (field == "time") value = local.ToString("HH:mm", CultureInfo.InvariantCulture);
                else if (field == "day_of_week") value = local.DayOfWeek.ToString();
                else
                {
                    var minutes = local.Hour * 60 + local.Minute;
                    var weekday = local.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
                    value = weekday && minutes >= 9 * 60 && minutes < 17 * 60 ? "true" : "false";
                }
                break;
            default:
                error = "unsupported_field";
                return false;
        }

        if (string.IsNullOrWhiteSpace(value) && field != "trusted_network" && field != "business_hours")
        {
            error = "missing_attribute";
            return false;
        }
        return true;
    }

    private static string? QueryValue(LinkRoutingContext context, string key) =>
        context.Query.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    private static TimeZoneInfo ResolveTimeZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return TimeZoneInfo.Utc;
        try { return TimeZoneInfo.FindSystemTimeZoneById(id.Trim()); }
        catch { return TimeZoneInfo.Utc; }
    }

    private static bool EvaluateOperator(string op, string actual, LinkRuleCondition node)
    {
        var expected = node.Value ?? string.Empty;
        switch (op)
        {
            case "equals":
                return string.Equals(actual.Trim(), expected.Trim(), StringComparison.OrdinalIgnoreCase);
            case "not_equals":
                return !string.Equals(actual.Trim(), expected.Trim(), StringComparison.OrdinalIgnoreCase);
            case "contains":
                return actual.Contains(expected, StringComparison.OrdinalIgnoreCase);
            case "not_contains":
                return !actual.Contains(expected, StringComparison.OrdinalIgnoreCase);
            case "starts_with":
                return actual.StartsWith(expected, StringComparison.OrdinalIgnoreCase);
            case "ends_with":
                return actual.EndsWith(expected, StringComparison.OrdinalIgnoreCase);
            case "in":
                return node.Values?.Any(v => string.Equals(actual.Trim(), v?.Trim(), StringComparison.OrdinalIgnoreCase)) == true;
            case "not_in":
                return node.Values?.Any(v => string.Equals(actual.Trim(), v?.Trim(), StringComparison.OrdinalIgnoreCase)) != true;
            case "gt":
                return LinkRoutingRuleSchema.TryParseComparable(actual, out var aGt) &&
                       LinkRoutingRuleSchema.TryParseComparable(expected, out var eGt) && aGt > eGt;
            case "lt":
                return LinkRoutingRuleSchema.TryParseComparable(actual, out var aLt) &&
                       LinkRoutingRuleSchema.TryParseComparable(expected, out var eLt) && aLt < eLt;
            case "between":
                return LinkRoutingRuleSchema.TryParseComparable(actual, out var between) &&
                       LinkRoutingRuleSchema.TryParseComparable(expected, out var low) &&
                       LinkRoutingRuleSchema.TryParseComparable(node.Value2, out var high) &&
                       between >= Math.Min(low, high) && between <= Math.Max(low, high);
            case "cidr_match":
                return IPAddress.TryParse(actual.Trim(), out var address) &&
                       LinkRoutingRuleSchema.TryParseCidr(expected, out var cidr) &&
                       LinkRoutingRuleSchema.CidrContains(address, cidr.Network, cidr.Prefix);
            default:
                return false;
        }
    }

    public static Guid SelectWeightedByHash(IReadOnlyList<(Guid Id, int Weight)> items, string key, string salt)
    {
        var total = items.Sum(i => Math.Max(1, i.Weight));
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{key}|{salt}"));
        var bucket = (int)(BitConverter.ToUInt32(hash, 0) % (uint)total);
        var cumulative = 0;
        foreach (var item in items)
        {
            cumulative += Math.Max(1, item.Weight);
            if (bucket < cumulative) return item.Id;
        }
        return items[^1].Id;
    }
}
