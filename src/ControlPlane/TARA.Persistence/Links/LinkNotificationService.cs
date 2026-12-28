using System.Collections.Concurrent;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed record LinkRasaNotificationMessage(
    string Channel,
    string RecipientRef,
    string? TemplateRef,
    string Subject,
    string BodySummary,
    string Severity,
    IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record LinkRasaSendResult(bool Success, bool Simulated, string? ProviderMessageId, string? Error);

public interface ILinkRasaNotificationClient
{
    Task<LinkRasaSendResult> SendAsync(LinkRasaNotificationMessage message, CancellationToken cancellationToken);
}

/// <summary>
/// Configurable HTTP adapter for the organization RASA notification service.
/// Real endpoint/payload contract has not been verified in this environment; actual integration is Pending operational validation.
/// When disabled (default) the standard test double is used and deliveries are marked Simulated, never Sent.
/// </summary>
public sealed class ConfigurableRasaNotificationClient(IConfiguration configuration) : ILinkRasaNotificationClient
{
    public async Task<LinkRasaSendResult> SendAsync(LinkRasaNotificationMessage message, CancellationToken cancellationToken)
    {
        var enabled = configuration.GetValue("Tara:Integrations:Rasa:Enabled", false);
        var baseUrl = configuration["Tara:Integrations:Rasa:BaseUrl"];
        if (!enabled || string.IsNullOrWhiteSpace(baseUrl))
        {
            return new LinkRasaSendResult(
                true,
                Simulated: true,
                ProviderMessageId: $"testdouble-{Guid.NewGuid():N}",
                Error: null);
        }
        try
        {
            var path = configuration["Tara:Integrations:Rasa:SendPath"] ?? "/api/v1/notifications/send";
            var url = baseUrl.TrimEnd('/') + "/" + path.TrimStart('/');
            if (!Uri.TryCreate(url, UriKind.Absolute, out var target) ||
                !(target.Scheme == Uri.UriSchemeHttp || target.Scheme == Uri.UriSchemeHttps) ||
                !string.IsNullOrEmpty(target.UserInfo))
                return new LinkRasaSendResult(false, false, null, "rasa_invalid_url");
            var host = target.Host.Trim().TrimEnd('.').ToLowerInvariant();
            if (TARA.Common.Links.LinkAddressPolicy.IsBlockedMetadataHost(host))
                return new LinkRasaSendResult(false, false, null, "rasa_ssrf_metadata_blocked");
            System.Net.IPAddress[] addresses;
            try { addresses = await new SystemLinkHostResolver().ResolveAsync(host, cancellationToken); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return new LinkRasaSendResult(false, false, null, "rasa_dns_failure");
            }
            var allowPrivate = configuration.GetValue("Tara:Integrations:Rasa:AllowPrivateNetwork", false);
            var allowedHosts = (configuration["Tara:Integrations:Rasa:AllowedPrivateHosts"] ?? string.Empty)
                .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(h => h.ToLowerInvariant()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var validated = TARA.Common.Links.LinkAddressPolicy.InspectAddresses(host, addresses, allowPrivate, allowedHosts);
            if (!validated.Allowed || validated.Address is null)
                return new LinkRasaSendResult(false, false, null, validated.Error ?? "rasa_ssrf_blocked");
            var timeoutSeconds = Math.Clamp(configuration.GetValue("Tara:Integrations:Rasa:TimeoutSeconds", 5), 1, 30);
            using var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = System.Net.DecompressionMethods.None,
                ConnectTimeout = TimeSpan.FromSeconds(timeoutSeconds),
                ConnectCallback = async (context, ct) =>
                {
                    var socket = new System.Net.Sockets.Socket(validated.Address.AddressFamily, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp) { NoDelay = true };
                    await socket.ConnectAsync(new System.Net.IPEndPoint(validated.Address, context.DnsEndPoint.Port), ct);
                    return new System.Net.Sockets.NetworkStream(socket, ownsSocket: true);
                },
            };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(JsonSerializer.Serialize(new
                {
                    channel = message.Channel,
                    recipientRef = message.RecipientRef,
                    templateRef = message.TemplateRef,
                    subject = message.Subject,
                    body = message.BodySummary,
                    severity = message.Severity,
                    metadata = message.Metadata ?? new Dictionary<string, string>(),
                }, new JsonSerializerOptions(JsonSerializerDefaults.Web)), Encoding.UTF8, "application/json"),
            };
            var apiKey = configuration["Tara:Integrations:Rasa:ApiKey"];
            if (!string.IsNullOrWhiteSpace(apiKey))
                request.Headers.TryAddWithoutValidation("X-TARA-RASA-API-KEY", apiKey);
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return new LinkRasaSendResult(false, false, null, $"rasa_http_{(int)response.StatusCode}");
            byte[] responseBytes;
            using (var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken))
            using (var ms = new System.IO.MemoryStream())
            {
                var buffer = new byte[4096];
                int read;
                while ((read = await responseStream.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    if (ms.Length + read > 64 * 1024) break;
                    ms.Write(buffer, 0, read);
                }
                responseBytes = ms.ToArray();
            }
            var body = Encoding.UTF8.GetString(responseBytes);
            var messageId = $"rasa-{Guid.NewGuid():N}";
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("messageId", out var id) && id.ValueKind == JsonValueKind.String)
                    messageId = id.GetString() ?? messageId;
            }
            catch (JsonException) { }
            return new LinkRasaSendResult(true, false, messageId, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return new LinkRasaSendResult(false, false, null, "rasa_request_failed");
        }
    }
}

