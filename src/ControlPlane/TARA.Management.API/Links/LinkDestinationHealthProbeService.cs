using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using TARA.Contracts.Links;
using TARA.Persistence;
using TARA.Persistence.Entities;
using TARA.Persistence.Links;
using TARA.Telemetry;

namespace TARA.Management.API.Links;

public interface ILinkProbeDnsResolver
{
    Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken);
}

public sealed class SystemLinkProbeDnsResolver : ILinkProbeDnsResolver
{
    public async Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(host.Trim('[', ']'), out var ip)) return [ip];
        return await Dns.GetHostAddressesAsync(host, cancellationToken);
    }
}

public sealed class LinkDestinationHealthMetrics : IDisposable
{
    private readonly ConcurrentDictionary<string, int> _counts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Meter _meter = new(TaraMeters.Link);
    private readonly ObservableGauge<int> _gauge;

    public LinkDestinationHealthMetrics()
    {
        foreach (var status in LinkHealthStatuses.All) _counts[status] = 0;
        _gauge = _meter.CreateObservableGauge("tara_link_destination_health", () =>
            _counts.Select(kv => new Measurement<int>(kv.Value, new KeyValuePair<string, object?>("status", kv.Key))));
    }

    public void SetStatusCount(string status, int count) =>
        _counts[LinkHealthStatuses.Normalize(status)] = Math.Max(0, count);

    public IReadOnlyDictionary<string, int> Snapshot() => _counts.ToDictionary(kv => kv.Key, kv => kv.Value);

    public void Dispose() => _meter.Dispose();
}

