using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using TARA.Management.API.Links;
using TARA.Persistence.Entities;

namespace TARA.UnitTests.Links;

public sealed class LinkL3HealthProbeTests
{
    private sealed class FakeDns : Dictionary<string, IPAddress[]>, ILinkProbeDnsResolver
    {
        public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken) =>
            Task.FromResult(TryGetValue(host, out var addresses) ? addresses : []);
    }

    private static LinkDestinationProbeRunner Runner(ILinkProbeDnsResolver dns) =>
        new(null!, dns, new ConfigurationBuilder().Build(), null!,
            NullLogger<LinkDestinationProbeRunner>.Instance, null);

    private static LinkDestinationRecord Destination(string url) => new()
    {
        Id = Guid.NewGuid(),
        LinkId = Guid.NewGuid(),
        Url = url,
        Name = "Test",
    };

    private static LinkHealthCheckPolicyRecord Policy(
        bool allowPrivate = false, string allowedHosts = "[]", int timeoutMs = 2000,
        int maxBytes = 65536, int maxRedirects = 0, bool followRedirects = false,
        string path = "/health", string expected = "[200]") => new()
    {
        Id = Guid.NewGuid(),
        Name = "policy",
        Enabled = true,
        Method = "GET",
        HealthCheckPath = path,
        TimeoutMs = timeoutMs,
        IntervalSeconds = 30,
        ExpectedStatusCodesJson = expected,
        FailureThreshold = 2,
        RecoveryThreshold = 2,
        CooldownSeconds = 10,
        MaxResponseSizeBytes = maxBytes,
        AllowPrivateNetwork = allowPrivate,
        AllowedPrivateHostsJson = allowedHosts,
        FollowRedirects = followRedirects,
        MaxRedirects = maxRedirects,
    };

    [Fact]
    public async Task Ssrf_validation_blocks_private_loopback_metadata_and_bad_schemes_and_allows_explicit_hosts()
    {
        var dns = new FakeDns
        {
            ["public.example.test"] = [IPAddress.Parse("93.184.216.34")],
            ["private.example.test"] = [IPAddress.Parse("10.0.0.5")],
            ["loopback.example.test"] = [IPAddress.Parse("127.0.0.1")],
            ["mixed.example.test"] = [IPAddress.Parse("93.184.216.34"), IPAddress.Parse("192.168.1.10")],
            ["metadata.example.test"] = [IPAddress.Parse("169.254.169.254")],
            ["v6local.example.test"] = [IPAddress.Parse("fd00::1")],
        };
        var runner = Runner(dns);
        var policy = Policy();

        var ok = await runner.ValidateTargetAsync(new Uri("https://public.example.test/health"), policy, default);
        Assert.True(ok.Allowed);
        Assert.Equal(IPAddress.Parse("93.184.216.34"), ok.Address);

        foreach (var url in new[]
                 {
                     "ftp://public.example.test/x", "file:///etc/passwd", "http://user:pass@public.example.test/x",
                     "http://private.example.test/health", "http://loopback.example.test/health",
                     "http://mixed.example.test/health", "http://metadata.example.test/health",
                     "http://169.254.169.254/latest/meta-data", "http://v6local.example.test/health",
                     "http://metadata.google.internal/x", "http://127.0.0.1/health",
                 })
        {
            var result = await runner.ValidateTargetAsync(new Uri(url), policy, default);
            Assert.False(result.Allowed, url);
            Assert.NotNull(result.Error);
        }

        var dnsFail = await runner.ValidateTargetAsync(new Uri("http://missing.example.test/x"), policy, default);
        Assert.False(dnsFail.Allowed);
        Assert.Equal("dns_failure", dnsFail.Error);

        var allowedPrivate = Policy(allowPrivate: true, allowedHosts: "[\"private.example.test\"]");
        var privateOk = await runner.ValidateTargetAsync(new Uri("http://private.example.test/health"), allowedPrivate, default);
        Assert.True(privateOk.Allowed);
        Assert.Equal(IPAddress.Parse("10.0.0.5"), privateOk.Address);
        // Host allowlist does not open loopback or metadata.
        var loopbackStill = await runner.ValidateTargetAsync(new Uri("http://127.0.0.1/health"), allowedPrivate, default);
        Assert.False(loopbackStill.Allowed);
        var metadataStill = await runner.ValidateTargetAsync(new Uri("http://169.254.169.254/x"), allowedPrivate, default);
        Assert.False(metadataStill.Allowed);
    }

    [Fact]
    public async Task Probe_to_loopback_server_respects_private_allowlist_status_size_and_timeout()
    {
        using var server = new LoopbackHttpServer();
        var dns = new FakeDns { ["127.0.0.1"] = [IPAddress.Parse("127.0.0.1")] };
        var runner = Runner(dns);
        var destination = Destination($"http://127.0.0.1:{server.Port}");

        // Default policy blocks loopback.
        var blocked = await runner.ProbeAsync(destination, Policy(), default);
        Assert.False(blocked.Success);
        Assert.Equal("ssrf_private_network_blocked", blocked.Error);

        // Explicit allowlist permits loopback probe and expected 200 succeeds.
        var allowed = Policy(allowPrivate: true, allowedHosts: "[\"127.0.0.1\"]");
        server.Respond = _ => "HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nOK";
        var success = await runner.ProbeAsync(destination, allowed, default);
        Assert.True(success.Success, success.Error);
        Assert.NotNull(success.LatencyMs);
        Assert.Null(success.Error);

        // Unexpected status fails.
        server.Respond = _ => "HTTP/1.1 503 Service Unavailable\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
        var badStatus = await runner.ProbeAsync(destination, allowed, default);
        Assert.False(badStatus.Success);
        Assert.Equal("unexpected_status_503", badStatus.Error);

        // Oversized response fails without buffering beyond limit.
        var big = new string('x', 4096);
        server.Respond = _ => $"HTTP/1.1 200 OK\r\nContent-Length: {big.Length}\r\nConnection: close\r\n\r\n{big}";
        var smallPolicy = Policy(allowPrivate: true, allowedHosts: "[\"127.0.0.1\"]", maxBytes: 1024);
        var tooLarge = await runner.ProbeAsync(destination, smallPolicy, default);
        Assert.False(tooLarge.Success);
        Assert.Equal("response_too_large", tooLarge.Error);

        // Timeout fails cleanly.
        server.Respond = _ =>
        {
            Thread.Sleep(500);
            return "HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
        };
        var shortTimeout = Policy(allowPrivate: true, allowedHosts: "[\"127.0.0.1\"]", timeoutMs: 100);
        var timeout = await runner.ProbeAsync(destination, shortTimeout, default);
        Assert.False(timeout.Success);
        Assert.Equal("timeout", timeout.Error);
    }

    private sealed class LoopbackHttpServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
        public Func<string, string> Respond { get; set; } =
            _ => "HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";

        public LoopbackHttpServer()
        {
            _listener.Start();
            _loop = Task.Run(AcceptLoopAsync);
        }

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await _listener.AcceptTcpClientAsync(_cts.Token); }
                catch { break; }
                _ = Task.Run(async () =>
                {
                    using (client)
                    {
                        try
                        {
                            var stream = client.GetStream();
                            var buffer = new byte[4096];
                            var read = await stream.ReadAsync(buffer, _cts.Token);
                            var request = Encoding.ASCII.GetString(buffer, 0, Math.Max(0, read));
                            var firstLine = request.Split("\r\n")[0];
                            var response = Respond(firstLine);
                            var bytes = Encoding.ASCII.GetBytes(response);
                            await stream.WriteAsync(bytes, _cts.Token);
                            await stream.FlushAsync(_cts.Token);
                        }
                        catch
                        {
                            // Connection closed by timeout tests.
                        }
                    }
                });
            }
        }

        public void Dispose()
        {
            _cts.Cancel();
            _listener.Stop();
            try { _loop.Wait(1000); } catch { }
            _cts.Dispose();
        }
    }
}
