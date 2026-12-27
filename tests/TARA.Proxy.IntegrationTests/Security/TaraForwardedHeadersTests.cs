using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TARA.Runtime.Configuration;

namespace TARA.Tests.ProxyIntegration.Security;

public sealed class TaraForwardedHeadersTests
{
    private sealed record Result(IPAddress? RemoteIp, string Scheme, string Host, bool HasForwardedFor, bool HasForwardedProto, bool HasForwardedHost);

    private static async Task<Result> ExecuteAsync(
        Dictionary<string, string?> configValues,
        string peerIp,
        string forwardedFor = "203.0.113.9",
        string forwardedProto = "https",
        string forwardedHost = "go.example.test")
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configValues)
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTaraForwardedHeaders(configuration);
        await using var provider = services.BuildServiceProvider();

        var app = new ApplicationBuilder(provider);
        app.UseTaraSpoofedForwardedHeaderSanitizer();
        app.UseForwardedHeaders();
        app.Run(context =>
        {
            context.Response.Headers["X-Test-RemoteIp"] = context.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
            context.Response.Headers["X-Test-Scheme"] = context.Request.Scheme;
            context.Response.Headers["X-Test-Host"] = context.Request.Host.Value;
            context.Response.Headers["X-Test-HasForwardedFor"] = context.Request.Headers.ContainsKey("X-Forwarded-For").ToString();
            context.Response.Headers["X-Test-HasForwardedProto"] = context.Request.Headers.ContainsKey("X-Forwarded-Proto").ToString();
            context.Response.Headers["X-Test-HasForwardedHost"] = context.Request.Headers.ContainsKey("X-Forwarded-Host").ToString();
            return Task.CompletedTask;
        });
        var pipeline = app.Build();

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(peerIp);
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("internal.local:8080");
        context.Request.Headers["X-Forwarded-For"] = forwardedFor;
        context.Request.Headers["X-Forwarded-Proto"] = forwardedProto;
        context.Request.Headers["X-Forwarded-Host"] = forwardedHost;
        context.Request.Headers["X-Real-IP"] = "198.51.100.77";
        context.Request.Headers["Forwarded"] = "for=198.51.100.77;host=spoofed.example.test;proto=https";

        await pipeline(context);

        return new Result(
            context.Connection.RemoteIpAddress,
            context.Response.Headers["X-Test-Scheme"].ToString(),
            context.Response.Headers["X-Test-Host"].ToString(),
            bool.Parse(context.Response.Headers["X-Test-HasForwardedFor"].ToString()),
            bool.Parse(context.Response.Headers["X-Test-HasForwardedProto"].ToString()),
            bool.Parse(context.Response.Headers["X-Test-HasForwardedHost"].ToString()));
    }

    [Fact]
    public async Task Default_configuration_strips_spoofed_headers_even_from_loopback()
    {
        var result = await ExecuteAsync([], "127.0.0.1");

        Assert.Equal("127.0.0.1", result.RemoteIp?.ToString());
        Assert.Equal("http", result.Scheme);
        Assert.Equal("internal.local:8080", result.Host);
        Assert.False(result.HasForwardedFor);
        Assert.False(result.HasForwardedProto);
        Assert.False(result.HasForwardedHost);
    }

    [Fact]
    public async Task Trusted_proxy_ip_resolves_client_ip_proto_and_host()
    {
        var result = await ExecuteAsync(new Dictionary<string, string?>
        {
            ["Tara:ForwardedHeaders:Enabled"] = "true",
            ["Tara:ForwardedHeaders:KnownProxies:0"] = "10.0.0.5",
            ["Tara:ForwardedHeaders:ForwardLimit"] = "1",
        }, "10.0.0.5");

        Assert.Equal("203.0.113.9", result.RemoteIp?.ToString());
        Assert.Equal("https", result.Scheme);
        Assert.Equal("go.example.test", result.Host);
    }

    [Fact]
    public async Task Trusted_network_cidr_resolves_client_ip()
    {
        var result = await ExecuteAsync(new Dictionary<string, string?>
        {
            ["Tara:ForwardedHeaders:Enabled"] = "true",
            ["Tara:ForwardedHeaders:KnownNetworks:0"] = "10.20.0.0/16",
        }, "10.20.3.4");

        Assert.Equal("203.0.113.9", result.RemoteIp?.ToString());
        Assert.Equal("https", result.Scheme);
    }

    [Fact]
    public async Task Untrusted_proxy_peer_headers_are_ignored_and_stripped()
    {
        var result = await ExecuteAsync(new Dictionary<string, string?>
        {
            ["Tara:ForwardedHeaders:Enabled"] = "true",
            ["Tara:ForwardedHeaders:KnownProxies:0"] = "10.0.0.5",
        }, "10.0.0.6");

        Assert.Equal("10.0.0.6", result.RemoteIp?.ToString());
        Assert.Equal("http", result.Scheme);
        Assert.Equal("internal.local:8080", result.Host);
        Assert.False(result.HasForwardedFor);
        Assert.False(result.HasForwardedProto);
        Assert.False(result.HasForwardedHost);
    }

    [Fact]
    public async Task Invalid_or_wildcard_configuration_fails_closed()
    {
        var result = await ExecuteAsync(new Dictionary<string, string?>
        {
            ["Tara:ForwardedHeaders:Enabled"] = "true",
            ["Tara:ForwardedHeaders:KnownProxies:0"] = "not-an-ip",
            ["Tara:ForwardedHeaders:KnownNetworks:0"] = "0.0.0.0/0",
            ["Tara:ForwardedHeaders:KnownNetworks:1"] = "10.0.0.0/99",
        }, "10.0.0.5");

        Assert.Equal("10.0.0.5", result.RemoteIp?.ToString());
        Assert.Equal("http", result.Scheme);
        Assert.Equal("internal.local:8080", result.Host);
        Assert.False(result.HasForwardedFor);
    }

    [Fact]
    public async Task Multi_proxy_chain_with_forward_limit_resolves_first_untrusted_client()
    {
        var result = await ExecuteAsync(new Dictionary<string, string?>
        {
            ["Tara:ForwardedHeaders:Enabled"] = "true",
            ["Tara:ForwardedHeaders:KnownProxies:0"] = "10.0.0.1",
            ["Tara:ForwardedHeaders:KnownProxies:1"] = "10.0.0.2",
            ["Tara:ForwardedHeaders:ForwardLimit"] = "2",
        }, "10.0.0.2", forwardedFor: "203.0.113.9, 10.0.0.1");

        Assert.Equal("203.0.113.9", result.RemoteIp?.ToString());
        Assert.Equal("https", result.Scheme);
        Assert.Equal("go.example.test", result.Host);
    }

    [Fact]
    public async Task Spoofed_leftmost_client_entry_in_trusted_chain_is_not_selected()
    {
        var result = await ExecuteAsync(new Dictionary<string, string?>
        {
            ["Tara:ForwardedHeaders:Enabled"] = "true",
            ["Tara:ForwardedHeaders:KnownProxies:0"] = "10.0.0.1",
            ["Tara:ForwardedHeaders:KnownProxies:1"] = "10.0.0.2",
            ["Tara:ForwardedHeaders:ForwardLimit"] = "2",
        }, "10.0.0.2", forwardedFor: "198.51.100.77, 203.0.113.9, 10.0.0.1");

        Assert.NotEqual("198.51.100.77", result.RemoteIp?.ToString());
        Assert.True(
            result.RemoteIp?.ToString() is "203.0.113.9" or "10.0.0.2",
            $"Unexpected resolved client IP: {result.RemoteIp}");
    }

    [Fact]
    public async Task Disabled_forwarded_header_types_are_stripped_even_from_trusted_proxy()
    {
        var result = await ExecuteAsync(new Dictionary<string, string?>
        {
            ["Tara:ForwardedHeaders:Enabled"] = "true",
            ["Tara:ForwardedHeaders:KnownProxies:0"] = "10.0.0.5",
            ["Tara:ForwardedHeaders:AcceptXForwardedProto"] = "false",
            ["Tara:ForwardedHeaders:AcceptXForwardedHost"] = "false",
        }, "10.0.0.5");

        Assert.Equal("203.0.113.9", result.RemoteIp?.ToString());
        Assert.Equal("http", result.Scheme);
        Assert.Equal("internal.local:8080", result.Host);
        Assert.False(result.HasForwardedProto);
        Assert.False(result.HasForwardedHost);
    }
}
