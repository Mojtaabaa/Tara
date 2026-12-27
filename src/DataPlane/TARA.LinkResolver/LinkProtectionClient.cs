using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TARA.Contracts.Links;

namespace TARA.LinkResolver;

/// <summary>Minimal internal client for SQL-authoritative password verification and atomic usage consumption.</summary>
public interface ILinkProtectionClient
{
    Task<LinkPasswordVerifyResponse?> VerifyPasswordAsync(
        Guid environmentId,
        Guid linkId,
        string password,
        string? clientKey,
        CancellationToken cancellationToken);

    Task<LinkUsageConsumeResponse?> ConsumeUsageAsync(
        Guid environmentId,
        Guid linkId,
        string consumptionKey,
        CancellationToken cancellationToken);
}

public sealed class LinkProtectionClient(
    IHttpClientFactory httpClientFactory,
    IOptions<LinkResolverOptions> options) : ILinkProtectionClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public const string ClientName = "TaraLinkManagement";

    public async Task<LinkPasswordVerifyResponse?> VerifyPasswordAsync(
        Guid environmentId, Guid linkId, string password, string? clientKey, CancellationToken cancellationToken)
    {
        var settings = options.Value.Security;
        if (string.IsNullOrWhiteSpace(settings.ManagementApiBaseUri) || string.IsNullOrWhiteSpace(settings.NodeKey))
            return null;
        try
        {
            var client = httpClientFactory.CreateClient(ClientName);
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/link-resolver/password/verify")
            {
                Content = JsonContent.Create(
                    new LinkPasswordVerifyRequest(linkId, environmentId, password, clientKey), options: JsonOptions),
            };
            request.Headers.TryAddWithoutValidation("X-Tara-Link-Node-Key", settings.NodeKey);
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<LinkPasswordVerifyResponse>(JsonOptions, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    public async Task<LinkUsageConsumeResponse?> ConsumeUsageAsync(
        Guid environmentId, Guid linkId, string consumptionKey, CancellationToken cancellationToken)
    {
        var settings = options.Value.Security;
        if (string.IsNullOrWhiteSpace(settings.ManagementApiBaseUri) || string.IsNullOrWhiteSpace(settings.NodeKey))
            return null;
        try
        {
            var client = httpClientFactory.CreateClient(ClientName);
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/link-resolver/usage/consume")
            {
                Content = JsonContent.Create(
                    new LinkUsageConsumeRequest(linkId, environmentId, consumptionKey), options: JsonOptions),
            };
            request.Headers.TryAddWithoutValidation("X-Tara-Link-Node-Key", settings.NodeKey);
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<LinkUsageConsumeResponse>(JsonOptions, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }
}
