using TARA.Common.Links;
using TARA.LinkResolver;

namespace TARA.UnitTests.Links;

public sealed class LinkRulesTests
{
    [Fact]
    public void Generated_slug_uses_url_safe_alphabet_and_requested_length()
    {
        var slug = LinkSlugRules.Generate(12, _ => 0);
        Assert.Equal(12, slug.Length);
        Assert.All(slug, c => Assert.Contains(c, LinkSlugRules.GeneratedAlphabet));

        var randomSlug = LinkSlugRules.Generate();
        Assert.Equal(LinkSlugRules.DefaultLength, randomSlug.Length);
        Assert.Matches("^[a-z2-9]+$", randomSlug);
    }

    [Theory]
    [InlineData("training")]
    [InlineData("my-link_01")]
    [InlineData("abc")]
    public void Valid_custom_slugs_pass(string slug)
    {
        Assert.True(LinkSlugRules.TryValidateCustom(slug, 3, 64, null, out var normalized, out var errors));
        Assert.Empty(errors);
        Assert.Equal(slug.ToLowerInvariant(), normalized);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("-bad")]
    [InlineData("bad-")]
    [InlineData("bad slug")]
    [InlineData("bad/slug")]
    [InlineData("api")]
    [InlineData("_debug")]
    [InlineData("__tara")]
    [InlineData("Admin")]
    public void Invalid_or_reserved_custom_slugs_fail(string slug)
    {
        var ok = LinkSlugRules.TryValidateCustom(slug, 3, 64, null, out _, out var errors);
        Assert.False(ok);
        Assert.NotEmpty(errors);
    }

    [Theory]
    [InlineData("https://example.test/register?course=42", true)]
    [InlineData("http://example.test/", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,hi", false)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("https://user:pass@example.test/", false)]
    [InlineData("https://127.0.0.1/", false)]
    [InlineData("http://localhost/", false)]
    [InlineData("http://169.254.169.254/latest/meta-data", false)]
    [InlineData("http://10.0.0.5/internal", false)]
    [InlineData("http://[::1]/", false)]
    public void Destination_url_validation_enforces_public_http_policy(string url, bool expected)
    {
        var ok = LinkUrlRules.TryValidateDestinationUrl(url, out _, out var errors);
        Assert.Equal(expected, ok);
        if (!expected) Assert.NotEmpty(errors);
    }

    [Fact]
    public void Destination_url_validation_rejects_control_characters_and_userinfo()
    {
        Assert.False(LinkUrlRules.TryValidateDestinationUrl("https://example.test/\r\nSet-Cookie: x=1", out _, out _));
        Assert.False(LinkUrlRules.TryValidateDestinationUrl("https://example.test/\u0000", out _, out _));
        Assert.False(LinkUrlRules.TryValidateDestinationUrl("https://user@example.test/", out _, out _));
    }

    [Fact]
    public void Private_destination_is_allowed_only_with_explicit_policy()
    {
        Assert.False(LinkUrlRules.TryValidateDestinationUrl("http://10.1.2.3/path", out _, out _));
        Assert.True(LinkUrlRules.TryValidateDestinationUrl("http://10.1.2.3/path", out _, out _, allowPrivateNetwork: true));
    }

    [Fact]
    public void Host_normalization_accepts_subdomain_and_rejects_urls_or_ips()
    {
        Assert.True(LinkUrlRules.TryNormalizeHost("Go.Example.IR.", out var host, out _));
        Assert.Equal("go.example.ir", host);
        Assert.False(LinkUrlRules.TryNormalizeHost("https://go.example.ir", out _, out _));
        Assert.False(LinkUrlRules.TryNormalizeHost("127.0.0.1", out _, out _));
        Assert.False(LinkUrlRules.TryNormalizeHost("go.example.ir/path", out _, out _));
    }

    [Fact]
    public void Query_policy_defaults_to_dropping_incoming_query_and_applies_priority()
    {
        var destination = new Uri("https://dest.example.test/path?keep=dest&fixed=dest&utm_source=dest");
        var incoming = new[]
        {
            new KeyValuePair<string, string>("keep", "new"),
            new KeyValuePair<string, string>("blocked", "secret"),
            new KeyValuePair<string, string>("fixed", "attacker"),
            new KeyValuePair<string, string>("utm_source", "attacker-utm"),
        };
        var policy = new LinkQueryPolicySpec
        {
            Mode = LinkQueryModes.AllowList,
            AllowedParams = ["keep"],
            FixedParams = new Dictionary<string, string> { ["fixed"] = "safe" },
            Utm = new LinkUtmSpec { Source = "official", Override = true },
        };

        var result = LinkQueryStringBuilder.Apply(destination, policy, incoming);
        var query = result.Query.TrimStart('?').Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => p[1]);

        Assert.Equal("new", query["keep"]);
        Assert.Equal("safe", query["fixed"]);
        Assert.Equal("official", query["utm_source"]);
        Assert.DoesNotContain("blocked", query.Keys);
        Assert.Equal("https://dest.example.test/path", result.GetLeftPart(UriPartial.Path));
    }

    [Fact]
    public void Query_policy_none_does_not_forward_incoming_query()
    {
        var destination = new Uri("https://dest.example.test/path?existing=1");
        var incoming = new[] { new KeyValuePair<string, string>("token", "abc") };
        var result = LinkQueryStringBuilder.Apply(destination, new LinkQueryPolicySpec(), incoming);
        Assert.Equal("?existing=1", result.Query);
    }

    [Fact]
    public void Query_policy_validation_rejects_dangerous_fixed_values()
    {
        var errors = LinkQueryStringBuilder.ValidatePolicy(new LinkQueryPolicySpec
        {
            Mode = LinkQueryModes.All,
            FixedParams = new Dictionary<string, string> { ["x"] = "bad\r\nvalue" },
        });
        Assert.NotEmpty(errors);
    }

    [Fact]
    public void Self_redirect_detection_matches_host_and_slug()
    {
        Assert.True(LinkUrlRules.IsRedirectToSelf(new Uri("https://go.example.test/Training"), "go.example.test", "training"));
        Assert.False(LinkUrlRules.IsRedirectToSelf(new Uri("https://dest.example.test/training"), "go.example.test", "training"));
    }

    [Fact]
    public void Reserved_paths_are_not_slugs()
    {
        Assert.True(LinkSlugRules.IsReservedPath("/health/live"));
        Assert.True(LinkSlugRules.IsReservedPath("/api/v1/links"));
        Assert.True(LinkSlugRules.IsReservedPath("/__tara/confirm/x"));
        Assert.False(LinkSlugRules.IsReservedPath("/training"));
    }

    [Fact]
    public void In_memory_rate_limiter_blocks_after_limit_within_same_window()
    {
        var limiter = new InMemoryLinkRateLimiter();
        var key = $"go.example.test|{Guid.NewGuid():N}";
        for (var i = 0; i < 3; i++)
            Assert.True(limiter.TryAcquire(key, 3).Allowed);
        var blocked = limiter.TryAcquire(key, 3);
        Assert.False(blocked.Allowed);
        Assert.InRange(blocked.RetryAfterSeconds, 1, 60);
    }
}
