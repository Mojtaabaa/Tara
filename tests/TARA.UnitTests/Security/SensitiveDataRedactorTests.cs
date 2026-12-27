using TARA.Common.Security;

namespace TARA.UnitTests.Security;

public sealed class SensitiveDataRedactorTests
{
    [Fact]
    public void RedactJson_redacts_nested_sensitive_fields_without_touching_safe_fields()
    {
        const string json = """
        {
          "title": "safe title",
          "destinationUrl": "https://example.test/path?ref=1",
          "password": "P@ssw0rd!",
          "nested": {
            "apiKey": "key-123",
            "items": [
              { "access_token": "tok-abc", "name": "item-one" },
              { "refreshToken": "ref-xyz", "ok": true }
            ]
          }
        }
        """;

        var result = SensitiveDataRedactor.RedactJson(json);

        Assert.NotNull(result);
        Assert.DoesNotContain("P@ssw0rd!", result, StringComparison.Ordinal);
        Assert.DoesNotContain("key-123", result, StringComparison.Ordinal);
        Assert.DoesNotContain("tok-abc", result, StringComparison.Ordinal);
        Assert.DoesNotContain("ref-xyz", result, StringComparison.Ordinal);
        Assert.Contains("safe title", result!, StringComparison.Ordinal);
        Assert.Contains("item-one", result!, StringComparison.Ordinal);
        Assert.Contains(SensitiveDataRedactor.Redacted, result!, StringComparison.Ordinal);
    }

    [Fact]
    public void RedactJson_redacts_bearer_and_connection_string_values()
    {
        const string json = """
        {
          "mode": "Bearer abc.def.ghi",
          "note": "Server=x;Password=TopSecret9;User=sa"
        }
        """;

        var result = SensitiveDataRedactor.RedactJson(json);

        Assert.NotNull(result);
        Assert.DoesNotContain("abc.def.ghi", result!, StringComparison.Ordinal);
        Assert.DoesNotContain("TopSecret9", result!, StringComparison.Ordinal);
    }

    [Fact]
    public void RedactJson_fails_closed_for_invalid_json()
    {
        const string raw = "{ password: 'raw-secret' ";

        var result = SensitiveDataRedactor.RedactJson(raw);

        Assert.Equal(SensitiveDataRedactor.InvalidJsonBody, result);
        Assert.DoesNotContain("raw-secret", result!, StringComparison.Ordinal);
    }

    [Fact]
    public void RedactBody_never_returns_non_json_body()
    {
        var result = SensitiveDataRedactor.RedactBody("password=raw-secret", "application/x-www-form-urlencoded");

        Assert.Equal(SensitiveDataRedactor.NonJsonBody, result);
        Assert.DoesNotContain("raw-secret", result!, StringComparison.Ordinal);
    }

    [Fact]
    public void RedactUrl_redacts_sensitive_query_parameters_and_userinfo()
    {
        var url = "https://user:pass@example.test/callback?keep=1&token=abc123&api_key=k999&code=xyz";

        var result = SensitiveDataRedactor.RedactUrl(url);

        Assert.NotNull(result);
        Assert.DoesNotContain("user:pass", result!, StringComparison.Ordinal);
        Assert.DoesNotContain("abc123", result!, StringComparison.Ordinal);
        Assert.DoesNotContain("k999", result!, StringComparison.Ordinal);
        Assert.DoesNotContain("xyz", result!, StringComparison.Ordinal);
        Assert.Contains("keep=1", result!, StringComparison.Ordinal);
    }

    [Fact]
    public void RedactHeaders_redacts_authorization_cookie_and_api_key()
    {
        var headers = new Dictionary<string, string>
        {
            ["Authorization"] = "Bearer secret-token",
            ["Cookie"] = "session=abc",
            ["X-Api-Key"] = "api-secret",
            ["X-Correlation-Id"] = "corr-1",
            ["Referer"] = "https://example.test/?token=hidden",
        };

        var result = SensitiveDataRedactor.RedactHeaders(headers);

        Assert.Equal(SensitiveDataRedactor.Redacted, result["Authorization"]);
        Assert.Equal(SensitiveDataRedactor.Redacted, result["Cookie"]);
        Assert.Equal(SensitiveDataRedactor.Redacted, result["X-Api-Key"]);
        Assert.Equal("corr-1", result["X-Correlation-Id"]);
        Assert.DoesNotContain("hidden", result["Referer"], StringComparison.Ordinal);
    }

    [Fact]
    public void RedactText_redacts_plain_exception_messages()
    {
        var message = "Login failed for user sa with Password=SuperSecret! and Bearer abc.def";

        var result = SensitiveDataRedactor.RedactText(message);

        Assert.NotNull(result);
        Assert.DoesNotContain("SuperSecret!", result!, StringComparison.Ordinal);
        Assert.DoesNotContain("abc.def", result!, StringComparison.Ordinal);
    }
}
