using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace TARA.UnitTests.ManagementApi;

public sealed class ManagementOpenApiDocumentTests(ManagementApiFactory factory)
    : IClassFixture<ManagementApiFactory>
{
    [Fact]
    public async Task OpenApi_v1_json_returns_success()
    {
        var client = factory.CreateClient();
        var response = await client.GetAsync("/openapi/v1.json");
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
        Assert.Contains("\"openapi\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OpenApi_L1_link_contract_declares_schemas_statuses_headers_and_etag()
    {
        var client = factory.CreateClient();
        var body = await client.GetStringAsync("/openapi/v1.json");
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var paths = root.GetProperty("paths");
        var schemas = root.GetProperty("components").GetProperty("schemas");

        Assert.True(schemas.TryGetProperty("LinkDto", out var linkSchema));
        Assert.True(linkSchema.GetProperty("properties").TryGetProperty("etag", out _));
        Assert.True(schemas.TryGetProperty("PagedResultOfLinkListItemDto", out var paged));
        var pagedProps = paged.GetProperty("properties");
        foreach (var property in new[] { "items", "page", "pageSize", "total" })
            Assert.True(pagedProps.TryGetProperty(property, out _), $"Paged result missing {property}");
        Assert.True(schemas.TryGetProperty("ProblemDetails", out _));
        Assert.True(schemas.TryGetProperty("ValidationProblemDetails", out _));

        var linkPathCount = 0;
        var linkOperationCount = 0;
        foreach (var path in paths.EnumerateObject())
        {
            if (!path.Name.Contains("/link", StringComparison.Ordinal))
                continue;
            linkPathCount++;
            foreach (var operation in path.Value.EnumerateObject())
            {
                if (operation.Name is not ("get" or "post" or "put" or "delete"))
                    continue;
                linkOperationCount++;
                var responses = operation.Value.GetProperty("responses");
                var success = new[] { "200", "201", "202", "204" }
                    .FirstOrDefault(code => responses.TryGetProperty(code, out _));
                Assert.False(string.IsNullOrEmpty(success), $"{operation.Name} {path.Name} missing success response");
                if (success != "204")
                {
                    var schema = responses.GetProperty(success!).GetProperty("content")
                        .GetProperty("application/json").GetProperty("schema");
                    var schemaRef = schema.TryGetProperty("$ref", out var directRef)
                        ? directRef.GetString()
                        : schema.TryGetProperty("items", out var items) && items.TryGetProperty("$ref", out var itemRef)
                            ? itemRef.GetString()
                            : null;
                    var isBinary = schema.TryGetProperty("type", out var typeElement) &&
                                   typeElement.GetString() == "string" &&
                                   schema.TryGetProperty("format", out var formatElement) &&
                                   formatElement.GetString() == "binary";
                    if (!isBinary)
                    {
                        Assert.False(string.IsNullOrEmpty(schemaRef), $"{operation.Name} {path.Name} success response lacks schema $ref");
                        Assert.StartsWith("#/components/schemas/", schemaRef);
                    }
                }
                Assert.True(responses.TryGetProperty("401", out _), $"{operation.Name} {path.Name} missing 401");
                Assert.True(responses.TryGetProperty("403", out _) ||
                            path.Name.EndsWith("/link-analytics/ingest", StringComparison.Ordinal),
                    $"{operation.Name} {path.Name} missing 403");
            }
        }
        Assert.True(linkPathCount >= 21, $"Expected at least 21 Link paths, found {linkPathCount}");
        Assert.True(linkOperationCount >= 30, $"Expected at least 30 Link operations, found {linkOperationCount}");

        AssertEtagHeader(paths, "/api/v1/environments/{environmentId}/links", "post", "201");
        AssertEtagHeader(paths, "/api/v1/environments/{environmentId}/links/{linkId}", "get", "200");
        AssertEtagHeader(paths, "/api/v1/environments/{environmentId}/links/{linkId}", "put", "200");
        AssertEtagHeader(paths, "/api/v1/environments/{environmentId}/links/{linkId}/duplicate", "post", "201");
        AssertEtagHeader(paths, "/api/v1/environments/{environmentId}/link-domains/{domainId}/verify", "post", "200");
        AssertEtagHeader(paths, "/api/v1/environments/{environmentId}/link-settings", "get", "200");

        var createParameters = paths.GetProperty("/api/v1/environments/{environmentId}/links").GetProperty("post")
            .GetProperty("parameters").EnumerateArray().ToList();
        Assert.Contains(createParameters, p => p.GetProperty("name").GetString() == "Idempotency-Key" &&
                                              p.GetProperty("in").GetString() == "header");
        var updateParameters = paths.GetProperty("/api/v1/environments/{environmentId}/links/{linkId}").GetProperty("put")
            .GetProperty("parameters").EnumerateArray().ToList();
        Assert.Contains(updateParameters, p => p.GetProperty("name").GetString() == "If-Match" &&
                                              p.GetProperty("in").GetString() == "header");
    }

    [Fact]
    public async Task OpenApi_snapshot_matches_generated_contract()
    {
        var client = factory.CreateClient();
        var generated = JsonNode.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var snapshotPath = Path.Combine(LocateRepoRoot(), "docs", "API", "management-openapi.v1.json");
        var snapshot = JsonNode.Parse(await File.ReadAllTextAsync(snapshotPath));
        // Servers[0].url reflects the request host and is environment-specific; all contract content must match.
        if (generated is JsonObject generatedObject) generatedObject.Remove("servers");
        if (snapshot is JsonObject snapshotObject) snapshotObject.Remove("servers");
        Assert.True(JsonNode.DeepEquals(snapshot, generated),
            "docs/API/management-openapi.v1.json is stale; re-run scripts/Export-ManagementOpenApi.ps1.");
    }

    private static void AssertEtagHeader(JsonElement paths, string path, string method, string status)
    {
        var response = paths.GetProperty(path).GetProperty(method).GetProperty("responses").GetProperty(status);
        Assert.True(response.TryGetProperty("headers", out var headers), $"{method} {path} {status} missing response headers");
        Assert.True(headers.TryGetProperty("ETag", out var etag), $"{method} {path} {status} missing ETag header");
        Assert.Equal("string", etag.GetProperty("schema").GetProperty("type").GetString());
    }

    private static string LocateRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "TARA.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not find repository root from test output directory.");
    }
}

public sealed class ManagementApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"tara-tests-{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Tara:UseInMemoryDatabase", "true");
        builder.UseSetting("Tara:InMemoryDatabaseName", _dbName);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Tara:UseInMemoryDatabase"] = "true",
                ["Tara:InMemoryDatabaseName"] = _dbName,
                ["Tara:Pilot:SeedDefaults"] = "false",
                ["Tara:Integrations:RabbitMq:Enabled"] = "false",
            });
        });
    }
}