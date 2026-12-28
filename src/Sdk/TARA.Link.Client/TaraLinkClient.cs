using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using TARA.Contracts.Links;

namespace TARA.Link.Client;

public sealed class TaraLinkClientOptions
{
    public Uri? BaseAddress { get; set; }
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
    public int MaxRetries { get; set; } = 2;
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromMilliseconds(200);
    public Func<CancellationToken, ValueTask<string?>>? ApiKeyProvider { get; set; }
    public Func<CancellationToken, ValueTask<string?>>? BearerTokenProvider { get; set; }
    public string? DefaultCorrelationId { get; set; }
    public string? UserAgent { get; set; } = "TARA.Link.Client/1.0";
}

public sealed class TaraLinkApiException : Exception
{
    public HttpStatusCode StatusCode { get; }
    public string? Code { get; }
    public string? TraceId { get; }
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public TaraLinkApiException(HttpStatusCode statusCode, string message, string? code = null, string? traceId = null,
        IReadOnlyDictionary<string, string[]>? errors = null) : base(message)
    {
        StatusCode = statusCode;
        Code = code;
        TraceId = traceId;
        Errors = errors ?? new Dictionary<string, string[]>();
    }
}

public sealed class TaraLinkClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;
    private readonly TaraLinkClientOptions _options;

    public TaraLinkClient(HttpClient httpClient, TaraLinkClientOptions options)
    {
        if (options.BaseAddress is null) throw new ArgumentException("BaseAddress is required.", nameof(options));
        _http = httpClient;
        _options = options;
        _http.BaseAddress ??= options.BaseAddress;
        _http.Timeout = options.Timeout;
        if (!string.IsNullOrWhiteSpace(options.UserAgent))
            _http.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
    }

    // ---------- Links ----------
    public Task<PagedResult<LinkListItemDto>> GetLinksAsync(Guid environmentId, int page = 1, int pageSize = 20,
        Guid? applicationId = null, string? owner = null, CancellationToken cancellationToken = default)
    {
        var query = $"api/v1/environments/{environmentId:D}/links?page={page}&pageSize={pageSize}" +
                    (applicationId.HasValue ? $"&applicationId={applicationId:D}" : string.Empty) +
                    (!string.IsNullOrWhiteSpace(owner) ? $"&owner={Uri.EscapeDataString(owner)}" : string.Empty);
        return SendJsonAsync<PagedResult<LinkListItemDto>>(HttpMethod.Get, query, null, null, null, safeRetry: true, cancellationToken);
    }

    public Task<LinkDto> CreateLinkAsync(Guid environmentId, CreateLinkRequest request, string? idempotencyKey = null, CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkDto>(HttpMethod.Post, $"api/v1/environments/{environmentId:D}/links", request, null,
            idempotencyKey, safeRetry: !string.IsNullOrWhiteSpace(idempotencyKey), cancellationToken);

    public Task<LinkDto> GetLinkAsync(Guid environmentId, Guid linkId, CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkDto>(HttpMethod.Get, $"api/v1/environments/{environmentId:D}/links/{linkId:D}", null, null, null, true, cancellationToken);

    public Task<LinkDto> UpdateLinkAsync(Guid environmentId, Guid linkId, UpdateLinkRequest request, string ifMatch,
        CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkDto>(HttpMethod.Put, $"api/v1/environments/{environmentId:D}/links/{linkId:D}", request, ifMatch, null, false, cancellationToken);

    public async Task DeleteLinkAsync(Guid environmentId, Guid linkId, string ifMatch, CancellationToken cancellationToken = default)
        => await SendNoContentAsync(HttpMethod.Delete, $"api/v1/environments/{environmentId:D}/links/{linkId:D}", ifMatch, null, false, cancellationToken);

    public Task<LinkDto> DisableLinkAsync(Guid environmentId, Guid linkId, string ifMatch, CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkDto>(HttpMethod.Post, $"api/v1/environments/{environmentId:D}/links/{linkId:D}/disable", null, ifMatch, null, false, cancellationToken);

    public Task<LinkDto> EnableLinkAsync(Guid environmentId, Guid linkId, string ifMatch, CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkDto>(HttpMethod.Post, $"api/v1/environments/{environmentId:D}/links/{linkId:D}/enable", null, ifMatch, null, false, cancellationToken);

    // ---------- Domains / QR ----------
    public Task<IReadOnlyList<LinkDomainDto>> GetDomainsAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
        SendJsonAsync<IReadOnlyList<LinkDomainDto>>(HttpMethod.Get, $"api/v1/environments/{environmentId:D}/link-domains", null, null, null, true, cancellationToken);

    public async Task<byte[]> GenerateQrAsync(Guid environmentId, Guid linkId, LinkQrOptionsDto options, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/v1/environments/{environmentId:D}/links/{linkId:D}/qr")
        {
            Content = JsonContent.Create(options, options: Json),
        };
        await ApplyAuthAsync(request, cancellationToken);
        request.Headers.TryAddWithoutValidation("X-Correlation-Id", _options.DefaultCorrelationId ?? Guid.NewGuid().ToString("N"));
        using var response = await _http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) throw await MapErrorAsync(response, cancellationToken);
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    // ---------- Analytics ----------
    public Task<LinkAdvancedAnalyticsDto> GetAnalyticsAsync(Guid environmentId, DateTime? fromUtc = null, DateTime? toUtc = null,
        Guid? linkId = null, Guid? tenantId = null, CancellationToken cancellationToken = default)
    {
        var query = $"api/v1/environments/{environmentId:D}/link-analytics/advanced?" +
                    $"fromUtc={fromUtc:O}&toUtc={toUtc:O}" +
                    (linkId.HasValue ? $"&linkId={linkId:D}" : string.Empty) +
                    (tenantId.HasValue ? $"&tenantId={tenantId:D}" : string.Empty);
        return SendJsonAsync<LinkAdvancedAnalyticsDto>(HttpMethod.Get, query, null, null, null, true, cancellationToken);
    }

    public async Task<byte[]> ExportAnalyticsAsync(Guid environmentId, string format = "csv", DateTime? fromUtc = null, DateTime? toUtc = null,
        Guid? linkId = null, Guid? tenantId = null, CancellationToken cancellationToken = default)
    {
        var path = $"api/v1/environments/{environmentId:D}/link-analytics/advanced/export?format={Uri.EscapeDataString(format)}" +
                   $"&fromUtc={fromUtc:O}&toUtc={toUtc:O}" +
                   (linkId.HasValue ? $"&linkId={linkId:D}" : string.Empty) +
                   (tenantId.HasValue ? $"&tenantId={tenantId:D}" : string.Empty);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        await ApplyAuthAsync(request, cancellationToken);
        request.Headers.TryAddWithoutValidation("X-Correlation-Id", _options.DefaultCorrelationId ?? Guid.NewGuid().ToString("N"));
        using var response = await _http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) throw await MapErrorAsync(response, cancellationToken);
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    // ---------- Campaigns / UTM / Conversions ----------
    public Task<IReadOnlyList<LinkCampaignDto>> GetCampaignsAsync(Guid environmentId, string? status = null, CancellationToken cancellationToken = default) =>
        SendJsonAsync<IReadOnlyList<LinkCampaignDto>>(HttpMethod.Get,
            $"api/v1/environments/{environmentId:D}/link-campaigns" + (!string.IsNullOrWhiteSpace(status) ? $"?status={Uri.EscapeDataString(status)}" : string.Empty),
            null, null, null, true, cancellationToken);

    public Task<LinkCampaignDto> CreateCampaignAsync(Guid environmentId, SaveLinkCampaignRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkCampaignDto>(HttpMethod.Post, $"api/v1/environments/{environmentId:D}/link-campaigns", request, null, null, false, cancellationToken);

    public Task<LinkCampaignDto> ChangeCampaignStatusAsync(Guid environmentId, Guid campaignId, string action, string ifMatch,
        CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkCampaignDto>(HttpMethod.Post, $"api/v1/environments/{environmentId:D}/link-campaigns/{campaignId:D}/{action}", null, ifMatch, null, false, cancellationToken);

    public Task<IReadOnlyList<LinkCampaignLinkDto>> AttachCampaignLinksAsync(Guid environmentId, Guid campaignId, IReadOnlyList<Guid> linkIds,
        bool applyDefaultUtm = false, CancellationToken cancellationToken = default) =>
        SendJsonAsync<IReadOnlyList<LinkCampaignLinkDto>>(HttpMethod.Post, $"api/v1/environments/{environmentId:D}/link-campaigns/{campaignId:D}/links",
            new AttachCampaignLinksRequest(linkIds, applyDefaultUtm), null, null, false, cancellationToken);

    public Task<LinkCampaignAnalyticsDto> GetCampaignAnalyticsAsync(Guid environmentId, Guid campaignId, DateTime? fromUtc = null,
        DateTime? toUtc = null, CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkCampaignAnalyticsDto>(HttpMethod.Get,
            $"api/v1/environments/{environmentId:D}/link-campaigns/{campaignId:D}/analytics?fromUtc={fromUtc:O}&toUtc={toUtc:O}",
            null, null, null, true, cancellationToken);

    public Task<LinkUtmPreviewResult> PreviewUtmAsync(Guid environmentId, LinkUtmPreviewRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkUtmPreviewResult>(HttpMethod.Post, $"api/v1/environments/{environmentId:D}/link-campaigns/utm/preview", request, null, null, false, cancellationToken);

    public async Task<LinkGoalConversionDto> RecordConversionAsync(Guid environmentId, CreateLinkGoalConversionRequest request,
        string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Post, $"api/v1/environments/{environmentId:D}/link-conversions", request, null,
            idempotencyKey ?? request.IdempotencyKey, safeRetry: !string.IsNullOrWhiteSpace(idempotencyKey ?? request.IdempotencyKey), cancellationToken);
        return await ReadJsonAsync<LinkGoalConversionDto>(response, cancellationToken);
    }

    // ---------- Webhooks ----------
    public Task<IReadOnlyList<LinkWebhookSubscriptionDto>> GetWebhooksAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
        SendJsonAsync<IReadOnlyList<LinkWebhookSubscriptionDto>>(HttpMethod.Get, $"api/v1/environments/{environmentId:D}/link-webhooks", null, null, null, true, cancellationToken);

    public Task<LinkWebhookSubscriptionCreatedDto> CreateWebhookAsync(Guid environmentId, SaveLinkWebhookSubscriptionRequest request,
        CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkWebhookSubscriptionCreatedDto>(HttpMethod.Post, $"api/v1/environments/{environmentId:D}/link-webhooks", request, null, null, false, cancellationToken);

    public Task<LinkWebhookSubscriptionCreatedDto> RotateWebhookSecretAsync(Guid environmentId, Guid subscriptionId, string ifMatch,
        CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkWebhookSubscriptionCreatedDto>(HttpMethod.Post, $"api/v1/environments/{environmentId:D}/link-webhooks/{subscriptionId:D}/rotate-secret", null, ifMatch, null, false, cancellationToken);

    public Task<IReadOnlyList<LinkWebhookDeliveryDto>> GetWebhookDeliveriesAsync(Guid environmentId, Guid? subscriptionId = null,
        string? status = null, int page = 1, int pageSize = 50, CancellationToken cancellationToken = default) =>
        SendJsonAsync<IReadOnlyList<LinkWebhookDeliveryDto>>(HttpMethod.Get,
            $"api/v1/environments/{environmentId:D}/link-webhooks/deliveries?page={page}&pageSize={pageSize}" +
            (subscriptionId.HasValue ? $"&subscriptionId={subscriptionId:D}" : string.Empty) +
            (!string.IsNullOrWhiteSpace(status) ? $"&status={Uri.EscapeDataString(status)}" : string.Empty),
            null, null, null, true, cancellationToken);

    public Task<LinkWebhookDeliveryDto> RetryWebhookDeliveryAsync(Guid environmentId, Guid deliveryId, CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkWebhookDeliveryDto>(HttpMethod.Post, $"api/v1/environments/{environmentId:D}/link-webhooks/deliveries/{deliveryId:D}/retry", null, null, null, false, cancellationToken);

    public Task<LinkEnterpriseFeatureInfoDto> GetDeveloperInfoAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
        SendJsonAsync<LinkEnterpriseFeatureInfoDto>(HttpMethod.Get, $"api/v1/environments/{environmentId:D}/link-enterprise/info", null, null, null, true, cancellationToken);

    // ---------- Core transport ----------
    private async Task<T> SendJsonAsync<T>(HttpMethod method, string path, object? body, string? ifMatch, string? idempotencyKey,
        bool safeRetry, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(method, path, body, ifMatch, idempotencyKey, safeRetry, cancellationToken);
        return await ReadJsonAsync<T>(response, cancellationToken);
    }

    private async Task SendNoContentAsync(HttpMethod method, string path, string? ifMatch, string? idempotencyKey,
        bool safeRetry, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(method, path, null, ifMatch, idempotencyKey, safeRetry, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, string? ifMatch,
        string? idempotencyKey, bool safeRetry, CancellationToken cancellationToken)
    {
        var attempts = safeRetry ? Math.Max(0, _options.MaxRetries) + 1 : 1;
        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(method, path);
            if (body is not null) request.Content = JsonContent.Create(body, options: Json);
            if (!string.IsNullOrWhiteSpace(ifMatch))
            {
                if (!EntityTagHeaderValue.TryParse(ifMatch, out var tag))
                    tag = new EntityTagHeaderValue($"\"{ifMatch.Trim('"')}\"");
                request.Headers.IfMatch.Add(tag);
            }
            if (!string.IsNullOrWhiteSpace(idempotencyKey))
                request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
            var correlationId = _options.DefaultCorrelationId ?? Guid.NewGuid().ToString("N");
            request.Headers.TryAddWithoutValidation("X-Correlation-Id", correlationId);
            request.Headers.TryAddWithoutValidation("X-Request-Id", Guid.NewGuid().ToString("N"));
            await ApplyAuthAsync(request, cancellationToken);
            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, cancellationToken);
            }
            catch (HttpRequestException) when (attempt < attempts && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(Backoff(attempt), cancellationToken);
                continue;
            }
            catch (TaskCanceledException) when (attempt < attempts && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(Backoff(attempt), cancellationToken);
                continue;
            }
            if ((response.StatusCode == HttpStatusCode.TooManyRequests ||
                 (int)response.StatusCode >= 500) && attempt < attempts && safeRetry)
            {
                var delay = Backoff(attempt);
                if (response.Headers.RetryAfter?.Delta is { } retryAfter && retryAfter > TimeSpan.Zero)
                    delay = retryAfter > TimeSpan.FromSeconds(30) ? TimeSpan.FromSeconds(30) : retryAfter;
                response.Dispose();
                await Task.Delay(delay, cancellationToken);
                continue;
            }
            if (!response.IsSuccessStatusCode)
            {
                using (response) throw await MapErrorAsync(response, cancellationToken);
            }
            return response;
        }
    }

    private TimeSpan Backoff(int attempt)
    {
        var baseMs = Math.Max(1, _options.RetryBaseDelay.TotalMilliseconds);
        var jitter = 0.8 + Random.Shared.NextDouble() * 0.4;
        return TimeSpan.FromMilliseconds(Math.Min(30_000, baseMs * Math.Pow(2, attempt - 1) * jitter));
    }

    private async Task ApplyAuthAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_options.ApiKeyProvider is not null)
        {
            var apiKey = await _options.ApiKeyProvider(cancellationToken);
            if (!string.IsNullOrWhiteSpace(apiKey))
                request.Headers.TryAddWithoutValidation("X-Tara-Api-Key", apiKey);
            return;
        }
        if (_options.BearerTokenProvider is not null)
        {
            var token = await _options.BearerTokenProvider(cancellationToken);
            if (!string.IsNullOrWhiteSpace(token))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    private static async Task<T> ReadJsonAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var contentType = response.Content.Headers.ContentType?.MediaType;
        if (contentType == "application/problem+json" || contentType == "application/json")
        {
            var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var result = await JsonSerializer.DeserializeAsync<T>(stream, Json, cancellationToken);
            if (result is not null) return result;
        }
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonSerializer.Deserialize<T>(text, Json)!;
    }

    private static async Task<TaraLinkApiException> MapErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var status = response.StatusCode;
        string? title = null, detail = null, code = null, traceId = null;
        var errors = new Dictionary<string, string[]>();
        try
        {
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("title", out var t)) title = t.GetString();
            if (root.TryGetProperty("detail", out var d)) detail = d.GetString();
            if (root.TryGetProperty("code", out var c)) code = c.GetString();
            if (root.TryGetProperty("traceId", out var tr)) traceId = tr.GetString();
            if (root.TryGetProperty("errors", out var errs) && errs.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in errs.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.Array)
                        errors[prop.Name] = prop.Value.EnumerateArray().Select(v => v.GetString() ?? string.Empty).ToArray();
                    else errors[prop.Name] = [prop.Value.GetString() ?? string.Empty];
                }
            }
        }
        catch (JsonException) { }
        var message = !string.IsNullOrWhiteSpace(detail) ? detail : title ?? $"TARA Link API returned HTTP {(int)status}.";
        return new TaraLinkApiException(status, message, code, traceId, errors);
    }
}

public static class TaraLinkClientServiceCollectionExtensions
{
    public static IServiceCollection AddTaraLinkClient(this IServiceCollection services, Action<TaraLinkClientOptions> configure)
    {
        var options = new TaraLinkClientOptions();
        configure(options);
        if (options.BaseAddress is null) throw new ArgumentException("BaseAddress must be configured.", nameof(configure));
        services.AddSingleton(options);
        services.AddSingleton(sp =>
        {
            var http = new HttpClient { BaseAddress = options.BaseAddress, Timeout = options.Timeout };
            return new TaraLinkClient(http, options);
        });
        return services;
    }
}
