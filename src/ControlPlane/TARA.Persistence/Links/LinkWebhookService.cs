using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class SystemLinkHostResolver : ILinkHostResolver
{
    public async Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(host.Trim('[', ']'), out var ip)) return [ip];
        return await Dns.GetHostAddressesAsync(host, cancellationToken);
    }
}

public sealed class LinkWebhookService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkSecretProtector protector,
    LinkEventPublisher events,
    ILinkHostResolver hostResolver,
    LinkEnterprisePolicyService policies,
    IConfiguration configuration)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly ConcurrentDictionary<Guid, CircuitState> Circuits = new();
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> UsageGates = new();
    private static readonly SemaphoreSlim DeliveryConcurrency = new(Math.Clamp(4, 1, 16), 16);
    private static readonly HashSet<string> SensitiveKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "passwordHash", "secret", "token", "credential", "credentials", "authorization", "cookie",
        "apiKey", "webhookSecret", "query", "rawQuery",
    };
    private const int MaxPayloadBytes = 256 * 1024;

    private sealed class CircuitState { public int Failures; public DateTime OpenUntil; }

    public static string CurrentEtag(LinkWebhookSubscriptionRecord row) =>
        LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));

    public async Task<IReadOnlyList<LinkWebhookSubscriptionDto>> ListSubscriptionsAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkWebhookSubscriptions.AsNoTracking().Where(s => s.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(s => s.TenantId == access.TenantId || s.TenantId == null);
        var rows = await query.OrderByDescending(s => s.CreatedUtc).ToListAsync(cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<LinkWebhookSubscriptionDto> GetSubscriptionAsync(LinkAccessContext access, Guid id, CancellationToken cancellationToken)
    {
        var row = await FindSubscriptionAsync(access, id, tracking: false, cancellationToken);
        return Map(row);
    }

    public async Task<LinkWebhookSubscriptionCreatedDto> CreateSubscriptionAsync(
        LinkAccessContext access, SaveLinkWebhookSubscriptionRequest request, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var tenantId = access.IsTenantScoped ? access.TenantId : request.TenantId;
        if (request.TenantId.HasValue && access.IsTenantScoped && request.TenantId != access.TenantId)
            throw new LinkForbiddenException("Cross-tenant webhook is not allowed.");
        if (tenantId.HasValue)
        {
            var exists = await db.Tenants.AsNoTracking().AnyAsync(t => t.EnvironmentId == access.EnvironmentId && t.Id == tenantId, cancellationToken);
            if (!exists) throw new LinkNotFoundException("Tenant was not found.");
        }
        var normalized = ValidateRequest(request);
        if (request.ApplicationId.HasValue)
        {
            var appOk = await db.LinkApplications.AsNoTracking().AnyAsync(a =>
                a.Id == request.ApplicationId.Value && a.EnvironmentId == access.EnvironmentId &&
                (!tenantId.HasValue || a.TenantId == tenantId.Value), cancellationToken);
            if (!appOk) throw new LinkValidationException(["Application was not found for this scope."]);
        }
        var (row, secret) = await policies.ExecuteWithQuotaLockAsync(access.EnvironmentId, tenantId, async () =>
        {
            var max = await policies.GetMaxWebhooksAsync(access.EnvironmentId, tenantId, cancellationToken);
            if (max is { } maxWebhooks)
            {
                var count = await db.LinkWebhookSubscriptions.CountAsync(s =>
                    s.EnvironmentId == access.EnvironmentId && s.TenantId == tenantId, cancellationToken);
                if (count >= maxWebhooks)
                    throw new LinkQuotaExceededException("max_webhooks", maxWebhooks, count);
            }
            var secretValue = GenerateSecret();
            var now = DateTime.UtcNow;
            var record = new LinkWebhookSubscriptionRecord
            {
                Id = Guid.NewGuid(), EnvironmentId = access.EnvironmentId, TenantId = tenantId,
                ApplicationId = request.ApplicationId, Name = normalized.Name, Url = normalized.Url,
                EventTypesJson = LinkEnterpriseJson.Serialize(normalized.EventTypes), Description = normalized.Description,
                SecretProtected = protector.Protect(secretValue), Status = "Active", AllowPrivateNetwork = normalized.AllowPrivateNetwork,
                AllowedPrivateHostsJson = LinkEnterpriseJson.Serialize(normalized.AllowedPrivateHosts),
                MaxAttempts = normalized.MaxAttempts, TimeoutSeconds = normalized.TimeoutSeconds,
                CreatedUtc = now, CreatedBy = access.Actor, UpdatedUtc = now, UpdatedBy = access.Actor, SecretLastRotatedUtc = now,
            };
            db.LinkWebhookSubscriptions.Add(record);
            await db.SaveChangesAsync(cancellationToken);
            await events.PublishAccessAsync(access, "tara.link.webhook.subscription_created", tenantId, null,
                new { subscriptionId = record.Id, name = record.Name, eventTypes = normalized.EventTypes }, cancellationToken);
            return (record, secretValue);
        }, cancellationToken);
        return new LinkWebhookSubscriptionCreatedDto(Map(row), secret);
    }

    public async Task<LinkWebhookSubscriptionDto> UpdateSubscriptionAsync(
        LinkAccessContext access, Guid id, SaveLinkWebhookSubscriptionRequest request, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindSubscriptionAsync(access, id, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        var normalized = ValidateRequest(request);
        if (request.TenantId.HasValue && request.TenantId != row.TenantId)
            throw new LinkValidationException(["Webhook tenant scope cannot be changed."]);
        row.Name = normalized.Name;
        row.Url = normalized.Url;
        row.EventTypesJson = LinkEnterpriseJson.Serialize(normalized.EventTypes);
        row.Description = normalized.Description;
        row.AllowPrivateNetwork = normalized.AllowPrivateNetwork;
        row.AllowedPrivateHostsJson = LinkEnterpriseJson.Serialize(normalized.AllowedPrivateHosts);
        row.MaxAttempts = normalized.MaxAttempts;
        row.TimeoutSeconds = normalized.TimeoutSeconds;
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The webhook subscription was modified by another request.");
        }
        await events.PublishAccessAsync(access, "tara.link.webhook.subscription_updated", row.TenantId, null,
            new { subscriptionId = row.Id }, cancellationToken);
        return await GetSubscriptionAsync(access, id, cancellationToken);
    }

    public Task<LinkWebhookSubscriptionDto> PauseAsync(LinkAccessContext access, Guid id, string? ifMatch, CancellationToken cancellationToken) =>
        SetStatusAsync(access, id, ifMatch, "Paused", cancellationToken);

    public Task<LinkWebhookSubscriptionDto> ResumeAsync(LinkAccessContext access, Guid id, string? ifMatch, CancellationToken cancellationToken) =>
        SetStatusAsync(access, id, ifMatch, "Active", cancellationToken);

    private async Task<LinkWebhookSubscriptionDto> SetStatusAsync(LinkAccessContext access, Guid id, string? ifMatch, string status, CancellationToken cancellationToken)
    {
        var row = await FindSubscriptionAsync(access, id, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        row.Status = status;
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.webhook.subscription_" + status.ToLowerInvariant(), row.TenantId, null,
            new { subscriptionId = row.Id, status }, cancellationToken);
        return await GetSubscriptionAsync(access, id, cancellationToken);
    }

    public async Task<LinkWebhookSubscriptionCreatedDto> RotateSecretAsync(LinkAccessContext access, Guid id, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindSubscriptionAsync(access, id, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        var secret = GenerateSecret();
        row.SecretProtected = protector.Protect(secret);
        row.SecretLastRotatedUtc = DateTime.UtcNow;
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.webhook.secret_rotated", row.TenantId, null,
            new { subscriptionId = row.Id }, cancellationToken);
        return new LinkWebhookSubscriptionCreatedDto(await GetSubscriptionAsync(access, id, cancellationToken), secret);
    }

    public async Task DeleteSubscriptionAsync(LinkAccessContext access, Guid id, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindSubscriptionAsync(access, id, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        db.LinkWebhookSubscriptions.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.webhook.subscription_deleted", row.TenantId, null,
            new { subscriptionId = id }, cancellationToken);
    }

    public async Task<LinkWebhookTestResultDto> SendTestAsync(LinkAccessContext access, Guid id, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindSubscriptionAsync(access, id, tracking: false, cancellationToken);
        if (!string.IsNullOrWhiteSpace(ifMatch)) LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        var eventId = Guid.NewGuid();
        var envelope = new LinkEventEnvelope(eventId, LinkEventCatalog.WebhookTest, 1, row.TenantId ?? Guid.Empty,
            row.EnvironmentId, null, DateTime.UtcNow, access.TraceId, row.Id.ToString("D"), new { test = true, subscriptionId = row.Id });
        var payload = JsonSerializer.Serialize(envelope, JsonOptions);
        var testClaimToken = Guid.NewGuid();
        var delivery = new LinkWebhookDeliveryRecord
        {
            Id = Guid.NewGuid(), EnvironmentId = row.EnvironmentId, TenantId = row.TenantId, SubscriptionId = row.Id,
            EventId = eventId, EventType = LinkEventCatalog.WebhookTest, Payload = payload, Status = "Pending",
            MaxAttempts = row.MaxAttempts, CreatedUtc = DateTime.UtcNow, NextAttemptUtc = DateTime.UtcNow,
            // Hold a short lease so background workers cannot also claim this synchronous test delivery.
            ClaimedBy = LinkWorkOwner.Current, ClaimToken = testClaimToken, ClaimedUntilUtc = DateTime.UtcNow.AddSeconds(60),
        };
        db.LinkWebhookDeliveries.Add(delivery);
        await db.SaveChangesAsync(cancellationToken);
        await ProcessDeliveryAsync(delivery, row, cancellationToken);
        delivery.ClaimedBy = null;
        delivery.ClaimToken = null;
        delivery.ClaimedUntilUtc = null;
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.webhook.test_sent", row.TenantId, null,
            new { subscriptionId = row.Id, deliveryId = delivery.Id, delivery.Status }, cancellationToken);
        return new LinkWebhookTestResultDto(delivery.Status == "Succeeded", delivery.LastStatusCode, delivery.LastError, delivery.Id,
            TimeSpan.FromMilliseconds(delivery.LastAttemptUtc.HasValue ? Math.Max(0, (delivery.LastAttemptUtc.Value - delivery.CreatedUtc).TotalMilliseconds) : 0));
    }

    public async Task<IReadOnlyList<LinkWebhookDeliveryDto>> ListDeliveriesAsync(
        LinkAccessContext access, Guid? subscriptionId, string? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkWebhookDeliveries.AsNoTracking().Where(d => d.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(d => d.TenantId == access.TenantId);
        if (subscriptionId.HasValue) query = query.Where(d => d.SubscriptionId == subscriptionId.Value);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(d => d.Status == status);
        var rows = await query.OrderByDescending(d => d.CreatedUtc)
            .Skip((Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 100))
            .Take(Math.Clamp(pageSize, 1, 100)).ToListAsync(cancellationToken);
        return rows.Select(MapDelivery).ToList();
    }

    public async Task<LinkWebhookDeliveryDetailDto> GetDeliveryAsync(LinkAccessContext access, Guid deliveryId, CancellationToken cancellationToken)
    {
        var row = await FindDeliveryAsync(access, deliveryId, cancellationToken);
        var preview = row.Payload.Length > 4000 ? row.Payload[..4000] : row.Payload;
        var sha = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(row.Payload))).ToLowerInvariant();
        return new LinkWebhookDeliveryDetailDto(MapDelivery(row), preview, sha);
    }

    public async Task<LinkWebhookDeliveryDto> RetryDeliveryAsync(LinkAccessContext access, Guid deliveryId, CancellationToken cancellationToken)
    {
        var original = await FindDeliveryAsync(access, deliveryId, cancellationToken);
        if (original.Status != "DeadLettered" && original.Status != "Failed" && original.Status != "Retrying")
            throw new LinkConflictException("Only failed, retrying or dead-lettered deliveries can be replayed.", "delivery_not_retryable");
        var subscription = await db.LinkWebhookSubscriptions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == original.SubscriptionId, cancellationToken)
            ?? throw new LinkNotFoundException("Webhook subscription was not found.");
        if (subscription.Status != "Active")
            throw new LinkConflictException("Webhook subscription is not active.", "subscription_not_active");
        var replay = new LinkWebhookDeliveryRecord
        {
            Id = Guid.NewGuid(), EnvironmentId = original.EnvironmentId, TenantId = original.TenantId,
            SubscriptionId = original.SubscriptionId, EventId = original.EventId, EventType = original.EventType,
            Payload = original.Payload, Status = "Pending", MaxAttempts = original.MaxAttempts, CreatedUtc = DateTime.UtcNow,
            NextAttemptUtc = DateTime.UtcNow, ReplayOfDeliveryId = original.Id,
        };
        db.LinkWebhookDeliveries.Add(replay);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.webhook.delivery_replayed", original.TenantId, null,
            new { deliveryId = original.Id, replayDeliveryId = replay.Id, eventId = original.EventId }, cancellationToken);
        return MapDelivery(replay);
    }

    public async Task<LinkWebhookStatsDto> GetStatsAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var subs = db.LinkWebhookSubscriptions.AsNoTracking().Where(s => s.EnvironmentId == access.EnvironmentId);
        var deliveries = db.LinkWebhookDeliveries.AsNoTracking().Where(d => d.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
        {
            subs = subs.Where(s => s.TenantId == access.TenantId || s.TenantId == null);
            deliveries = deliveries.Where(d => d.TenantId == access.TenantId);
        }
        var active = await subs.CountAsync(s => s.Status == "Active", cancellationToken);
        var paused = await subs.CountAsync(s => s.Status == "Paused", cancellationToken);
        var pending = await deliveries.CountAsync(d => d.Status == "Pending", cancellationToken);
        var retrying = await deliveries.CountAsync(d => d.Status == "Retrying", cancellationToken);
        var succeeded = await deliveries.CountAsync(d => d.Status == "Succeeded", cancellationToken);
        var dead = await deliveries.CountAsync(d => d.Status == "DeadLettered", cancellationToken);
        var total = succeeded + dead + pending + retrying;
        return new LinkWebhookStatsDto(active, paused, pending, retrying, succeeded, dead,
            total == 0 ? 100 : Math.Round(succeeded * 100.0 / total, 2), DateTime.UtcNow);
    }

    public async Task<int> FanoutFromOutboxAsync(Guid outboxEventId, string eventType, string payloadJson, CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("Tara:Link:Enterprise:Enabled", false) ||
            !configuration.GetValue("Tara:Link:Enterprise:WebhooksEnabled", false))
            return 0;
        JsonNode? node;
        try { node = JsonNode.Parse(payloadJson); }
        catch (JsonException) { return 0; }
        if (node is not JsonObject obj) return 0;
        if (!Guid.TryParse(GetString(obj, "environmentId"), out var environmentId)) return 0;
        Guid? tenantId = Guid.TryParse(GetString(obj, "tenantId"), out var t) && t != Guid.Empty ? t : null;
        if (!Guid.TryParse(GetString(obj, "eventId"), out var eventId)) eventId = outboxEventId;
        var sanitized = Sanitize(obj) as JsonObject ?? new JsonObject();
        JsonObject envelope;
        if (sanitized.ContainsKey("eventType") && sanitized.ContainsKey("eventVersion") && sanitized.ContainsKey("data"))
        {
            envelope = sanitized;
        }
        else
        {
            Guid? linkId = Guid.TryParse(GetString(obj, "linkId"), out var l) ? l : null;
            envelope = new JsonObject
            {
                ["eventId"] = eventId, ["eventType"] = eventType, ["eventVersion"] = 1,
                ["tenantId"] = tenantId, ["environmentId"] = environmentId, ["linkId"] = linkId,
                ["occurredUtc"] = DateTime.UtcNow, ["correlationId"] = GetString(obj, "correlationId") ?? GetString(obj, "traceId"),
                ["subjectId"] = GetString(obj, "subjectId") ?? linkId?.ToString("D"), ["data"] = sanitized,
            };
        }
        var body = envelope.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (Encoding.UTF8.GetByteCount(body) > MaxPayloadBytes) return 0;
        var subs = await db.LinkWebhookSubscriptions.AsNoTracking()
            .Where(s => s.EnvironmentId == environmentId && s.Status == "Active" &&
                        (s.TenantId == null || s.TenantId == tenantId))
            .ToListAsync(cancellationToken);
        var created = 0;
        foreach (var sub in subs)
        {
            var types = LinkEnterpriseJson.ReadStringList(sub.EventTypesJson);
            if (!types.Any(x => x == "*" || string.Equals(x, eventType, StringComparison.OrdinalIgnoreCase))) continue;
            var exists = await db.LinkWebhookDeliveries.AnyAsync(d =>
                d.SubscriptionId == sub.Id && d.EventId == eventId && d.ReplayOfDeliveryId == null, cancellationToken);
            if (exists) continue;
            db.LinkWebhookDeliveries.Add(new LinkWebhookDeliveryRecord
            {
                Id = Guid.NewGuid(), EnvironmentId = environmentId, TenantId = tenantId, SubscriptionId = sub.Id,
                EventId = eventId, EventType = eventType, Payload = body, Status = "Pending", MaxAttempts = sub.MaxAttempts,
                CreatedUtc = DateTime.UtcNow, NextAttemptUtc = DateTime.UtcNow,
            });
            created++;
        }
        if (created > 0) await db.SaveChangesAsync(cancellationToken);
        return created;
    }

    public async Task<int> ProcessDueDeliveriesAsync(int batchSize, CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("Tara:Link:Enterprise:Enabled", false) ||
            !configuration.GetValue("Tara:Link:Enterprise:WebhooksEnabled", false))
            return 0;
        var batch = Math.Clamp(batchSize, 1, 100);
        var leaseSeconds = Math.Clamp(configuration.GetValue("Tara:Link:Webhooks:WorkerLeaseSeconds", 120), 10, 900);
        var candidates = await db.LinkWebhookDeliveries.AsNoTracking()
            .Where(d => (d.Status == "Pending" || d.Status == "Retrying") && d.NextAttemptUtc != null && d.NextAttemptUtc <= DateTime.UtcNow)
            .OrderBy(d => d.NextAttemptUtc).Take(batch)
            .Select(d => d.Id).ToListAsync(cancellationToken);
        if (candidates.Count == 0) return 0;
        var processed = 0;
        await DeliveryConcurrency.WaitAsync(cancellationToken);
        try
        {
            foreach (var deliveryId in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var claimNow = DateTime.UtcNow;
                var token = await LinkWorkClaim.TryClaimWebhookDeliveryAsync(db, deliveryId, claimNow, claimNow.AddSeconds(leaseSeconds), cancellationToken);
                if (token is null) continue;
                var tokenValue = token.Value;
                var owner = LinkWorkOwner.Current;
                var delivery = await db.LinkWebhookDeliveries.FirstOrDefaultAsync(d =>
                    d.Id == deliveryId && d.ClaimToken == tokenValue && d.ClaimedBy == owner, cancellationToken);
                if (delivery is null) continue;
                var sub = await db.LinkWebhookSubscriptions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == delivery.SubscriptionId, cancellationToken);
                if (sub is null)
                {
                    delivery.Status = "DeadLettered";
                    delivery.LastError = "subscription_missing";
                    delivery.NextAttemptUtc = null;
                }
                else if (sub.Status != "Active")
                {
                    delivery.NextAttemptUtc = DateTime.UtcNow.AddSeconds(60);
                }
                else
                {
                    await ProcessDeliveryAsync(delivery, sub, cancellationToken);
                }
                delivery.ClaimedBy = null;
                delivery.ClaimToken = null;
                delivery.ClaimedUntilUtc = null;
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                    processed++;
                }
                catch (DbUpdateConcurrencyException)
                {
                    // Lease expired and another worker claimed the row; discard this stale result.
                    db.ChangeTracker.Clear();
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            db.ChangeTracker.Clear();
            throw;
        }
        finally { DeliveryConcurrency.Release(); }
        return processed;
    }

    private async Task ProcessDeliveryAsync(LinkWebhookDeliveryRecord delivery, LinkWebhookSubscriptionRecord sub, CancellationToken cancellationToken)
    {
        var circuit = Circuits.GetOrAdd(sub.Id, _ => new CircuitState());
        if (circuit.OpenUntil > DateTime.UtcNow)
        {
            delivery.NextAttemptUtc = circuit.OpenUntil;
            return;
        }
        delivery.Attempts += 1;
        delivery.LastAttemptUtc = DateTime.UtcNow;
        delivery.LastError = null;
        delivery.LastStatusCode = null;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (!Uri.TryCreate(sub.Url, UriKind.Absolute, out var target) ||
                !(target.Scheme == Uri.UriSchemeHttp || target.Scheme == Uri.UriSchemeHttps) ||
                !string.IsNullOrEmpty(target.UserInfo))
            {
                MarkPermanentFailure(delivery, "ssrf_invalid_url");
                return;
            }
            var validated = await ValidateUrlAsync(target, sub, cancellationToken);
            if (!validated.Allowed || validated.Address is null)
            {
                MarkPermanentFailure(delivery, validated.Error ?? "ssrf_blocked");
                return;
            }
            var secret = protector.Unprotect(sub.SecretProtected);
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
            var bodyBytes = Encoding.UTF8.GetBytes(delivery.Payload);
            var canonical = $"{timestamp}.{delivery.EventId:D}.{delivery.Payload}";
            var signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
            using var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.None,
                MaxResponseHeadersLength = 16,
                ConnectCallback = async (context, ct) =>
                {
                    var socket = new Socket(validated.Address!.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                    await socket.ConnectAsync(new IPEndPoint(validated.Address, context.DnsEndPoint.Port), ct);
                    return new NetworkStream(socket, ownsSocket: true);
                },
            };
            using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(sub.TimeoutSeconds, 1, 30)));
            using var request = new HttpRequestMessage(HttpMethod.Post, target) { Content = new ByteArrayContent(bodyBytes) };
            request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
            request.Headers.TryAddWithoutValidation("User-Agent", "TARA-Link-Webhook/1.0");
            request.Headers.TryAddWithoutValidation("X-Tara-Event-Id", delivery.EventId.ToString("D"));
            request.Headers.TryAddWithoutValidation("X-Tara-Event-Type", delivery.EventType);
            request.Headers.TryAddWithoutValidation("X-Tara-Delivery-Id", delivery.Id.ToString("D"));
            request.Headers.TryAddWithoutValidation("X-Tara-Timestamp", timestamp);
            request.Headers.TryAddWithoutValidation("X-Tara-Signature", $"sha256={signature}");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            delivery.LastStatusCode = (int)response.StatusCode;
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            var buffer = new byte[8192];
            var total = 0;
            while (true)
            {
                var read = await stream.ReadAsync(buffer, timeout.Token);
                if (read <= 0) break;
                total += read;
                if (total > 64 * 1024) break;
            }
            if (response.IsSuccessStatusCode)
            {
                delivery.Status = "Succeeded";
                delivery.DeliveredUtc = DateTime.UtcNow;
                delivery.NextAttemptUtc = null;
                delivery.ConsecutiveFailures = 0;
                delivery.LastError = null;
                lock (circuit) circuit.Failures = 0;
                return;
            }
            delivery.LastError = $"http_{(int)response.StatusCode}";
            await FailAttemptAsync(delivery, sub, circuit, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            delivery.LastError = "timeout";
            await FailAttemptAsync(delivery, sub, circuit, cancellationToken);
        }
        catch (Exception)
        {
            delivery.LastError = "delivery_failed";
            await FailAttemptAsync(delivery, sub, circuit, cancellationToken);
        }
    }

    private void MarkPermanentFailure(LinkWebhookDeliveryRecord delivery, string error)
    {
        delivery.Status = "DeadLettered";
        delivery.LastError = error.Length > 512 ? error[..512] : error;
        delivery.NextAttemptUtc = null;
        delivery.ConsecutiveFailures += 1;
    }

    private async Task FailAttemptAsync(LinkWebhookDeliveryRecord delivery, LinkWebhookSubscriptionRecord sub, CircuitState circuit, CancellationToken cancellationToken)
    {
        delivery.ConsecutiveFailures += 1;
        lock (circuit)
        {
            circuit.Failures++;
            if (circuit.Failures >= Math.Clamp(configuration.GetValue("Tara:Link:Webhooks:CircuitBreakerFailures", 5), 1, 100))
            {
                circuit.OpenUntil = DateTime.UtcNow.AddSeconds(Math.Clamp(configuration.GetValue("Tara:Link:Webhooks:CircuitBreakerSeconds", 30), 1, 3600));
                circuit.Failures = 0;
            }
        }
        if (delivery.Attempts >= delivery.MaxAttempts)
        {
            delivery.Status = "DeadLettered";
            delivery.NextAttemptUtc = null;
            await events.PublishAsync(delivery.EnvironmentId, delivery.TenantId, LinkEventCatalog.WebhookDeliveryFailed, null,
                new { deliveryId = delivery.Id, subscriptionId = delivery.SubscriptionId, eventId = delivery.EventId, eventType = delivery.EventType, attempts = delivery.Attempts, error = delivery.LastError },
                null, delivery.Id.ToString("D"), cancellationToken);
            return;
        }
        delivery.Status = "Retrying";
        var baseDelay = Math.Min(300, Math.Pow(2, Math.Min(delivery.Attempts, 8)));
        var jitter = 0.8 + Random.Shared.NextDouble() * 0.4;
        delivery.NextAttemptUtc = DateTime.UtcNow.AddSeconds(baseDelay * jitter);
    }

    public static bool VerifySignature(string secret, string timestamp, Guid eventId, string body, string signatureHeader)
    {
        var supplied = signatureHeader.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase)
            ? signatureHeader[7..] : signatureHeader;
        var canonical = $"{timestamp}.{eventId:D}.{body}";
        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(supplied.ToLowerInvariant()));
    }

    private async Task<(bool Allowed, IPAddress? Address, string? Error)> ValidateUrlAsync(Uri target, LinkWebhookSubscriptionRecord sub, CancellationToken cancellationToken)
    {
        var host = target.Host.Trim().TrimEnd('.').ToLowerInvariant();
        if (LinkAddressPolicy.IsBlockedMetadataHost(host)) return (false, null, "ssrf_metadata_blocked");
        IPAddress[] addresses;
        try { addresses = await hostResolver.ResolveAsync(host, cancellationToken); }
        catch (Exception ex) when (ex is not OperationCanceledException) { return (false, null, "dns_failure"); }
        var allowedPrivate = LinkEnterpriseJson.ReadStringList(sub.AllowedPrivateHostsJson);
        return LinkAddressPolicy.InspectAddresses(host, addresses, sub.AllowPrivateNetwork, allowedPrivate);
    }

    private async Task<LinkWebhookSubscriptionRecord> FindSubscriptionAsync(LinkAccessContext access, Guid id, bool tracking, CancellationToken cancellationToken)
    {
        var query = db.LinkWebhookSubscriptions.Where(s => s.Id == id && s.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(s => s.TenantId == access.TenantId || s.TenantId == null);
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(cancellationToken) ?? throw new LinkNotFoundException("Webhook subscription was not found.");
    }

    private async Task<LinkWebhookDeliveryRecord> FindDeliveryAsync(LinkAccessContext access, Guid deliveryId, CancellationToken cancellationToken)
    {
        var query = db.LinkWebhookDeliveries.AsNoTracking().Where(d => d.Id == deliveryId && d.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(d => d.TenantId == access.TenantId || d.TenantId == null);
        return await query.FirstOrDefaultAsync(cancellationToken) ?? throw new LinkNotFoundException("Webhook delivery was not found.");
    }

    private NormalizedWebhook ValidateRequest(SaveLinkWebhookSubscriptionRequest request)
    {
        var errors = new List<string>();
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 128 || name.Any(char.IsControl)) errors.Add("Webhook name must be between 1 and 128 characters.");
        if (!Uri.TryCreate(request.Url?.Trim(), UriKind.Absolute, out var uri) ||
            !(uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) || !string.IsNullOrEmpty(uri.UserInfo) ||
            uri.Host.Length == 0)
            errors.Add("Webhook Url must be an absolute http/https URL without userinfo.");
        else if (uri.Host.Length > 253) errors.Add("Webhook host is too long.");
        var types = (request.EventTypes ?? []).Select(e => e?.Trim() ?? string.Empty).Where(e => e.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (types.Count is 0 or > 50) errors.Add("At least one and at most 50 event types are required.");
        if (types.Any(e => !LinkEventCatalog.IsSupported(e))) errors.Add("One or more event types are not in the supported event catalog.");
        if (request.Description is { Length: > 1000 }) errors.Add("Description must be at most 1000 characters.");
        if (request.MaxAttempts is < 1 or > 10) errors.Add("MaxAttempts must be between 1 and 10.");
        if (request.TimeoutSeconds is < 1 or > 30) errors.Add("TimeoutSeconds must be between 1 and 30.");
        var hosts = (request.AllowedPrivateHosts ?? []).Select(h => h?.Trim().TrimEnd('.').ToLowerInvariant() ?? string.Empty)
            .Where(h => h.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (hosts.Count > 20) errors.Add("At most 20 AllowedPrivateHosts entries are allowed.");
        if (hosts.Any(h => h.Contains('/') || h.Contains('*') || h.Any(char.IsWhiteSpace) || h.Any(char.IsControl)))
            errors.Add("AllowedPrivateHosts must contain exact hostnames or IP addresses, not wildcards/CIDRs.");
        if (request.AllowPrivateNetwork)
        {
            if (!configuration.GetValue("Tara:Link:Webhooks:AllowPrivateNetworks", false))
                errors.Add("Private network webhooks are disabled by configuration.");
            if (hosts.Count == 0) errors.Add("AllowedPrivateHosts is required when AllowPrivateNetwork is true.");
        }
        if (errors.Count > 0) throw new LinkValidationException(errors);
        return new NormalizedWebhook(name, uri!.AbsoluteUri, types, string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            request.AllowPrivateNetwork, hosts, request.MaxAttempts, request.TimeoutSeconds);
    }

    private static string GenerateSecret() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string? GetString(JsonObject obj, string name) =>
        obj.TryGetPropertyValue(name, out var node) && node is JsonValue value && value.TryGetValue<string>(out var s) ? s : null;

    private static JsonNode? Sanitize(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            var clean = new JsonObject();
            foreach (var pair in obj)
            {
                if (SensitiveKeys.Contains(pair.Key)) continue;
                clean[pair.Key] = Sanitize(pair.Value);
            }
            return clean;
        }
        if (node is JsonArray arr)
        {
            var clean = new JsonArray();
            foreach (var item in arr) clean.Add(Sanitize(item));
            return clean;
        }
        return node?.DeepClone();
    }

    public static LinkWebhookSubscriptionDto Map(LinkWebhookSubscriptionRecord row) =>
        new(row.Id, row.EnvironmentId, row.TenantId, row.ApplicationId, row.Name, row.Url,
            LinkEnterpriseJson.ReadStringList(row.EventTypesJson), row.Status, row.Description,
            row.AllowPrivateNetwork, LinkEnterpriseJson.ReadStringList(row.AllowedPrivateHostsJson),
            row.MaxAttempts, row.TimeoutSeconds, row.CreatedUtc, row.UpdatedUtc, row.CreatedBy, row.UpdatedBy,
            row.SecretLastRotatedUtc, CurrentEtag(row));

    public static LinkWebhookDeliveryDto MapDelivery(LinkWebhookDeliveryRecord row) =>
        new(row.Id, row.SubscriptionId, row.EventId, row.EventType, row.Status, row.Attempts, row.MaxAttempts,
            row.LastStatusCode, row.LastError, row.CreatedUtc, row.LastAttemptUtc, row.NextAttemptUtc, row.DeliveredUtc, row.ReplayOfDeliveryId);

    private sealed record NormalizedWebhook(
        string Name, string Url, IReadOnlyList<string> EventTypes, string? Description, bool AllowPrivateNetwork,
        IReadOnlyList<string> AllowedPrivateHosts, int MaxAttempts, int TimeoutSeconds);
}