public sealed class LinkNotificationService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkEventPublisher events,
    ILinkRasaNotificationClient rasa,
    IConfiguration configuration)
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(StringComparer.Ordinal);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly SemaphoreSlim SendConcurrency = new(4, 4);

    public static string CurrentEtag(LinkNotificationRuleRecord row) =>
        LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));

    public async Task<IReadOnlyList<LinkNotificationRuleDto>> ListRulesAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkNotificationRules.AsNoTracking().Where(r => r.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(r => r.TenantId == null || r.TenantId == access.TenantId);
        var rows = await query.OrderByDescending(r => r.CreatedUtc).ToListAsync(cancellationToken);
        return rows.Select(MapRule).ToList();
    }

    public async Task<LinkNotificationRuleDto> GetRuleAsync(LinkAccessContext access, Guid id, CancellationToken cancellationToken)
    {
        var row = await db.LinkNotificationRules.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id && r.EnvironmentId == access.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("Notification rule was not found.");
        if (access.IsTenantScoped && row.TenantId is not null && row.TenantId != access.TenantId) throw new LinkNotFoundException("Notification rule was not found.");
        return MapRule(row);
    }

    public async Task<LinkNotificationRuleDto> CreateRuleAsync(LinkAccessContext access, SaveLinkNotificationRuleRequest request, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var tenantId = access.IsTenantScoped ? access.TenantId : request.TenantId;
        if (request.TenantId.HasValue && access.IsTenantScoped && request.TenantId != access.TenantId) throw new LinkForbiddenException("Cross-tenant notification rule is not allowed.");
        if (tenantId.HasValue && !await db.Tenants.AsNoTracking().AnyAsync(t => t.EnvironmentId == access.EnvironmentId && t.Id == tenantId, cancellationToken))
            throw new LinkNotFoundException("Tenant was not found.");
        var normalized = ValidateRule(request);
        var now = DateTime.UtcNow;
        var row = new LinkNotificationRuleRecord
        {
            Id = Guid.NewGuid(), EnvironmentId = access.EnvironmentId, TenantId = tenantId, Name = normalized.Name,
            EventType = normalized.EventType, Channel = normalized.Channel, Severity = normalized.Severity,
            RecipientRefsJson = LinkEnterpriseJson.Serialize(normalized.Recipients), TemplateRef = normalized.TemplateRef,
            Enabled = request.Enabled, DedupWindowSeconds = request.DedupWindowSeconds, CooldownSeconds = request.CooldownSeconds,
            CreatedUtc = now, CreatedBy = access.Actor, UpdatedUtc = now, UpdatedBy = access.Actor,
        };
        db.LinkNotificationRules.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.notification_rule.created", tenantId, null,
            new { ruleId = row.Id, eventType = row.EventType }, cancellationToken);
        return MapRule(row);
    }

    public async Task<LinkNotificationRuleDto> UpdateRuleAsync(LinkAccessContext access, Guid id, SaveLinkNotificationRuleRequest request, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindRuleAsync(access, id, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        if (request.TenantId.HasValue && request.TenantId != row.TenantId) throw new LinkValidationException(["Rule tenant scope cannot be changed."]);
        var normalized = ValidateRule(request);
        row.Name = normalized.Name;
        row.EventType = normalized.EventType;
        row.Channel = normalized.Channel;
        row.Severity = normalized.Severity;
        row.RecipientRefsJson = LinkEnterpriseJson.Serialize(normalized.Recipients);
        row.TemplateRef = normalized.TemplateRef;
        row.Enabled = request.Enabled;
        row.DedupWindowSeconds = request.DedupWindowSeconds;
        row.CooldownSeconds = request.CooldownSeconds;
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        await db.SaveChangesAsync(cancellationToken);
        return await GetRuleAsync(access, id, cancellationToken);
    }

    public async Task DeleteRuleAsync(LinkAccessContext access, Guid id, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindRuleAsync(access, id, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        db.LinkNotificationRules.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.notification_rule.deleted", row.TenantId, null,
            new { ruleId = id }, cancellationToken);
    }

    public async Task<IReadOnlyList<LinkNotificationDto>> ListNotificationsAsync(
        LinkAccessContext access, string? status, Guid? ruleId, int page, int pageSize, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkNotifications.AsNoTracking().Where(n => n.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(n => n.TenantId == access.TenantId);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(n => n.Status == status);
        if (ruleId.HasValue) query = query.Where(n => n.RuleId == ruleId.Value);
        var rows = await query.OrderByDescending(n => n.CreatedUtc)
            .Skip((Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 100))
            .Take(Math.Clamp(pageSize, 1, 100)).ToListAsync(cancellationToken);
        return rows.Select(MapNotification).ToList();
    }

    public async Task<int> EnqueueFromOutboxAsync(Guid outboxEventId, string eventType, string payloadJson, CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("Tara:Link:Enterprise:Enabled", false) ||
            !configuration.GetValue("Tara:Link:Enterprise:NotificationsEnabled", false))
            return 0;
        JsonObject? obj;
        try { obj = JsonNode.Parse(payloadJson) as JsonObject; }
        catch (JsonException) { return 0; }
        if (obj is null) return 0;
        if (!Guid.TryParse(GetString(obj, "environmentId"), out var environmentId)) return 0;
        Guid? tenantId = Guid.TryParse(GetString(obj, "tenantId"), out var t) && t != Guid.Empty ? t : null;
        Guid? linkId = Guid.TryParse(GetString(obj, "linkId"), out var l) ? l : null;
        if (!Guid.TryParse(GetString(obj, "eventId"), out var eventId)) eventId = outboxEventId;
        var rules = await db.LinkNotificationRules.AsNoTracking()
            .Where(r => r.EnvironmentId == environmentId && r.Enabled &&
                        (r.TenantId == null || r.TenantId == tenantId) &&
                        (r.EventType == eventType || r.EventType == LinkEventCatalog.All))
            .ToListAsync(cancellationToken);
        if (rules.Count == 0) return 0;
        var created = 0;
        var now = DateTime.UtcNow;
        foreach (var rule in rules)
        {
            var recipients = LinkEnterpriseJson.ReadStringList(rule.RecipientRefsJson);
            foreach (var recipient in recipients)
            {
                var exists = await db.LinkNotifications.AnyAsync(n =>
                    n.EnvironmentId == environmentId && n.EventId == eventId && n.RuleId == rule.Id && n.RecipientRef == recipient, cancellationToken);
                if (exists) continue;
                var subjectKey = linkId?.ToString("D") ?? GetString(obj, "subjectId") ?? environmentId.ToString("D");
                var window = Math.Max(rule.DedupWindowSeconds, rule.CooldownSeconds);
                if (window > 0)
                {
                    var since = now.AddSeconds(-window);
                    var duplicate = await db.LinkNotifications.AnyAsync(n =>
                        n.EnvironmentId == environmentId && n.RuleId == rule.Id && n.RecipientRef == recipient &&
                        n.DedupKey == $"{rule.Id:N}:{subjectKey}" && n.CreatedUtc >= since && !n.Deduplicated, cancellationToken);
                    if (duplicate) continue;
                }
                var subject = $"TARA Link: {eventType}";
                var body = $"Event {eventType} occurred in environment {environmentId}" +
                           (linkId.HasValue ? $"; link {linkId:D}" : string.Empty);
                db.LinkNotifications.Add(new LinkNotificationRecord
                {
                    Id = Guid.NewGuid(), EnvironmentId = environmentId, TenantId = tenantId, RuleId = rule.Id,
                    EventId = eventId, Channel = rule.Channel, Severity = rule.Severity, RecipientRef = recipient,
                    TemplateRef = rule.TemplateRef, Subject = subject, BodySummary = body,
                    DedupKey = $"{rule.Id:N}:{subjectKey}", Status = "Pending", MaxAttempts = 5,
                    CreatedUtc = now, NextAttemptUtc = now,
                });
                created++;
            }
        }
        if (created > 0) await db.SaveChangesAsync(cancellationToken);
        return created;
    }

    public async Task<int> ProcessDueNotificationsAsync(int batchSize, CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("Tara:Link:Enterprise:Enabled", false) ||
            !configuration.GetValue("Tara:Link:Enterprise:NotificationsEnabled", false))
            return 0;
        var batch = Math.Clamp(batchSize, 1, 100);
        var leaseSeconds = Math.Clamp(configuration.GetValue("Tara:Link:Notifications:WorkerLeaseSeconds", 60), 10, 900);
        var candidates = await db.LinkNotifications.AsNoTracking()
            .Where(n => (n.Status == "Pending" || n.Status == "Retrying") && n.NextAttemptUtc != null && n.NextAttemptUtc <= DateTime.UtcNow)
            .OrderBy(n => n.NextAttemptUtc).Take(batch)
            .Select(n => n.Id).ToListAsync(cancellationToken);
        if (candidates.Count == 0) return 0;
        var processed = 0;
        await SendConcurrency.WaitAsync(cancellationToken);
        try
        {
            foreach (var notificationId in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var claimNow = DateTime.UtcNow;
                var token = await LinkWorkClaim.TryClaimNotificationAsync(db, notificationId, claimNow, claimNow.AddSeconds(leaseSeconds), cancellationToken);
                if (token is null) continue;
                var tokenValue = token.Value;
                var owner = LinkWorkOwner.Current;
                var notification = await db.LinkNotifications.FirstOrDefaultAsync(n =>
                    n.Id == notificationId && n.ClaimToken == tokenValue && n.ClaimedBy == owner, cancellationToken);
                if (notification is null) continue;
                notification.Attempts += 1;
                var result = await rasa.SendAsync(new LinkRasaNotificationMessage(
                    notification.Channel, notification.RecipientRef, notification.TemplateRef,
                    notification.Subject, notification.BodySummary, notification.Severity,
                    new Dictionary<string, string> { ["environmentId"] = notification.EnvironmentId.ToString("D"), ["ruleId"] = notification.RuleId?.ToString("D") ?? string.Empty }),
                    cancellationToken);
                if (result.Success)
                {
                    notification.Status = result.Simulated ? "Simulated" : "Sent";
                    notification.Provider = result.Simulated ? "rasa-testdouble" : "rasa-http";
                    notification.ProviderMessageId = result.ProviderMessageId;
                    notification.SentUtc = DateTime.UtcNow;
                    notification.NextAttemptUtc = null;
                    notification.LastError = null;
                }
                else
                {
                    notification.LastError = result.Error ?? "rasa_failed";
                    notification.Provider = "rasa-http";
                    if (notification.Attempts >= notification.MaxAttempts)
                    {
                        notification.Status = "DeadLettered";
                        notification.NextAttemptUtc = null;
                    }
                    else
                    {
                        notification.Status = "Retrying";
                        notification.NextAttemptUtc = DateTime.UtcNow.AddSeconds(Math.Min(300, Math.Pow(2, Math.Min(notification.Attempts, 8))));
                    }
                }
                notification.ClaimedBy = null;
                notification.ClaimToken = null;
                notification.ClaimedUntilUtc = null;
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                    processed++;
                }
                catch (DbUpdateConcurrencyException)
                {
                    db.ChangeTracker.Clear();
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            db.ChangeTracker.Clear();
            throw;
        }
        finally { SendConcurrency.Release(); }
        return processed;
    }


    public async Task EnqueueDirectAsync(
        Guid environmentId, Guid? tenantId, string channel, string recipientRef, string? templateRef,
        string subject, string bodySummary, string dedupKey, Guid? eventId, CancellationToken cancellationToken)
    {
        var recent = await db.LinkNotifications.AnyAsync(n =>
            n.EnvironmentId == environmentId && n.DedupKey == dedupKey && n.RecipientRef == recipientRef, cancellationToken);
        if (recent) return;
        var now = DateTime.UtcNow;
        db.LinkNotifications.Add(new LinkNotificationRecord
        {
            Id = Guid.NewGuid(), EnvironmentId = environmentId, TenantId = tenantId, EventId = eventId,
            Channel = channel, Severity = "Medium", RecipientRef = recipientRef, TemplateRef = templateRef,
            Subject = subject.Length > 256 ? subject[..256] : subject,
            BodySummary = bodySummary.Length > 2000 ? bodySummary[..2000] : bodySummary,
            DedupKey = dedupKey.Length > 256 ? dedupKey[..256] : dedupKey,
            Status = "Pending", MaxAttempts = 5, CreatedUtc = now, NextAttemptUtc = now,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private NormalizedRule ValidateRule(SaveLinkNotificationRuleRequest request)
    {
        var errors = new List<string>();
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 128 || name.Any(char.IsControl)) errors.Add("Rule name must be 1-128 characters.");
        if (!LinkEventCatalog.IsSupported(request.EventType?.Trim() ?? string.Empty)) errors.Add("EventType is not supported by the event catalog.");
        var channel = (request.Channel ?? "Email").Trim();
        if (channel is not ("Email" or "Sms" or "Notification")) errors.Add("Channel must be Email, Sms or Notification.");
        var severity = (request.Severity ?? "Medium").Trim();
        if (severity is not ("Low" or "Medium" or "High" or "Critical")) errors.Add("Severity must be Low, Medium, High or Critical.");
        var recipients = (request.RecipientRefs ?? []).Select(r => r?.Trim() ?? string.Empty).Where(r => r.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (recipients.Count is 0 or > 20) errors.Add("RecipientRefs must contain between 1 and 20 entries.");
        if (recipients.Any(r => r.Length > 128 || r.Any(char.IsControl) || r.Any(char.IsWhiteSpace))) errors.Add("RecipientRefs entries must be non-whitespace references up to 128 chars.");
        if (request.TemplateRef is { Length: > 128 } || request.TemplateRef?.Any(char.IsControl) == true) errors.Add("TemplateRef is invalid.");
        if (request.DedupWindowSeconds is < 0 or > 86400) errors.Add("DedupWindowSeconds must be 0-86400.");
        if (request.CooldownSeconds is < 0 or > 86400) errors.Add("CooldownSeconds must be 0-86400.");
        if (errors.Count > 0) throw new LinkValidationException(errors);
        return new NormalizedRule(name, request.EventType!.Trim(), channel, severity, recipients,
            string.IsNullOrWhiteSpace(request.TemplateRef) ? null : request.TemplateRef.Trim());
    }

    private async Task<LinkNotificationRuleRecord> FindRuleAsync(LinkAccessContext access, Guid id, bool tracking, CancellationToken cancellationToken)
    {
        var query = db.LinkNotificationRules.Where(r => r.Id == id && r.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(r => r.TenantId == null || r.TenantId == access.TenantId);
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(cancellationToken) ?? throw new LinkNotFoundException("Notification rule was not found.");
    }

    private static string? GetString(JsonObject obj, string name) =>
        obj.TryGetPropertyValue(name, out var node) && node is JsonValue value && value.TryGetValue<string>(out var s) ? s : null;

    public static LinkNotificationRuleDto MapRule(LinkNotificationRuleRecord row) =>
        new(row.Id, row.EnvironmentId, row.TenantId, row.Name, row.EventType, row.Channel, row.Severity,
            LinkEnterpriseJson.ReadStringList(row.RecipientRefsJson), row.TemplateRef, row.Enabled,
            row.DedupWindowSeconds, row.CooldownSeconds, row.CreatedUtc, row.UpdatedUtc, row.CreatedBy, row.UpdatedBy, CurrentEtag(row));

    public static LinkNotificationDto MapNotification(LinkNotificationRecord row) =>
        new(row.Id, row.EnvironmentId, row.TenantId, row.RuleId, row.EventId, row.Channel, row.Severity,
            row.RecipientRef, row.TemplateRef, row.Subject, row.Status, row.Deduplicated, row.Provider,
            row.ProviderMessageId, row.Attempts, row.LastError, row.CreatedUtc, row.SentUtc);

    private sealed record NormalizedRule(string Name, string EventType, string Channel, string Severity, IReadOnlyList<string> Recipients, string? TemplateRef);
}