public sealed class LinkDestinationProbeRunner(
    LinkHealthService health,
    ILinkProbeDnsResolver dnsResolver,
    IConfiguration configuration,
    IServiceScopeFactory scopeFactory,
    ILogger<LinkDestinationProbeRunner> logger,
    LinkDestinationHealthMetrics? metrics = null)
{
    private readonly SemaphoreSlim _concurrency = new(Math.Clamp(configuration.GetValue("Tara:Link:Health:MaxConcurrentProbes", 4), 1, 32), 32);
    private static readonly HashSet<string> BlockedMetadataHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "metadata", "metadata.google.internal", "instance-data", "169.254.169.254", "fd00:ec2::254",
    };

    public async Task<LinkDestinationHealthDto?> ProbeAndRecordAsync(
        Guid destinationId, bool manualTrigger, CancellationToken cancellationToken)
    {
        var destination = await health.GetDestinationForProbeAsync(destinationId, cancellationToken);
        var policy = await health.GetPolicyForDestinationAsync(destinationId, cancellationToken);
        if (policy is null)
        {
            if (manualTrigger)
                throw new LinkPolicyException(["Destination has no health check policy."]);
            return null;
        }
        if (!policy.Enabled)
        {
            if (manualTrigger)
                throw new LinkPolicyException(["Health check policy is disabled."]);
            return null;
        }

        await _concurrency.WaitAsync(cancellationToken);
        LinkDestinationProbeResult result;
        try
        {
            result = await ProbeAsync(destination, policy, cancellationToken);
        }
        finally
        {
            _concurrency.Release();
        }
        var dto = await health.RecordProbeResultAsync(
            destinationId, result, manualTrigger ? "ManualProbe" : "ActiveProbe", manualTrigger, cancellationToken);
        await RefreshMetricsAsync(cancellationToken);
        return dto;
    }

    public async Task<LinkDestinationProbeResult> ProbeAsync(
        LinkDestinationRecord destination, LinkHealthCheckPolicyRecord policy, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            if (!Uri.TryCreate(destination.Url, UriKind.Absolute, out var baseUri) ||
                !(string.Equals(baseUri.Scheme, "http", StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(baseUri.Scheme, "https", StringComparison.OrdinalIgnoreCase)))
                return new LinkDestinationProbeResult(false, null, "ssrf_invalid_scheme");

            var target = baseUri;
            if (!string.IsNullOrWhiteSpace(policy.HealthCheckPath))
            {
                if (!Uri.TryCreate(baseUri, policy.HealthCheckPath, out target!))
                    return new LinkDestinationProbeResult(false, null, "invalid_health_path");
            }

            var maxRedirects = policy.FollowRedirects ? Math.Clamp(policy.MaxRedirects, 0, 5) : 0;
            for (var redirect = 0; redirect <= maxRedirects; redirect++)
            {
                var validation = await ValidateTargetAsync(target, policy, cancellationToken);
                if (!validation.Allowed)
                    return new LinkDestinationProbeResult(false, null, validation.Error);

                using var handler = new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    AutomaticDecompression = DecompressionMethods.None,
                    MaxResponseHeadersLength = 16,
                    ConnectCallback = async (context, ct) =>
                    {
                        var socket = new Socket(validation.Address!.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
                        {
                            NoDelay = true,
                        };
                        await socket.ConnectAsync(new IPEndPoint(validation.Address, context.DnsEndPoint.Port), ct);
                        return new NetworkStream(socket, ownsSocket: true);
                    },
                };
                using var client = new HttpClient(handler)
                {
                    Timeout = Timeout.InfiniteTimeSpan,
                };
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(Math.Clamp(policy.TimeoutMs, 100, 30_000));
                using var request = new HttpRequestMessage(
                    string.Equals(policy.Method, "HEAD", StringComparison.OrdinalIgnoreCase) ? HttpMethod.Head : HttpMethod.Get,
                    target);
                request.Headers.TryAddWithoutValidation("User-Agent", "TARA-Link-HealthProbe/1.0");
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

                var expected = ParseExpectedCodes(policy.ExpectedStatusCodesJson);
                if (response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or
                    HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect &&
                    policy.FollowRedirects && redirect < maxRedirects && response.Headers.Location is { } location)
                {
                    var next = location.IsAbsoluteUri ? location : new Uri(target, location);
                    target = next;
                    continue;
                }

                var size = await MeasureBodyAsync(response, policy.MaxResponseSizeBytes, timeout.Token);
                if (size is null)
                    return new LinkDestinationProbeResult(false, (int)sw.ElapsedMilliseconds, "response_too_large");
                var success = expected.Contains((int)response.StatusCode);
                return new LinkDestinationProbeResult(
                    success,
                    (int)sw.ElapsedMilliseconds,
                    success ? null : $"unexpected_status_{(int)response.StatusCode}");
            }
            return new LinkDestinationProbeResult(false, (int)sw.ElapsedMilliseconds, "too_many_redirects");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return new LinkDestinationProbeResult(false, (int)sw.ElapsedMilliseconds, "timeout");
        }
        catch (HttpRequestException ex)
        {
            logger.LogDebug(ex, "Health probe failed for destination {DestinationId}.", destination.Id);
            return new LinkDestinationProbeResult(false, (int)sw.ElapsedMilliseconds, "request_failed");
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Health probe error for destination {DestinationId}.", destination.Id);
            return new LinkDestinationProbeResult(false, (int)sw.ElapsedMilliseconds, "probe_error");
        }
    }

    public async Task<(bool Allowed, IPAddress? Address, string? Error)> ValidateTargetAsync(
        Uri target, LinkHealthCheckPolicyRecord policy, CancellationToken cancellationToken)
    {
        if (!string.Equals(target.Scheme, "http", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(target.Scheme, "https", StringComparison.OrdinalIgnoreCase))
            return (false, null, "ssrf_invalid_scheme");
        if (!string.IsNullOrEmpty(target.UserInfo))
            return (false, null, "ssrf_userinfo_forbidden");
        var host = target.Host.Trim().TrimEnd('.').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(host))
            return (false, null, "ssrf_missing_host");
        if (BlockedMetadataHosts.Contains(host))
            return (false, null, "ssrf_metadata_blocked");

        IPAddress[] addresses;
        try
        {
            addresses = await dnsResolver.ResolveAsync(host, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (false, null, "dns_failure");
        }
        if (addresses is null || addresses.Length == 0)
            return (false, null, "dns_failure");

        var allowedPrivateHosts = ParseAllowedHosts(policy.AllowedPrivateHostsJson);
        var privateHostAllowed = policy.AllowPrivateNetwork && allowedPrivateHosts.Contains(host);
        IPAddress? chosen = null;
        foreach (var address in addresses)
        {
            var normalized = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
            if (IsMetadataAddress(normalized))
                return (false, null, "ssrf_metadata_blocked");
            if (IsAlwaysForbidden(normalized))
                return (false, null, "ssrf_forbidden_address");
            if (IsPrivate(normalized))
            {
                if (!privateHostAllowed)
                    return (false, null, "ssrf_private_network_blocked");
                if (allowedPrivateHosts.Contains(normalized.ToString()) || allowedPrivateHosts.Contains(host))
                    chosen ??= normalized;
                else
                    return (false, null, "ssrf_private_network_blocked");
            }
            else
            {
                chosen ??= normalized;
            }
        }
        return chosen is null ? (false, null, "ssrf_no_usable_address") : (true, chosen, null);
    }

    private async Task RefreshMetricsAsync(CancellationToken cancellationToken)
    {
        if (metrics is null) return;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            var states = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(db.LinkDestinationHealthStates, cancellationToken);
            foreach (var status in LinkHealthStatuses.All)
                metrics.SetStatusCount(status, states.Count(s => string.Equals(s.Status, status, StringComparison.OrdinalIgnoreCase)));
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Unable to refresh destination health metrics.");
        }
    }

    private static HashSet<int> ParseExpectedCodes(string json)
    {
        try { return (JsonSerializer.Deserialize<List<int>>(json) ?? [200]).ToHashSet(); }
        catch (JsonException) { return [200]; }
    }

    private static HashSet<string> ParseAllowedHosts(string json)
    {
        try
        {
            return (JsonSerializer.Deserialize<List<string>>(json) ?? [])
                .Select(h => h.Trim().TrimEnd('.').ToLowerInvariant())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static bool IsMetadataAddress(IPAddress address) =>
        address.Equals(IPAddress.Parse("169.254.169.254")) ||
        address.Equals(IPAddress.Parse("169.254.170.2")) ||
        address.Equals(IPAddress.Parse("fd00:ec2::254"));

    private static bool IsAlwaysForbidden(IPAddress address)
    {
        if (IPAddress.IsLoopback(address)) return false; // loopback handled by private network policy/allowlist
        return address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) ||
               address.Equals(IPAddress.Broadcast) || address.IsIPv6Multicast ||
               (address.AddressFamily == AddressFamily.InterNetwork && IsMulticastV4(address));
    }

    private static bool IsMulticastV4(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes.Length == 4 && bytes[0] is >= 224 and <= 239;
    }

    private static bool IsPrivate(IPAddress address)
    {
        if (IPAddress.IsLoopback(address)) return true;
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 10 ||
                   (b[0] == 172 && b[1] is >= 16 and <= 31) ||
                   (b[0] == 192 && b[1] == 168) ||
                   (b[0] == 169 && b[1] == 254) ||
                   (b[0] == 100 && b[1] is >= 64 and <= 127) ||
                   (b[0] == 127);
        }
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal) return true;
            var b = address.GetAddressBytes();
            return (b[0] & 0xFE) == 0xFC || (b[0] == 0xFE && (b[1] & 0xC0) == 0x80);
        }
        return true;
    }

    private static async Task<long?> MeasureBodyAsync(HttpResponseMessage response, int maxBytes, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var buffer = new byte[8192];
        long total = 0;
        while (true)
        {
            var read = await stream.ReadAsync(buffer, cancellationToken);
            if (read <= 0) break;
            total += read;
            if (total > maxBytes) return null;
        }
        return total;
    }
}

