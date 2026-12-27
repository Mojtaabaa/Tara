using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace TARA.UnitTests.Links;

public sealed class LinkFeatureDisabledTests : IClassFixture<LinkFeatureDisabledTests.DisabledFactory>
{
    private readonly DisabledFactory _factory;

    public LinkFeatureDisabledTests(DisabledFactory factory) => _factory = factory;

    [Fact]
    public async Task Link_endpoints_are_not_available_when_feature_flag_is_off()
    {
        var client = _factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = "admin@tara.local", password = "Admin123!" });
        login.EnsureSuccessStatusCode();
        var loginBody = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = loginBody.GetProperty("accessToken").GetString()!;

        using var list = new HttpRequestMessage(HttpMethod.Get,
            "/api/v1/environments/11111111-1111-1111-1111-111111111101/links");
        list.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(list);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        using var caps = new HttpRequestMessage(HttpMethod.Get, "/api/v1/link-capabilities");
        caps.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var capsResponse = await client.SendAsync(caps);
        Assert.Equal(HttpStatusCode.OK, capsResponse.StatusCode);
        var body = await capsResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("enabled").GetBoolean());
    }

    public sealed class DisabledFactory : LinkApiFactory
    {
        public DisabledFactory() : base(enabled: false)
        {
        }
    }
}
