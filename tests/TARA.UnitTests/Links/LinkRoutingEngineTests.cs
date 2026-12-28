using System.Diagnostics;
using TARA.Contracts.Links;

namespace TARA.UnitTests.Links;

public sealed class LinkRoutingEngineTests
{
    private static readonly Guid Env = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Tenant = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Domain = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly DateTime FixedNow = new(2026, 3, 8, 14, 0, 0, DateTimeKind.Utc);

    private static LinkResolverDocument Document(LinkResolverLink link, IReadOnlyList<string>? allowedHeaders = null) =>
        new(Env,
            [new LinkResolverDomain(Domain, "go.example.test", Tenant, true, true, 410, 600, 302)],
            [link],
            new LinkResolverSettings(["api", "health"], allowedHeaders ?? ["x-tara-segment", "x-tara-cohort"]));

    private static LinkResolverDestination Dest(string name, int priority = 10, int weight = 100, bool enabled = true,
        bool fallback = false, DateTime? from = null, DateTime? until = null, bool hasHealth = false,
        LinkResolverDestinationHealth? health = null, Guid? id = null) =>
        new(id ?? DeterministicId(name), name, $"https://{name}.example.test/landing", priority, weight, enabled, false,
            fallback, !fallback, from, until, hasHealth, health);

