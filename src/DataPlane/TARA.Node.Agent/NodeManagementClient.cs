using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TARA.Application.Snapshots;
using TARA.Contracts.Auth;
using TARA.Contracts.Nodes;
using System.Text.Json.Nodes;
using TARA.Contracts.Routing;

namespace TARA.Node.Agent;

public sealed class NodeManagementClient(
    HttpClient http,
    NodeAgentOptions options,
    INodeDestinationProbeProvider probeProvider,
    INodeRuntimePresenceProvider? presenceProvider = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private string? _accessToken;
    private string? _etag;

    public int LastAppliedVersion { get; private set; }

    public async Task RunCycleAsync(CancellationToken cancellationToken)
    {
        await EnsureTokenAsync(cancellationToken);
        await SendHeartbeatAsync(cancellationToken);
        await TryPullSnapshotAsync(cancellationToken);
    }

    private async Task EnsureTokenAsync(CancellationToken cancellationToken)
    {
        if (options.UseMutualTls)
        {
            return;
        }

        if (!string.IsNullOrEmpty(_accessToken))
        {
            return;
        }

        var baseUri = options.ManagementApiBaseUri.ToString().TrimEnd('/');
        var response = await http.PostAsJsonAsync(
            $"{baseUri}/api/v1/auth/node-login",
            new NodeLoginRequest(options.NodeId, options.ApiKey),
            cancellationToken);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<NodeLoginResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("Node login returned an empty body.");

        _accessToken = body.AccessToken;
    }

    private async Task SendHeartbeatAsync(CancellationToken cancellationToken)
    {
        using var request = CreateAuthorizedRequest(HttpMethod.Post, $"/api/v1/nodes/{options.NodeId:D}/heartbeat");
        var destinations = probeProvider.GetDestinationReports();
        var presence = presenceProvider?.GetReportedPresenceState() ?? NodePresenceStates.Online;
        request.Content = JsonContent.Create(
            new NodeHeartbeatRequest(LastAppliedVersion, presence, destinations),
            options: JsonOptions);
        var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private async Task TryPullSnapshotAsync(CancellationToken cancellationToken)
    {
        using var request = CreateAuthorizedRequest(HttpMethod.Get, $"/api/v1/nodes/{options.NodeId:D}/snapshot");
        if (!string.IsNullOrEmpty(_etag))
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", _etag);
        }

        var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotModified)
        {
            if (response.Headers.ETag is not null)
            {
                _etag = response.Headers.ETag.Tag;
            }

            return;
        }

        response.EnsureSuccessStatusCode();
        var nextEtag = response.Headers.ETag?.Tag ?? _etag;

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = document.RootElement;
        var version = root.GetProperty("version").GetInt32();
        var sha256 = root.GetProperty("sha256").GetString()
            ?? throw new InvalidOperationException("Snapshot response is missing sha256.");

        if (!root.TryGetProperty("config", out var configElement))
        {
            throw new InvalidOperationException("Snapshot response is missing config.");
        }

        var routesObject = JsonNode.Parse(configElement.GetProperty("routes").GetRawText()) as JsonObject
            ?? throw new InvalidOperationException("Snapshot routes payload is invalid.");
        var clusters = JsonSerializer.Deserialize<List<ClusterDto>>(configElement.GetProperty("clusters").GetRawText(), JsonOptions)
            ?? throw new InvalidOperationException("Snapshot clusters payload is invalid.");
        var reverseProxy = YarpSnapshotCompiler.CompileReverseProxy(routesObject, clusters);
        var reverseProxyElement = JsonSerializer.SerializeToElement(reverseProxy);

        await LkgSnapshotWriter.WriteAsync(
            version,
            reverseProxyElement,
            sha256,
            cancellationToken,
            options.ProxyAppFolderName);

        if (root.TryGetProperty("linksSnapshot", out var linksSnapshot) &&
            linksSnapshot.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(linksSnapshot.GetString()))
        {
            var linksPath = TARA.Common.Snapshots.LinkLkgPaths.GetLinksFilePath(options.ProxyAppFolderName);
            await TARA.Common.IO.AtomicFile.WriteAllTextAsync(
                linksPath,
                linksSnapshot.GetString()!,
                cancellationToken);
        }

        using var ackRequest = CreateAuthorizedRequest(
            HttpMethod.Put,
            $"/api/v1/nodes/{options.NodeId:D}/ack/{version}");
        ackRequest.Content = JsonContent.Create(
            new NodeAckRequest(NodeAckStates.Applied),
            options: JsonOptions);
        var ackResponse = await http.SendAsync(ackRequest, cancellationToken);
        ackResponse.EnsureSuccessStatusCode();
        LastAppliedVersion = version;
        _etag = nextEtag;
    }

    private HttpRequestMessage CreateAuthorizedRequest(HttpMethod method, string relativePath)
    {
        var baseUri = options.ManagementApiBaseUri.ToString().TrimEnd('/');
        var request = new HttpRequestMessage(method, baseUri + relativePath);
        if (!options.UseMutualTls && !string.IsNullOrEmpty(_accessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        }

        return request;
    }
}