public sealed class LinkDestinationHealthProbeHostedService(
    IServiceProvider serviceProvider,
    IConfiguration configuration,
    ILogger<LinkDestinationHealthProbeHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (configuration.GetValue("Tara:Link:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Routing:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Health:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Health:ProbeWorkerEnabled", true))
                {
                    await using var scope = serviceProvider.CreateAsyncScope();
                    var health = scope.ServiceProvider.GetRequiredService<LinkHealthService>();
                    var runner = scope.ServiceProvider.GetRequiredService<LinkDestinationProbeRunner>();
                    var leases = scope.ServiceProvider.GetRequiredService<LinkWorkerLeaseService>();
                    var max = Math.Clamp(configuration.GetValue("Tara:Link:Health:MaxConcurrentProbes", 4), 1, 32);
                    var candidates = await health.GetProbeCandidatesAsync(max, stoppingToken);
                    if (candidates.Count > 0)
                    {
                        var claimed = new List<(Guid DestinationId, string ResourceKey, Guid Token)>();
                        foreach (var candidate in candidates)
                        {
                            var resourceKey = candidate.Destination.Id.ToString("N");
                            var token = await leases.TryAcquireAsync("destination-health-probe", resourceKey, TimeSpan.FromSeconds(60), stoppingToken);
                            if (token is not null) claimed.Add((candidate.Destination.Id, resourceKey, token.Value));
                        }
                        try
                        {
                            await Task.WhenAll(claimed.Select(async item =>
                            {
                                try { await runner.ProbeAndRecordAsync(item.DestinationId, false, stoppingToken); }
                                catch (Exception ex) when (ex is not OperationCanceledException)
                                {
                                    logger.LogDebug(ex, "Destination probe failed for {DestinationId}.", item.DestinationId);
                                }
                            }));
                        }
                        finally
                        {
                            foreach (var item in claimed)
                            {
                                try { await leases.ReleaseAsync("destination-health-probe", item.ResourceKey, item.Token, CancellationToken.None); }
                                catch { /* lease expires; next cycle can claim */ }
                            }
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Link destination health probe cycle failed.");
            }
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Tara:Link:Health:WorkerIntervalSeconds", 2), 1, 60)), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
