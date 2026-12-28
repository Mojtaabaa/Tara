using System.Net;
using System.Text.Json;
using TARA.Contracts.Links;

namespace TARA.UnitTests.Links;

public sealed class LinkL3ApiTests : IClassFixture<LinkApiFactory>
{
    private readonly LinkApiFactory _factory;

    public LinkL3ApiTests(LinkApiFactory factory) => _factory = factory;

    private sealed record ApiUser(HttpClient Client, string Admin, Guid EnvId, LinkDomainDto Domain, LinkDto Link);

    private async Task<ApiUser> SetupAsync(string slugPrefix = "l3")
    {
        var client = _factory.CreateClient();
        var admin = await LinkL2TestHelpers.LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await LinkL2TestHelpers.CreateEnvironmentAsync(client, admin);
        var domain = await LinkL2TestHelpers.CreateVerifiedDomainAsync(client, admin, envId, $"{slugPrefix}-{Guid.NewGuid():N}.example.test");
        var link = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id,
            $"smart-{Guid.NewGuid():N}"[..28], "https://dest.example.test/base");
        return new ApiUser(client, admin, envId, domain, link);
    }

    private static string DestPath(ApiUser u) =>
        $"/api/v1/environments/{u.EnvId}/links/{u.Link.Id}/destinations";
    private static string PolicyPath(ApiUser u) =>
        $"/api/v1/environments/{u.EnvId}/links/{u.Link.Id}/routing-policy";
    private static string RulesPath(ApiUser u) =>
        $"/api/v1/environments/{u.EnvId}/links/{u.Link.Id}/routing-rules";
    private static string ExpPath(ApiUser u) =>
        $"/api/v1/environments/{u.EnvId}/links/{u.Link.Id}/experiments";

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, raw);
        return JsonSerializer.Deserialize<T>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }

    private static async Task<LinkDestinationDto> CreateDestinationAsync(
        ApiUser u, string name, string url, int priority = 100, int weight = 100, bool isDefault = false,
        bool isFallback = false)
    {
        using var response = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, DestPath(u), u.Admin,
            new { name, targetUrl = url, priority, weight, isDefault, isFallback });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync<LinkDestinationDto>(response);
    }

    [Fact]
    public async Task Destination_crud_validates_fields_etag_and_preserves_last_destination()
    {
        var u = await SetupAsync("dest");
        using (var login = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, DestPath(u), u.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            var list = await ReadAsync<List<LinkDestinationDto>>(login);
            var single = Assert.Single(list);
            Assert.True(single.IsDefault);
            Assert.Equal(100, single.Weight);
        }

        using (var bad = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, DestPath(u), u.Admin,
                   new { name = "", targetUrl = "https://x.example.test/a" }))
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        using (var badUrl = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, DestPath(u), u.Admin,
                   new { name = "x", targetUrl = "javascript:alert(1)" }))
            Assert.Equal(HttpStatusCode.BadRequest, badUrl.StatusCode);
        using (var badWeight = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, DestPath(u), u.Admin,
                   new { name = "x", targetUrl = "https://x.example.test/a", weight = 0 }))
            Assert.Equal(HttpStatusCode.BadRequest, badWeight.StatusCode);
        using (var badWindow = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, DestPath(u), u.Admin,
                   new { name = "x", targetUrl = "https://x.example.test/a", startAtUtc = DateTime.UtcNow.AddHours(1), expiresAtUtc = DateTime.UtcNow }))
            Assert.Equal(HttpStatusCode.BadRequest, badWindow.StatusCode);

        var b = await CreateDestinationAsync(u, "B", "https://b.example.test/landing", priority: 20, weight: 300,
            isDefault: true, isFallback: true);
        Assert.NotNull(b.ETag);
        var listAfter = await ReadAsync<List<LinkDestinationDto>>(
            await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, DestPath(u), u.Admin));
        Assert.Equal(2, listAfter.Count);
        Assert.Single(listAfter, d => d.IsDefault);
        Assert.Equal("B", listAfter.Single(d => d.IsDefault).Name);

        // Update requires If-Match and rejects stale ETag.
        using (var noMatch = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, $"{DestPath(u)}/{b.Id}", u.Admin,
                   new { priority = 5 }))
            Assert.Equal(HttpStatusCode.PreconditionRequired, noMatch.StatusCode);
        using (var stale = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, $"{DestPath(u)}/{b.Id}", u.Admin,
                   new { priority = 5 }, ifMatch: "\"stale\""))
            Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        using (var update = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, $"{DestPath(u)}/{b.Id}", u.Admin,
                   new { priority = 5, weight = 250, tags = new[] { "vip", "vip", "eu" }, metadata = new Dictionary<string, string> { ["tier"] = "gold" } }, ifMatch: b.ETag))
        {
            var updated = await ReadAsync<LinkDestinationDto>(update);
            Assert.Equal(5, updated.Priority);
            Assert.Equal(250, updated.Weight);
            Assert.Equal(new[] { "vip", "eu" }, updated.Tags);
            Assert.Equal("gold", updated.Metadata!["tier"]);
            Assert.NotEqual(b.ETag, updated.ETag);
            b = updated;
        }

        // Disabling the last enabled destination is blocked.
        var original = listAfter.First(d => d.Name != "B");
        using (var disableOriginal = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, $"{DestPath(u)}/{original.Id}", u.Admin,
                   new { isEnabled = false }, ifMatch: original.ETag))
            Assert.Equal(HttpStatusCode.OK, disableOriginal.StatusCode);
        using (var disableLast = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, $"{DestPath(u)}/{b.Id}", u.Admin,
                   new { isEnabled = false }, ifMatch: b.ETag))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, disableLast.StatusCode);

        // Deleting the default reassigns default to remaining destination.
        using (var del = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Delete, $"{DestPath(u)}/{b.Id}", u.Admin,
                   ifMatch: b.ETag))
            Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);
        var remaining = Assert.Single(await ReadAsync<List<LinkDestinationDto>>(
            await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, DestPath(u), u.Admin)));
        Assert.Equal(original.Id, remaining.Id);
        Assert.True(remaining.IsDefault);
        using (var delLast = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Delete, $"{DestPath(u)}/{remaining.Id}", u.Admin,
                   ifMatch: remaining.ETag))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, delLast.StatusCode);
    }

    [Fact]
    public async Task Routing_policy_rules_validation_reorder_and_simulator_zero_side_effects()
    {
        var u = await SetupAsync("rules");
        var eu = await CreateDestinationAsync(u, "EU", "https://eu.example.test/landing", priority: 10);
        var us = await CreateDestinationAsync(u, "US", "https://us.example.test/landing", priority: 20);

        using (var getPolicy = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, PolicyPath(u), u.Admin))
        {
            var policy = await ReadAsync<LinkRoutingPolicyDto>(getPolicy);
            Assert.Equal("Priority", policy.Algorithm);
            Assert.NotNull(policy.ETag);
            using var badAlgo = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, PolicyPath(u), u.Admin,
                new { algorithm = "DynamicCode" }, ifMatch: policy.ETag);
            Assert.Equal(HttpStatusCode.BadRequest, badAlgo.StatusCode);
            using var manualNoDest = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, PolicyPath(u), u.Admin,
                new { algorithm = "Manual" }, ifMatch: policy.ETag);
            Assert.Equal(HttpStatusCode.BadRequest, manualNoDest.StatusCode);
            using var ok = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, PolicyPath(u), u.Admin,
                new { algorithm = "Manual", manualDestinationId = us.Id, healthAware = true }, ifMatch: policy.ETag);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            var updated = await ReadAsync<LinkRoutingPolicyDto>(ok);
            Assert.Equal("Manual", updated.Algorithm);
            Assert.Equal(us.Id, updated.ManualDestinationId);
            Assert.True(updated.HealthAware);
        }

        // Invalid rule: disallowed header and regex operator rejected.
        using (var badRule = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, RulesPath(u), u.Admin,
                   new
                   {
                       name = "bad",
                       priority = 1,
                       targetDestinationId = eu.Id,
                       conditions = new { type = "condition", field = "header.x-secret", @operator = "equals", value = "x" },
                   }))
            Assert.Equal(HttpStatusCode.BadRequest, badRule.StatusCode);
        using (var regex = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, RulesPath(u), u.Admin,
                   new
                   {
                       name = "regex",
                       priority = 1,
                       targetDestinationId = eu.Id,
                       conditions = new { type = "condition", field = "country", @operator = "regex_match", value = ".*" },
                   }))
            Assert.Equal(HttpStatusCode.BadRequest, regex.StatusCode);
        using (var foreignDest = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, RulesPath(u), u.Admin,
                   new
                   {
                       name = "foreign",
                       priority = 1,
                       targetDestinationId = Guid.NewGuid(),
                       conditions = new { type = "condition", field = "country", @operator = "equals", value = "IR" },
                   }))
            Assert.Equal(HttpStatusCode.BadRequest, foreignDest.StatusCode);

        LinkRoutingRuleDto ruleEu;
        using (var create = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, RulesPath(u), u.Admin,
                   new
                   {
                       name = "EU mobile",
                       priority = 10,
                       targetDestinationId = eu.Id,
                       conditions = new
                       {
                           type = "group",
                           groupOperator = "and",
                           children = new object[]
                           {
                               new { type = "condition", field = "country", @operator = "in", values = new[] { "IR", "AE" } },
                               new { type = "group", groupOperator = "or", children = new object[]
                               {
                                   new { type = "condition", field = "device", @operator = "equals", value = "Mobile" },
                                   new { type = "condition", field = "header.x-tara-segment", @operator = "equals", value = "vip" },
                               } },
                           },
                       },
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            ruleEu = await ReadAsync<LinkRoutingRuleDto>(create);
            Assert.NotNull(ruleEu.ETag);
        }
        LinkRoutingRuleDto ruleUs;
        using (var create = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, RulesPath(u), u.Admin,
                   new
                   {
                       name = "fallback by time",
                       priority = 20,
                       targetDestinationId = us.Id,
                       conditions = new
                       {
                           type = "condition",
                           field = "time",
                           @operator = "between",
                           value = "00:00",
                           value2 = "23:59",
                           timeZone = "UTC",
                       },
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            ruleUs = await ReadAsync<LinkRoutingRuleDto>(create);
        }
        // Reorder swaps priorities; update requires If-Match.
        using (var reorder = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{RulesPath(u)}/reorder", u.Admin,
                   new { ruleIds = new[] { ruleUs.Id, ruleEu.Id } }))
        {
            Assert.Equal(HttpStatusCode.OK, reorder.StatusCode);
            var reordered = await ReadAsync<List<LinkRoutingRuleDto>>(reorder);
            Assert.Equal(ruleUs.Id, reordered[0].Id);
            Assert.Equal(10, reordered[0].Priority);
            Assert.Equal(ruleEu.Id, reordered[1].Id);
            Assert.Equal(20, reordered[1].Priority);
            ruleUs = reordered[0];
            ruleEu = reordered[1];
        }
        using (var noMatch = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, $"{RulesPath(u)}/{ruleEu.Id}", u.Admin,
                   new { name = "EU", conditions = new { type = "condition", field = "country", @operator = "equals", value = "IR" }, targetDestinationId = eu.Id }))
            Assert.Equal(HttpStatusCode.PreconditionRequired, noMatch.StatusCode);
        // Restore EU first.
        using (var reorder = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{RulesPath(u)}/reorder", u.Admin,
                   new { ruleIds = new[] { ruleEu.Id, ruleUs.Id } }))
        {
            Assert.Equal(HttpStatusCode.OK, reorder.StatusCode);
            var restored = await ReadAsync<List<LinkRoutingRuleDto>>(reorder);
            ruleEu = restored.Single(r => r.Id == ruleEu.Id);
            ruleUs = restored.Single(r => r.Id == ruleUs.Id);
        }

        // Set policy back to Priority for simulator.
        using (var getPolicy = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, PolicyPath(u), u.Admin))
        {
            var policy = await ReadAsync<LinkRoutingPolicyDto>(getPolicy);
            using var ok = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, PolicyPath(u), u.Admin,
                new { algorithm = "Priority", healthAware = false, requireHealthy = false }, ifMatch: policy.ETag);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        var historyBefore = await ReadAsync<List<LinkRoutingHistoryDto>>(
            await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, $"/api/v1/environments/{u.EnvId}/link-routing/history?pageSize=100", u.Admin));
        var tracesBefore = await ReadAsync<List<LinkRoutingTraceDto>>(
            await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, $"/api/v1/environments/{u.EnvId}/link-routing/traces", u.Admin));
        using (var sim = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"/api/v1/environments/{u.EnvId}/link-routing/simulate", u.Admin,
                   new
                   {
                       linkId = u.Link.Id,
                       country = "IR",
                       device = "Mobile",
                       browser = "Chrome",
                       operatingSystem = "Android",
                       language = "fa-IR",
                       timeUtc = new DateTime(2026, 3, 10, 10, 0, 0, DateTimeKind.Utc),
                       queryParameters = new Dictionary<string, string>(),
                       headers = new Dictionary<string, string> { ["x-tara-segment"] = "vip" },
                   }))
        {
            Assert.Equal(HttpStatusCode.OK, sim.StatusCode);
            var result = await ReadAsync<LinkRoutingSimulationResponse>(sim);
            Assert.Equal(eu.Id, result.SelectedDestinationId);
            Assert.Equal(ruleEu.Id, result.AppliedRuleId);
            Assert.Equal("rule_match", result.DecisionReason);
            var evaluated = Assert.Single(result.RuleEvaluations);
            Assert.True(evaluated.Matched);
            Assert.Equal(ruleEu.Id, evaluated.RuleId);
            Assert.Contains("draft", result.PolicyVersion);
        }
        using (var sim = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"/api/v1/environments/{u.EnvId}/link-routing/simulate", u.Admin,
                   new { linkId = u.Link.Id, country = "US", device = "Desktop", timeUtc = new DateTime(2026, 3, 10, 10, 0, 0, DateTimeKind.Utc) }))
        {
            Assert.Equal(HttpStatusCode.OK, sim.StatusCode);
            var result = await ReadAsync<LinkRoutingSimulationResponse>(sim);
            Assert.Equal(us.Id, result.SelectedDestinationId);
            Assert.Equal(ruleUs.Id, result.AppliedRuleId);
        }
        var historyAfter = await ReadAsync<List<LinkRoutingHistoryDto>>(
            await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, $"/api/v1/environments/{u.EnvId}/link-routing/history?pageSize=100", u.Admin));
        var tracesAfter = await ReadAsync<List<LinkRoutingTraceDto>>(
            await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, $"/api/v1/environments/{u.EnvId}/link-routing/traces", u.Admin));
        Assert.Equal(historyBefore.Count, historyAfter.Count);
        Assert.Equal(tracesBefore.Count, tracesAfter.Count);

        // Delete rule requires If-Match.
        using (var delNoMatch = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Delete, $"{RulesPath(u)}/{ruleUs.Id}", u.Admin))
            Assert.Equal(HttpStatusCode.PreconditionRequired, delNoMatch.StatusCode);
        using (var del = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Delete, $"{RulesPath(u)}/{ruleUs.Id}", u.Admin, ifMatch: ruleUs.ETag))
            Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);

        // Validate endpoint returns valid.
        using (var validate = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"/api/v1/environments/{u.EnvId}/link-routing/validate", u.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, validate.StatusCode);
            var v = await ReadAsync<LinkRoutingValidationResponse>(validate);
            Assert.True(v.Valid);
        }
    }

    [Fact]
    public async Task Experiments_lifecycle_analytics_conversions_and_guards()
    {
        var u = await SetupAsync("exp");
        var a = await CreateDestinationAsync(u, "Control", "https://control.example.test/landing", priority: 10);
        var b = await CreateDestinationAsync(u, "Variant", "https://variant.example.test/landing", priority: 20);

        // Validation: duplicate control rejected.
        using (var invalid = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, ExpPath(u), u.Admin,
                   new
                   {
                       name = "invalid",
                       variants = new object[]
                       {
                           new { name = "A", destinationId = a.Id, weight = 50, isControl = true },
                           new { name = "B", destinationId = b.Id, weight = 50, isControl = true },
                       },
                   }))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        LinkExperimentDto exp;
        using (var create = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, ExpPath(u), u.Admin,
                   new
                   {
                       name = "Hero test",
                       metric = "Redirects",
                       variants = new object[]
                       {
                           new { name = "Control", destinationId = a.Id, weight = 50, isControl = true },
                           new { name = "Variant", destinationId = b.Id, weight = 50, isControl = false },
                       },
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            exp = await ReadAsync<LinkExperimentDto>(create);
            Assert.Equal("Draft", exp.Status);
            Assert.Equal(2, exp.Variants.Count);
            Assert.False(string.IsNullOrWhiteSpace(exp.Salt));
        }
        using (var dup = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, ExpPath(u), u.Admin,
                   new
                   {
                       name = "Hero test",
                       variants = new object[]
                       {
                           new { name = "A", destinationId = a.Id, weight = 50, isControl = true },
                           new { name = "B", destinationId = b.Id, weight = 50 },
                       },
                   }))
            Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        // Winner cannot be selected while draft.
        using (var draftWinner = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{exp.Id}/winner", u.Admin,
                   new { variantId = exp.Variants[0].Id }))
            Assert.Equal(HttpStatusCode.Conflict, draftWinner.StatusCode);

        using (var start = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{exp.Id}/start", u.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, start.StatusCode);
            exp = await ReadAsync<LinkExperimentDto>(start);
            Assert.Equal("Running", exp.Status);
        }
        // Second running experiment blocked.
        LinkExperimentDto second;
        using (var createSecond = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, ExpPath(u), u.Admin,
                   new
                   {
                       name = "Second",
                       variants = new object[]
                       {
                           new { name = "A", destinationId = a.Id, weight = 50, isControl = true },
                           new { name = "B", destinationId = b.Id, weight = 50 },
                       },
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, createSecond.StatusCode);
            second = await ReadAsync<LinkExperimentDto>(createSecond);
        }
        using (var secondStart = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{second.Id}/start", u.Admin))
            Assert.Equal(HttpStatusCode.Conflict, secondStart.StatusCode);

        // Running experiment cannot be edited or have winner selected.
        using (var editRunning = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, $"{ExpPath(u)}/{exp.Id}", u.Admin,
                   new
                   {
                       name = "Hero test",
                       variants = new object[]
                       {
                           new { name = "Control", destinationId = a.Id, weight = 70, isControl = true },
                           new { name = "Variant", destinationId = b.Id, weight = 30 },
                       },
                   }, ifMatch: exp.ETag))
            Assert.Contains(editRunning.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.BadRequest });
        using (var runningWinner = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{exp.Id}/winner", u.Admin,
                   new { variantId = exp.Variants[0].Id }))
            Assert.Equal(HttpStatusCode.Conflict, runningWinner.StatusCode);

        // Analytics honest: no conversions recorded => Not Available; counts zero.
        using (var analytics = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, $"{ExpPath(u)}/{exp.Id}/analytics", u.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, analytics.StatusCode);
            var a1 = await ReadAsync<LinkExperimentAnalyticsDto>(analytics);
            Assert.False(a1.ConversionAvailable);
            Assert.Contains("Not Available", a1.ConversionNote, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, a1.TotalRedirects);
            Assert.All(a1.Variants, v => Assert.Equal(0, v.Conversions));
        }

        // Validation and idempotency for conversions.
        using (var noVisitor = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{exp.Id}/conversions", u.Admin,
                   new { eventName = "Signup" }))
            Assert.Equal(HttpStatusCode.BadRequest, noVisitor.StatusCode);
        LinkConversionEventDto conversion;
        using (var record = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{exp.Id}/conversions", u.Admin,
                   new { eventName = "Signup", visitorKey = "visitor-1", idempotencyKey = "conv-key-1" }))
        {
            Assert.Equal(HttpStatusCode.Created, record.StatusCode);
            conversion = await ReadAsync<LinkConversionEventDto>(record);
            Assert.False(conversion.Duplicate);
            Assert.NotNull(conversion.VariantId);
        }
        using (var duplicate = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{exp.Id}/conversions", u.Admin,
                   new { eventName = "Signup", visitorKey = "different", idempotencyKey = "conv-key-1" }))
        {
            Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
            var dup = await ReadAsync<LinkConversionEventDto>(duplicate);
            Assert.True(dup.Duplicate);
            Assert.Equal(conversion.Id, dup.Id);
        }
        // Mismatched explicit variant is rejected.
        var otherVariant = exp.Variants.First(v => v.Id != conversion.VariantId);
        using (var mismatch = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{exp.Id}/conversions", u.Admin,
                   new { eventName = "Signup", visitorKey = "visitor-1", variantId = otherVariant.Id }))
            Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
        using (var analytics = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, $"{ExpPath(u)}/{exp.Id}/analytics", u.Admin))
        {
            var a2 = await ReadAsync<LinkExperimentAnalyticsDto>(analytics);
            Assert.True(a2.ConversionAvailable);
            Assert.Equal(1, a2.Variants.Sum(v => v.Conversions));
        }

        // Pause then select winner => Completed.
        using (var pause = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{exp.Id}/pause", u.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, pause.StatusCode);
            exp = await ReadAsync<LinkExperimentDto>(pause);
            Assert.Equal("Paused", exp.Status);
        }
        using (var staleWinner = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{exp.Id}/winner", u.Admin,
                   new { variantId = Guid.NewGuid() }))
            Assert.Equal(HttpStatusCode.BadRequest, staleWinner.StatusCode);
        using (var winner = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{exp.Id}/winner", u.Admin,
                   new { variantId = exp.Variants[0].Id }))
        {
            Assert.Equal(HttpStatusCode.OK, winner.StatusCode);
            exp = await ReadAsync<LinkExperimentDto>(winner);
            Assert.Equal("Completed", exp.Status);
            Assert.Equal(exp.Variants[0].Id, exp.WinnerVariantId);
        }
        // Rollback clears winner and blocks conversions.
        using (var rollback = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{exp.Id}/rollback", u.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, rollback.StatusCode);
            exp = await ReadAsync<LinkExperimentDto>(rollback);
            Assert.Equal("RolledBack", exp.Status);
            Assert.Null(exp.WinnerVariantId);
        }
        using (var inactive = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{ExpPath(u)}/{exp.Id}/conversions", u.Admin,
                   new { eventName = "Signup", visitorKey = "visitor-2" }))
            Assert.Equal(HttpStatusCode.Conflict, inactive.StatusCode);

        // Deleting draft works with ETag; missing ETag blocked.
        var third = await ReadAsync<LinkExperimentDto>(await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, ExpPath(u), u.Admin,
            new
            {
                name = "Draft to delete",
                variants = new object[]
                {
                    new { name = "A", destinationId = a.Id, weight = 50, isControl = true },
                    new { name = "B", destinationId = b.Id, weight = 50 },
                },
            }));
        using (var delNoMatch = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Delete, $"{ExpPath(u)}/{third.Id}", u.Admin))
            Assert.Equal(HttpStatusCode.PreconditionRequired, delNoMatch.StatusCode);
        using (var del = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Delete, $"{ExpPath(u)}/{third.Id}", u.Admin, ifMatch: third.ETag))
            Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);
    }

    [Fact]
    public async Task Health_policies_overrides_definitions_and_destination_reference_protection()
    {
        var u = await SetupAsync("health");
        var dest = await CreateDestinationAsync(u, "Healthy target", "https://health.example.test/landing");

        LinkHealthCheckPolicyDto policy;
        using (var bad = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"/api/v1/environments/{u.EnvId}/link-health-policies", u.Admin,
                   new { name = "bad", method = "POST" }))
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        using (var create = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"/api/v1/environments/{u.EnvId}/link-health-policies", u.Admin,
                   new
                   {
                       name = "HTTP 200 probe",
                       enabled = true,
                       method = "GET",
                       healthCheckPath = "/healthz?x=1",
                       timeoutMs = 2000,
                       intervalSeconds = 30,
                       expectedStatusCodes = new[] { 200, 204 },
                       failureThreshold = 2,
                       recoveryThreshold = 2,
                       cooldownSeconds = 10,
                       maxResponseSizeBytes = 4096,
                       allowPrivateNetwork = false,
                       degradedLatencyMs = 500,
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            policy = await ReadAsync<LinkHealthCheckPolicyDto>(create);
            Assert.NotNull(policy.ETag);
            Assert.True(policy.Enabled);
            Assert.Equal(new[] { 200, 204 }, policy.ExpectedStatusCodes);
        }
        using (var dup = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"/api/v1/environments/{u.EnvId}/link-health-policies", u.Admin,
                   new { name = "HTTP 200 probe" }))
            Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        LinkHealthCheckPolicyDto updatedPolicy;
        using (var update = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, $"/api/v1/environments/{u.EnvId}/link-health-policies/{policy.Id}", u.Admin,
                   new { name = "HTTP 200 probe", enabled = false, method = "HEAD", expectedStatusCodes = new[] { 204 }, intervalSeconds = 45 }, ifMatch: policy.ETag))
        {
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);
            updatedPolicy = await ReadAsync<LinkHealthCheckPolicyDto>(update);
            Assert.False(updatedPolicy.Enabled);
            Assert.Equal("HEAD", updatedPolicy.Method);
        }

        // Attach policy to destination (ETag-aware).
        using (var attach = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, $"{DestPath(u)}/{dest.Id}", u.Admin,
                   new { healthCheckPolicyId = policy.Id }, ifMatch: dest.ETag))
        {
            Assert.Equal(HttpStatusCode.OK, attach.StatusCode);
            dest = await ReadAsync<LinkDestinationDto>(attach);
            Assert.Equal(policy.Id, dest.HealthCheckPolicyId);
            Assert.Equal("Unknown", dest.HealthStatus);
        }
        // Policy in use cannot be deleted.
        using (var deleteInUse = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Delete, $"/api/v1/environments/{u.EnvId}/link-health-policies/{policy.Id}", u.Admin,
                   ifMatch: updatedPolicy.ETag))
            Assert.Equal(HttpStatusCode.Conflict, deleteInUse.StatusCode);

        // Manual override and validation.
        using (var invalidOverride = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{DestPath(u)}/{dest.Id}/health/override", u.Admin,
                   new { status = "Bogus" }))
            Assert.Equal(HttpStatusCode.BadRequest, invalidOverride.StatusCode);
        using (var overrideHealth = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{DestPath(u)}/{dest.Id}/health/override", u.Admin,
                   new { status = "Unhealthy", reason = "maintenance" }))
        {
            Assert.Equal(HttpStatusCode.OK, overrideHealth.StatusCode);
            var health = await ReadAsync<LinkDestinationHealthDto>(overrideHealth);
            Assert.Equal("Unhealthy", health.Status);
            Assert.Equal(dest.Id, health.DestinationId);
        }
        using (var history = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, $"{DestPath(u)}/{dest.Id}/health/history", u.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, history.StatusCode);
            var rows = await ReadAsync<List<LinkDestinationHealthHistoryDto>>(history);
            Assert.Contains(rows, r => r.Status == "Unhealthy" && r.Source == "ManualOverride");
        }
        using (var overview = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, $"/api/v1/environments/{u.EnvId}/link-routing/health/overview", u.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, overview.StatusCode);
            var rows = await ReadAsync<List<LinkDestinationHealthOverviewDto>>(overview);
            Assert.Contains(rows, r => r.DestinationId == dest.Id && r.HealthStatus == "Unhealthy");
        }
        // Manual probe with disabled policy returns validation error.
        using (var probeDisabled = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"{DestPath(u)}/{dest.Id}/health/probe", u.Admin))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, probeDisabled.StatusCode);

        // Detach policy then delete it works.
        using (var detach = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Put, $"{DestPath(u)}/{dest.Id}", u.Admin,
                   new { clearHealthCheckPolicy = true }, ifMatch: dest.ETag))
        {
            Assert.Equal(HttpStatusCode.OK, detach.StatusCode);
            dest = await ReadAsync<LinkDestinationDto>(detach);
            Assert.Null(dest.HealthCheckPolicyId);
        }
        using (var del = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Delete, $"/api/v1/environments/{u.EnvId}/link-health-policies/{policy.Id}", u.Admin,
                   ifMatch: updatedPolicy.ETag))
            Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);

        using (var health = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, $"{DestPath(u)}/{dest.Id}/health", u.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, health.StatusCode);
            var h = await ReadAsync<LinkDestinationHealthDto>(health);
            Assert.Equal(dest.LinkId, h.LinkId);
        }
    }

    [Fact]
    public async Task L3_endpoints_enforce_authentication_permissions_and_isolation()
    {
        var u = await SetupAsync("sec");
        var dest = await CreateDestinationAsync(u, "Sec", "https://sec.example.test/landing");

        using (var anonymous = await u.Client.GetAsync(DestPath(u)))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        var viewer = await LinkL2TestHelpers.LoginAsync(u.Client, "viewer@tara.local", "Viewer123!");
        using (var read = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, DestPath(u), viewer))
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        using (var readRules = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, RulesPath(u), viewer))
            Assert.Equal(HttpStatusCode.OK, readRules.StatusCode);
        using (var write = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, DestPath(u), viewer,
                   new { name = "Nope", targetUrl = "https://nope.example.test/x" }))
            Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        using (var sim = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"/api/v1/environments/{u.EnvId}/link-routing/simulate", viewer,
                   new { linkId = u.Link.Id }))
            Assert.Equal(HttpStatusCode.OK, sim.StatusCode);
        using (var validate = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"/api/v1/environments/{u.EnvId}/link-routing/validate", viewer))
            Assert.Equal(HttpStatusCode.Forbidden, validate.StatusCode);

        // Operator in tenant-b without access to link cannot read or modify.
        var tenantAdmin = await LinkL2TestHelpers.LoginAsync(u.Client, "tenant-b@tara.local", "TenantB123!");
        using (var crossGet = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, DestPath(u), tenantAdmin))
            Assert.True(crossGet.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound);
        using (var crossCreate = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, DestPath(u), tenantAdmin,
                   new { name = "Cross", targetUrl = "https://cross.example.test/x" }))
            Assert.True(crossCreate.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound);
        using (var crossSim = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Post, $"/api/v1/environments/{u.EnvId}/link-routing/simulate", tenantAdmin,
                   new { linkId = u.Link.Id }))
            Assert.True(crossSim.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound);

        // Destination from another environment is not addressable via this link URL.
        var other = await SetupAsync("sec2");
        using (var wrongLink = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get, $"{DestPath(u)}/{Guid.NewGuid()}", u.Admin))
            Assert.Equal(HttpStatusCode.NotFound, wrongLink.StatusCode);
        using (var crossLink = await LinkL2TestHelpers.SendAsync(u.Client, HttpMethod.Get,
                   $"/api/v1/environments/{other.EnvId}/links/{other.Link.Id}/destinations/{dest.Id}", u.Admin))
            Assert.Equal(HttpStatusCode.NotFound, crossLink.StatusCode);
    }
}