    private static Guid DeterministicId(string name)
    {
        var bytes = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(name));
        return new Guid(bytes);
    }

    private static LinkResolverLink Link(
        params LinkResolverDestination[] destinations) =>
        LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false), destinations);

    private static LinkResolverLink LinkWithPolicy(
        LinkResolverRoutingPolicy policy,
        params LinkResolverDestination[] destinations)
    {
        var first = destinations[0].TargetUrl;
        return new LinkResolverLink(
            Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd01"),
            Domain,
            Tenant,
            "smart",
            first,
            302,
            true,
            false,
            null,
            null,
            new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null),
            Destinations: destinations,
            RoutingPolicy: policy);
    }

    private static LinkRoutingContext Context(Action<LinkRoutingContextBuilder>? configure = null)
    {
        var b = new LinkRoutingContextBuilder();
        configure?.Invoke(b);
        return b.Build();
    }

    private sealed class LinkRoutingContextBuilder
    {
        public DateTime UtcNow = FixedNow;
        public string? Country = "IR";
        public string? Region;
        public string? Language = "fa-IR";
        public string? Device = "Mobile";
        public string? Browser = "Chrome";
        public string? OperatingSystem = "Android";
        public string? UserAgent = "Mozilla/5.0 (Linux; Android 14) Chrome/120 Mobile";
        public string? IpAddress = "10.99.1.2";
        public bool TrustedNetwork;
        public string? ReferrerDomain;
        public string? VisitorKey = "visitor-1";
        public Dictionary<string, string> Query = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Headers = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<Guid, string>? HealthOverrides;

        public LinkRoutingContext Build() => new()
        {
            EnvironmentId = Env,
            UtcNow = UtcNow,
            Country = Country,
            Region = Region,
            Language = Language,
            Device = Device,
            Browser = Browser,
            OperatingSystem = OperatingSystem,
            UserAgent = UserAgent,
            IpAddress = IpAddress,
            TrustedNetwork = TrustedNetwork,
            ReferrerDomain = ReferrerDomain,
            VisitorKey = VisitorKey,
            Query = Query,
            Headers = Headers,
            HealthOverrides = HealthOverrides,
        };
    }

    private static LinkRuleCondition Cond(string field, string op, string? value = null, string? value2 = null,
        IReadOnlyList<string>? values = null, string? timezone = null) =>
        new() { Type = "condition", Field = field, Operator = op, Value = value, Value2 = value2, Values = values, TimeZone = timezone };

    private static LinkRuleCondition Group(string op, params LinkRuleCondition[] children) =>
        new() { Type = "group", GroupOperator = op, Children = children };

    [Fact]
    public void Legacy_single_destination_link_is_unchanged()
    {
        var legacy = new LinkResolverLink(
            Guid.NewGuid(), Domain, Tenant, "legacy", "https://legacy.example.test/x", 302, true, false, null, null,
            new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null));
        var decision = LinkRoutingEngine.Evaluate(Document(legacy), legacy, Context());
        Assert.Equal("https://legacy.example.test/x", decision.Selected?.TargetUrl);
        Assert.Equal("policy_algorithm", decision.DecisionReason);
    }

    [Fact]
    public void Priority_disabled_and_schedule_eligibility_are_enforced()
    {
        var primary = Dest("primary", priority: 30);
        var secondary = Dest("secondary", priority: 10);
        var disabled = Dest("disabled", priority: 1, enabled: false);
        var future = Dest("future", priority: 2, from: FixedNow.AddHours(1));
        var expired = Dest("expired", priority: 3, until: FixedNow.AddMinutes(-1));
        var link = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false),
            primary, secondary, disabled, future, expired);
        var decision = LinkRoutingEngine.Evaluate(Document(link), link, Context());
        Assert.Equal("secondary", decision.Selected?.Name);
        Assert.Equal(secondary.Id, decision.Selected?.Destination.Id);
        Assert.Contains(decision.DestinationDecisions, d => d.Name == "disabled" && !d.Eligible && d.ExclusionReason == "destination_disabled");
        Assert.Contains(decision.DestinationDecisions, d => d.Name == "future" && d.ExclusionReason == "destination_not_started");
        Assert.Contains(decision.DestinationDecisions, d => d.Name == "expired" && d.ExclusionReason == "destination_expired");

        var onlyDisabled = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false),
            Dest("a", enabled: false), Dest("b", enabled: false));
        var none = LinkRoutingEngine.Evaluate(Document(onlyDisabled), onlyDisabled, Context());
        Assert.Null(none.Selected);
        Assert.Equal("no_destination", none.DecisionReason);
    }

    [Fact]
    public void Rules_are_priority_ordered_conflicts_resolved_and_failed_target_falls_through()
    {
        var root = Dest("root", priority: 50);
        var ruleA = Dest("rule-a", priority: 20);
        var ruleB = Dest("rule-b", priority: 30);
        var ruleC = Dest("rule-c", priority: 40);
        var rules = new List<LinkResolverRoutingRule>
        {
            new(Guid.Parse("11111111-1111-1111-1111-111111111111"), "second", 10,
                true, null, null, Group("and", Cond("country", "equals", "IR"), Cond("device", "equals", "Mobile")), ruleA.Id),
            new(Guid.Parse("22222222-2222-2222-2222-222222222222"), "first", 10,
                true, null, null, Cond("utm_source", "equals", "newsletter"), ruleB.Id),
            new(Guid.Parse("33333333-3333-3333-3333-333333333333"), "conflict", 10,
                true, null, null, Cond("country", "equals", "IR"), ruleC.Id),
            new(Guid.Parse("44444444-4444-4444-4444-444444444444"), "disabled", 1,
                false, null, null, Cond("country", "equals", "IR"), ruleC.Id),
            new(Guid.Parse("55555555-5555-5555-5555-555555555555"), "outside", 1,
                true, FixedNow.AddHours(-2), FixedNow.AddHours(-1), Cond("country", "equals", "IR"), ruleC.Id),
        };
        var link = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false, Rules: rules),
            root, ruleA, ruleB, ruleC);

        var withUtm = Context(b =>
        {
            b.Query["utm_source"] = "newsletter";
            b.Country = "US";
            b.Device = "Desktop";
        });
        var d1 = LinkRoutingEngine.Evaluate(Document(link), link, withUtm);
        Assert.Equal("rule-b", d1.Selected?.Name);
        Assert.Equal("rule_match", d1.DecisionReason);
        Assert.Equal("first", d1.AppliedRuleName);
        Assert.Contains(d1.RuleEvaluations, r => r.Reason == "rule_disabled");
        Assert.Contains(d1.RuleEvaluations, r => r.Reason == "outside_schedule");

        // Same priority (10) tied by rule Id: "1111..." (second, IR+Mobile) sorts before "2222..." (first) if both match.
        var bothMatch = Context(b =>
        {
            b.Query["utm_source"] = "newsletter";
            b.Country = "IR";
            b.Device = "Mobile";
        });
        var d2 = LinkRoutingEngine.Evaluate(Document(link), link, bothMatch);
        Assert.Equal("second", d2.AppliedRuleName);
        Assert.Equal(ruleA.Id, d2.Selected?.Destination.Id);

        // Target destination disabled => rule rejected and next matching rule/algorithm used.
        ruleA = ruleA with { IsEnabled = false };
        var disabledTarget = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false,
                Rules: [new(Guid.NewGuid(), "bad-target", 1, true, null, null, Cond("country", "equals", "IR"), ruleB.Id)]),
            root, ruleA, ruleB with { IsEnabled = false });
        // make target ineligible via schedule
        var ineligibleTarget = Dest("rule-b", priority: 30, from: FixedNow.AddHours(2));
        var link2 = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false,
                Rules: [new(Guid.NewGuid(), "bad-target", 1, true, null, null, Cond("country", "equals", "IR"), ineligibleTarget.Id)]),
            root, ineligibleTarget);
        var d3 = LinkRoutingEngine.Evaluate(Document(link2), link2, Context());
        Assert.Equal("root", d3.Selected?.Name);
        Assert.Equal("policy_algorithm", d3.DecisionReason);
        Assert.Contains(d3.RuleEvaluations, r => r.Reason == "target_destination_unavailable");
    }

    [Fact]
    public void Conditions_support_boolean_groups_operators_and_missing_attribute_semantics()
    {
        var yes = Dest("yes");
        var no = Dest("no", priority: 50);
        var condition = Group("and",
            Cond("country", "in", values: ["IR", "AE"]),
            Group("or",
                Cond("device", "equals", "Mobile"),
                Cond("browser", "starts_with", "Edg")),
            new LinkRuleCondition { Type = "group", GroupOperator = "and", Not = true, Children = [Cond("language", "contains", "de")] },
            Cond("query.ref", "exists"),
            Cond("query.missing", "not_exists"),
            Cond("header.x-tara-segment", "equals", "gold"),
            Cond("ip", "cidr_match", "10.99.0.0/16"),
            Cond("referrer_domain", "ends_with", ".example.org"),
            Cond("utm_campaign", "between", "10", "20"),
            Cond("language", "not_equals", "en-US"));
        var link = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false,
                Rules: [new(Guid.NewGuid(), "complex", 1, true, null, null, condition, yes.Id)]), yes, no);
        var matching = Context(b =>
        {
            b.Query["ref"] = "x";
            b.Query["utm_campaign"] = "15";
            b.Headers["x-tara-segment"] = "GOLD";
            b.ReferrerDomain = "docs.example.org";
        });
        var decision = LinkRoutingEngine.Evaluate(Document(link), link, matching);
        Assert.Equal("yes", decision.Selected?.Name);
        Assert.Equal("rule_match", decision.DecisionReason);
        Assert.True(decision.RuleEvaluations.Single().Conditions.Single().Matched);

        var missing = Context(b =>
        {
            b.Query["utm_campaign"] = "15";
            b.Headers["x-tara-segment"] = "GOLD";
            b.ReferrerDomain = "docs.example.org";
            b.Headers["x-secret"] = "nope";
        });
        var d2 = LinkRoutingEngine.Evaluate(Document(link), link, missing);
        Assert.Equal("yes", d2.Selected?.Name);
        Assert.Null(d2.AppliedRuleName);

        // Missing attribute is false for not_equals too; NOT covers missing via exists/not_exists.
        var missingRule = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false,
                Rules: [
                    new(Guid.NewGuid(), "missing-not-equal", 1, true, null, null, Cond("region", "not_equals", "X"), no.Id),
                    new(Guid.NewGuid(), "missing-not-exists", 2, true, null, null, Cond("region", "not_exists"), yes.Id),
                ]),
            yes, no);
        var d3 = LinkRoutingEngine.Evaluate(Document(missingRule), missingRule, Context());
        Assert.Equal("yes", d3.Selected?.Name);
        Assert.Equal("missing-not-exists", d3.AppliedRuleName);

        // Disallowed header is treated as missing.
        var disallowedHeader = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false,
                Rules: [new(Guid.NewGuid(), "header", 1, true, null, null, Cond("header.x-secret", "equals", "nope"), no.Id)]),
            yes, no);
        var d4 = LinkRoutingEngine.Evaluate(Document(disallowedHeader), disallowedHeader, Context());
        Assert.Equal("yes", d4.Selected?.Name); // rule does not match; default priority yes=10 before no=50
        Assert.Equal("header_not_allowed", d4.RuleEvaluations.Single().Conditions.Single().Reason);
        Assert.False(d4.RuleEvaluations.Single().Conditions.Single().Matched);
    }

    [Fact]
    public void Time_fields_handle_timezones_dst_business_hours_and_day_of_week()
    {
        var yes = Dest("yes");
        var no = Dest("no", priority: 50);
        var dstRule = new LinkResolverRoutingRule(Guid.NewGuid(), "dst-morning", 1, true, null, null,
            Group("and",
                Cond("date", "equals", "2026-03-08", timezone: "America/New_York"),
                Cond("time", "between", "03:00", "04:00", timezone: "America/New_York")),
            yes.Id);
        var link = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false, Rules: [dstRule]), yes, no);
        // 2026-03-08 07:30 UTC = 03:30 EDT (DST started at 02:00 local).
        var afterDst = LinkRoutingEngine.Evaluate(Document(link), link, Context(b => b.UtcNow = new DateTime(2026, 3, 8, 7, 30, 0, DateTimeKind.Utc)));
        Assert.Equal("yes", afterDst.Selected?.Name);
        Assert.Equal("dst-morning", afterDst.AppliedRuleName);
        // 06:30 UTC = 01:30 EST, outside 03:00-04:00.
        var beforeDst = LinkRoutingEngine.Evaluate(Document(link), link, Context(b => b.UtcNow = new DateTime(2026, 3, 8, 6, 30, 0, DateTimeKind.Utc)));
        Assert.Equal("yes", beforeDst.Selected?.Name);
        Assert.Null(beforeDst.AppliedRuleName);

        var businessRule = new LinkResolverRoutingRule(Guid.NewGuid(), "business", 1, true, null, null,
            Group("and",
                Cond("day_of_week", "equals", "Monday", timezone: "America/New_York"),
                Cond("business_hours", "equals", "true", timezone: "America/New_York")),
            yes.Id);
        var businessLink = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false, Rules: [businessRule]), yes, no);
        // 2026-03-09 Monday 13:00 UTC = 09:00 EDT.
        var open = LinkRoutingEngine.Evaluate(Document(businessLink), businessLink,
            Context(b => b.UtcNow = new DateTime(2026, 3, 9, 13, 0, 0, DateTimeKind.Utc)));
        Assert.Equal("yes", open.Selected?.Name);
        var closed = LinkRoutingEngine.Evaluate(Document(businessLink), businessLink,
            Context(b => b.UtcNow = new DateTime(2026, 3, 9, 21, 0, 0, DateTimeKind.Utc)));
        Assert.Equal("yes", closed.Selected?.Name);
        Assert.Null(closed.AppliedRuleName);
    }

    [Fact]
    public void Weighted_random_and_weighted_round_robin_respect_weights()
    {
        var a = Dest("a", priority: 1, weight: 90);
        var b = Dest("b", priority: 2, weight: 10);
        var wRandom = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.WeightedRandom, false, false), a, b);
        var state = new InMemoryLinkRoutingSelectionState();
        var doc = Document(wRandom);
        var countA = 0;
        const int samples = 4000;
        for (var i = 0; i < samples; i++)
        {
            var d = LinkRoutingEngine.Evaluate(doc, wRandom, Context(c => c.VisitorKey = $"v{i}"), state);
            if (d.Selected?.Name == "a") countA++;
        }
        var ratio = countA / (double)samples;
        Assert.InRange(ratio, 0.85, 0.95);

        var wrrA = Dest("wrr-a", priority: 1, weight: 2);
        var wrrB = Dest("wrr-b", priority: 2, weight: 1);
        var wrr = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.WeightedRoundRobin, false, false), wrrA, wrrB);
        var wrrState = new InMemoryLinkRoutingSelectionState();
        var wrrDoc = Document(wrr);
        var wrrCountA = 0;
        for (var i = 0; i < 3000; i++)
        {
            var d = LinkRoutingEngine.Evaluate(wrrDoc, wrr, Context(), wrrState);
            if (d.Selected?.Name == "wrr-a") wrrCountA++;
        }
        Assert.InRange(wrrCountA, 1950, 2050);

        var rrA = Dest("rr-a", priority: 1, weight: 100);
        var rrB = Dest("rr-b", priority: 2, weight: 100);
        var rr = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.RoundRobin, false, false), rrA, rrB);
        var rrState = new InMemoryLinkRoutingSelectionState();
        var counts = new Dictionary<string, int> { ["rr-a"] = 0, ["rr-b"] = 0 };
        for (var i = 0; i < 20; i++)
        {
            var d = LinkRoutingEngine.Evaluate(Document(rr), rr, Context(), rrState);
            counts[d.Selected!.Name]++;
        }
        Assert.Equal(10, counts["rr-a"]);
        Assert.Equal(10, counts["rr-b"]);
    }

    [Fact]
    public void Stable_visitor_and_consistent_hash_are_deterministic_across_nodes_and_weights()
    {
        var a = Dest("a", priority: 1, weight: 75);
        var b = Dest("b", priority: 2, weight: 25);
        var stable = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.StableVisitor, false, false), a, b);
        var doc = Document(stable);
        var first = LinkRoutingEngine.Evaluate(doc, stable, Context(c => c.VisitorKey = "same-visitor"));
        var second = LinkRoutingEngine.Evaluate(doc, stable, Context(c => c.VisitorKey = "same-visitor"));
        Assert.Equal(first.Selected?.Destination.Id, second.Selected?.Destination.Id);

        var countA = 0;
        const int visitors = 1000;
        var assignments = new Dictionary<int, string>();
        for (var i = 0; i < visitors; i++)
        {
            var d = LinkRoutingEngine.Evaluate(doc, stable, Context(c => c.VisitorKey = $"visitor-{i}"));
            assignments[i] = d.Selected!.Name;
            if (d.Selected!.Name == "a") countA++;
        }
        Assert.InRange(countA, 680, 820);

        var c = Dest("c", priority: 3, weight: 20);
        var stable3 = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.StableVisitor, false, false), a, b, c);
        var moved = 0;
        for (var i = 0; i < visitors; i++)
        {
            var d = LinkRoutingEngine.Evaluate(Document(stable3), stable3, Context(x => x.VisitorKey = $"visitor-{i}"));
            if (d.Selected!.Name != assignments[i]) moved++;
        }
        Assert.InRange(moved, 1, 450);

        var percentage = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Percentage, false, false), a, b);
        var pDoc = Document(percentage);
        var pCount = 0;
        for (var i = 0; i < visitors; i++)
        {
            var d = LinkRoutingEngine.Evaluate(pDoc, percentage, Context(c => c.VisitorKey = $"visitor-{i}"));
            if (d.Selected!.Name == "a") pCount++;
        }
        Assert.InRange(pCount, 680, 820);
        var missingVisitor = LinkRoutingEngine.Evaluate(pDoc, percentage, Context(c => c.VisitorKey = null));
        Assert.Equal("a", missingVisitor.Selected?.Name);
        Assert.Contains("priority_fallback", missingVisitor.WeightDecision);
    }

    [Fact]
    public void Manual_and_time_based_selection_behave_predictably()
    {
        var a = Dest("a", priority: 1);
        var b = Dest("b", priority: 2);
        var manual = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Manual, false, false, b.Id), a, b);
        var decision = LinkRoutingEngine.Evaluate(Document(manual), manual, Context());
        Assert.Equal("b", decision.Selected?.Name);
        Assert.Equal("manual_override", decision.DecisionReason);

        var manualMissing = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Manual, false, false, Guid.NewGuid()), a, b);
        var none = LinkRoutingEngine.Evaluate(Document(manualMissing), manualMissing, Context());
        Assert.Null(none.Selected);
        Assert.Equal("manual_destination_unavailable", none.FallbackReason);

        var fallback = Dest("fallback", priority: 10, fallback: true);
        var manualWithFallback = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Manual, false, false, Guid.NewGuid()), a, b, fallback);
        var fb = LinkRoutingEngine.Evaluate(Document(manualWithFallback), manualWithFallback, Context());
        Assert.Equal("fallback", fb.Selected?.Name);
        Assert.Equal("fallback", fb.DecisionReason);

        var timeBased = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.TimeBased, false, false), b, a);
        Assert.Equal("a", LinkRoutingEngine.Evaluate(Document(timeBased), timeBased, Context()).Selected?.Name);
    }

    [Fact]
    public void Experiments_assign_stably_reject_when_paused_and_honor_winner_and_schedule()
    {
        var root = Dest("root", priority: 1);
        var control = Dest("control", priority: 10);
        var variant = Dest("variant", priority: 11);
        var experimentId = Guid.NewGuid();
        var controlVariantId = Guid.NewGuid();
        var variantId = Guid.NewGuid();
        var experiment = new LinkResolverExperiment(
            experimentId, "Hero test", "Running", FixedNow.AddHours(-1), FixedNow.AddHours(1), "Redirects", null, "salt-123",
            [
                new LinkResolverExperimentVariant(controlVariantId, "Control", control.Id, 50, true, true),
                new LinkResolverExperimentVariant(variantId, "Variant", variant.Id, 50, false, true),
            ]);
        var link = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false, Experiment: experiment), root, control, variant);
        var doc = Document(link);
        var first = LinkRoutingEngine.Evaluate(doc, link, Context(c => c.VisitorKey = "same-visitor"));
        var second = LinkRoutingEngine.Evaluate(doc, link, Context(c => c.VisitorKey = "same-visitor"));
        Assert.Equal(first.Selected?.Destination.Id, second.Selected?.Destination.Id);
        Assert.Equal("experiment_variant", first.DecisionReason);
        Assert.Equal(experimentId, first.ExperimentId);
        Assert.NotNull(first.VariantId);

        var counts = new Dictionary<Guid, int> { [controlVariantId] = 0, [variantId] = 0 };
        for (var i = 0; i < 2000; i++)
        {
            var d = LinkRoutingEngine.Evaluate(doc, link, Context(c => c.VisitorKey = $"visitor-{i}"));
            counts[d.VariantId!.Value]++;
        }
        Assert.InRange(counts[controlVariantId], 900, 1100);
        Assert.InRange(counts[variantId], 900, 1100);

        var pausedLink = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false,
            Experiment: experiment with { Status = "Paused" }), root, control, variant);
        Assert.Equal("root", LinkRoutingEngine.Evaluate(Document(pausedLink), pausedLink, Context()).Selected?.Name);

        var futureLink = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false,
            Experiment: experiment with { StartUtc = FixedNow.AddMinutes(5) }), root, control, variant);
        Assert.Equal("root", LinkRoutingEngine.Evaluate(Document(futureLink), futureLink, Context()).Selected?.Name);

        var completedLink = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false,
            Experiment: experiment with { Status = "Completed", WinnerVariantId = variantId }), root, control, variant);
        var winnerDecision = LinkRoutingEngine.Evaluate(Document(completedLink), completedLink, Context());
        Assert.Equal("variant", winnerDecision.Selected?.Name);
        Assert.Equal("experiment_winner", winnerDecision.DecisionReason);

        var rolledBack = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false,
            Experiment: experiment with { Status = "RolledBack" }), root, control, variant);
        Assert.Equal("root", LinkRoutingEngine.Evaluate(Document(rolledBack), rolledBack, Context()).Selected?.Name);
    }

    [Fact]
    public void Health_failover_fallback_stale_unknown_and_all_unhealthy_policies()
    {
        var primary = Dest("primary", priority: 1, hasHealth: true,
            health: new LinkResolverDestinationHealth("Unhealthy", FixedNow, 120));
        var secondary = Dest("secondary", priority: 2, hasHealth: true,
            health: new LinkResolverDestinationHealth("Healthy", FixedNow, 120));
        var fallback = Dest("fallback", priority: 99, fallback: true, hasHealth: true,
            health: new LinkResolverDestinationHealth("Healthy", FixedNow, 120));
        var policy = new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, HealthAware: true, RequireHealthy: false);
        var link = LinkWithPolicy(policy, primary, secondary, fallback);
        var failover = LinkRoutingEngine.Evaluate(Document(link), link, Context());
        Assert.Equal("secondary", failover.Selected?.Name);
        Assert.Contains(failover.DestinationDecisions, d => d.Name == "primary" && d.ExclusionReason == "health_unhealthy");

        // Health-aware false ignores unhealthy states.
        var nonHealth = LinkWithPolicy(policy with { HealthAware = false }, primary, secondary);
        Assert.Equal("primary", LinkRoutingEngine.Evaluate(Document(nonHealth), nonHealth, Context()).Selected?.Name);

        // Stale health state is treated as Unknown and excluded when health-aware.
        var stalePrimary = Dest("primary", priority: 1, hasHealth: true,
            health: new LinkResolverDestinationHealth("Healthy", FixedNow.AddMinutes(-10), 120));
        var staleLink = LinkWithPolicy(policy, stalePrimary, secondary);
        var stale = LinkRoutingEngine.Evaluate(Document(staleLink), staleLink, Context());
        Assert.Equal("secondary", stale.Selected?.Name);
        Assert.Contains(stale.DestinationDecisions, d => d.Name == "primary" && d.ExclusionReason == "health_stale");

        // Unknown health with a policy attached fails closed when health-aware.
        var unknownPrimary = Dest("primary", priority: 1, hasHealth: true, health: null);
        var unknownLink = LinkWithPolicy(policy, unknownPrimary, secondary);
        Assert.Equal("secondary", LinkRoutingEngine.Evaluate(Document(unknownLink), unknownLink, Context()).Selected?.Name);

        // All unhealthy: healthy fallback used; unhealthy fallback => no destination.
        var unhealthyFallback = Dest("fallback", priority: 99, fallback: true, hasHealth: true,
            health: new LinkResolverDestinationHealth("Unhealthy", FixedNow, 120));
        var allBadWithFallback = LinkWithPolicy(policy, primary, Dest("secondary-bad", hasHealth: true,
            health: new LinkResolverDestinationHealth("Unhealthy", FixedNow, 120)), fallback);
        var withFallback = LinkRoutingEngine.Evaluate(Document(allBadWithFallback), allBadWithFallback, Context());
        Assert.Equal("fallback", withFallback.Selected?.Name);
        Assert.Equal("fallback", withFallback.DecisionReason);

        var allBad = LinkWithPolicy(policy, primary, secondary with
        {
            Health = new LinkResolverDestinationHealth("Unhealthy", FixedNow, 120),
        }, unhealthyFallback);
        var none = LinkRoutingEngine.Evaluate(Document(allBad), allBad, Context());
        Assert.Null(none.Selected);
        Assert.Equal("no_destination", none.DecisionReason);
        Assert.Equal("all_destinations_unhealthy", none.FallbackReason);

        // RequireHealthy excludes Degraded.
        var degraded = Dest("primary", priority: 1, hasHealth: true, health: new LinkResolverDestinationHealth("Degraded", FixedNow, 120));
        var degradedLink = LinkWithPolicy(policy with { RequireHealthy = false }, degraded, secondary);
        Assert.Equal("primary", LinkRoutingEngine.Evaluate(Document(degradedLink), degradedLink, Context()).Selected?.Name);
        var strict = LinkWithPolicy(policy with { RequireHealthy = true }, degraded, secondary);
        Assert.Equal("secondary", LinkRoutingEngine.Evaluate(Document(strict), strict, Context()).Selected?.Name);

        // Health overrides from simulator/test context.
        var overrideContext = Context(c => c.HealthOverrides = new Dictionary<Guid, string> { [secondary.Id] = "Unhealthy" });
        var overrideLink = LinkWithPolicy(policy, primary, secondary);
        Assert.Null(LinkRoutingEngine.Evaluate(Document(overrideLink), overrideLink, overrideContext).Selected);
    }

    [Fact]
    public void Rule_validation_rejects_invalid_fields_operators_depth_limits_headers_and_cidr()
    {
        Assert.Empty(LinkRoutingRuleSchema.ValidateCondition(
            Group("and", Cond("country", "equals", "IR"), Cond("ip", "cidr_match", "2001:db8::/32")),
            ["x-tara-segment"]));

        Assert.NotEmpty(LinkRoutingRuleSchema.ValidateCondition(Cond("unknown", "equals", "x")));
        Assert.NotEmpty(LinkRoutingRuleSchema.ValidateCondition(Cond("country", "regex_match", ".*")));
        Assert.NotEmpty(LinkRoutingRuleSchema.ValidateCondition(Cond("header.x-secret", "equals", "x"), ["x-tara-segment"]));
        Assert.NotEmpty(LinkRoutingRuleSchema.ValidateCondition(Cond("ip", "cidr_match", "not-a-cidr")));
        Assert.NotEmpty(LinkRoutingRuleSchema.ValidateCondition(Cond("country", "in", values: [])));
        Assert.NotEmpty(LinkRoutingRuleSchema.ValidateCondition(Cond("date", "equals", "2026-01-01", timezone: "Invalid/Zone")));

        var deep = Cond("country", "equals", "IR");
        for (var i = 0; i < 10; i++)
            deep = Group("and", deep);
        Assert.NotEmpty(LinkRoutingRuleSchema.ValidateCondition(deep));

        var wide = Group("or", Enumerable.Range(0, 70).Select(i => Cond("country", "equals", "IR")).ToArray());
        Assert.NotEmpty(LinkRoutingRuleSchema.ValidateCondition(wide));

        // Missing attributes and malformed conditions evaluate false, never throw or execute code.
        var malicious = Cond("query.x", "equals", "1; Process.Start('cmd')");
        Assert.Empty(LinkRoutingRuleSchema.ValidateCondition(malicious));
        var target = Dest("target", priority: 100);
        var def = Dest("default", priority: 1);
        var link = LinkWithPolicy(new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false,
                Rules: [new(Guid.NewGuid(), "malicious", 1, true, null, null, malicious, target.Id)]),
            target, def);
        var decision = LinkRoutingEngine.Evaluate(Document(link), link, Context(b => b.Query["x"] = "1; Process.Start('cmd')"));
        Assert.Equal("target", decision.Selected?.Name);
        var noMatch = LinkRoutingEngine.Evaluate(Document(link), link, Context(b => b.Query["x"] = "safe"));
        Assert.Equal("default", noMatch.Selected?.Name);
    }

    [Fact]
    public void Routing_engine_performance_is_within_budget_for_high_volume_evaluation()
    {
        var a = Dest("a", priority: 2, weight: 50);
        var b = Dest("b", priority: 1, weight: 50);
        var policy = new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.StableVisitor, false, false,
            Rules: [
                new(Guid.NewGuid(), "country", 1, true, null, null,
                    Group("and", Cond("country", "equals", "IR"), Cond("device", "equals", "Mobile")), a.Id),
                new(Guid.NewGuid(), "utm", 2, true, null, null, Cond("utm_source", "starts_with", "news"), b.Id),
            ]);
        var link = LinkWithPolicy(policy, a, b);
        var doc = Document(link);
        var ctx = Context(c => c.Query["utm_source"] = "newsletter");
        // Warmup.
        for (var i = 0; i < 100; i++) LinkRoutingEngine.Evaluate(doc, link, ctx);
        var sw = Stopwatch.StartNew();
        const int iterations = 20_000;
        for (var i = 0; i < iterations; i++)
        {
            var decision = LinkRoutingEngine.Evaluate(doc, link, ctx);
            Assert.NotNull(decision.Selected);
        }
        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 30_000, $"Routing engine benchmark took {sw.ElapsedMilliseconds} ms for {iterations} evaluations.");
        Console.WriteLine($"Routing engine benchmark: {iterations} evaluations in {sw.ElapsedMilliseconds} ms ({sw.Elapsed.TotalMicroseconds / iterations:F1} us/eval).");
    }
}
