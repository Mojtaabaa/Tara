using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TARA.Poc.IntegrationTests;

public class MockBackendHealthTests : IClassFixture<WebApplicationFactory<TARA.Poc.MockBackend.Program>>
{
    private readonly HttpClient _client;

    public MockBackendHealthTests(WebApplicationFactory<TARA.Poc.MockBackend.Program> factory)
    {
        Environment.SetEnvironmentVariable("TARA_UNHEALTHY", null);
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_ReturnsOk_ByDefault()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task LargeStream_ReturnsSixteenMegabytes()
    {
        using var response = await _client.GetAsync("/stream/large");

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync();
        long total = 0;
        var buffer = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(buffer)) > 0)
            total += read;

        Assert.Equal(64 * 1024 * 256, total);
    }
}