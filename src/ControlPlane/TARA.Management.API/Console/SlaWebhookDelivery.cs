using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TARA.Management.API.Console;

public sealed class SlaWebhookDelivery(IHttpClientFactory httpClientFactory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<SlaWebhookDeliveryResult> SendAsync(
        string webhookUrl,
        object payload,
        string? webhookSecret,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(webhookUrl))
        {
            return new SlaWebhookDeliveryResult(false, "Webhook URL is empty.", 0);
        }

        var body = JsonSerializer.Serialize(payload, JsonOptions);
        var client = httpClientFactory.CreateClient(nameof(SlaWebhookDelivery));
        client.Timeout = TimeSpan.FromSeconds(15);

        string? lastError = null;
        var attempts = 0;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            attempts = attempt;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, webhookUrl.Trim());
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");
                if (!string.IsNullOrWhiteSpace(webhookSecret))
                {
                    var sig = ComputeSignature(body, webhookSecret);
                    request.Headers.Add("X-Tara-Signature", $"sha256={sig}");
                }

                using var response = await client.SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return new SlaWebhookDeliveryResult(true, null, attempts);
                }

                lastError = $"HTTP {(int)response.StatusCode}";
            }
            catch (Exception ex) when (attempt < 3)
            {
                lastError = ex.Message;
                await Task.Delay(TimeSpan.FromSeconds(attempt * 2), cancellationToken);
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
            }
        }

        return new SlaWebhookDeliveryResult(false, lastError ?? "Delivery failed.", attempts);
    }

    public static string ComputeSignature(string body, string secret)
    {
        var key = Encoding.UTF8.GetBytes(secret);
        var data = Encoding.UTF8.GetBytes(body);
        var hash = HMACSHA256.HashData(key, data);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

public sealed record SlaWebhookDeliveryResult(bool Success, string? Error, int Attempts);