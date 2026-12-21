using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using TARA.Contracts.Telemetry;

namespace TARA.Proxy.IntegrationTests.Telemetry;

public class ProxyTelemetryTests : IClassFixture<ProxyTelemetryFactory>
{
    private readonly HttpClient _client;

    public ProxyTelemetryTests(ProxyTelemetryFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Root_echoes_request_correlation_id_in_response()
    {
        const string correlationId = "abc-correlation-test-id";
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Add(TaraTelemetryHeaders.CorrelationId, correlationId);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues(TaraTelemetryHeaders.CorrelationId, out var values));
        Assert.Equal(correlationId, values.Single());
    }

    [Fact]
    public async Task Metrics_endpoint_returns_prometheus_text()
    {
        await _client.GetAsync("/");

        var response = await _client.GetAsync("/metrics");

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("http_server_request_duration", body);
    }
}

public sealed class ProxyTelemetryFactory : WebApplicationFactory<Program>
{
    static ProxyTelemetryFactory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var sandbox = Path.Combine(dir.FullName, "sandbox");
            if (Directory.Exists(sandbox))
            {
                Environment.SetEnvironmentVariable("TARA_SANDBOX_ROOT", sandbox);
                break;
            }

            dir = dir.Parent;
        }
    }
}