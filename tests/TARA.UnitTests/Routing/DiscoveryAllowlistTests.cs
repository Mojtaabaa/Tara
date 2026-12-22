using TARA.Domain.Routing;

namespace TARA.UnitTests.Routing;

public sealed class DiscoveryAllowlistTests
{
    [Fact]
    public void Allowlist_empty_permits_any_host()
    {
        var uri = new Uri("http://backend.internal:8080/");
        Assert.True(DiscoveryDestinationAllowlist.IsHostAllowed(uri, []));
    }

    [Fact]
    public void Allowlist_rejects_unknown_host()
    {
        var uri = new Uri("http://evil.example/");
        Assert.False(DiscoveryDestinationAllowlist.IsHostAllowed(uri, ["internal"]));
    }

    [Fact]
    public void Allowlist_accepts_suffix_match()
    {
        var uri = new Uri("http://api.corp.internal/");
        Assert.True(DiscoveryDestinationAllowlist.IsHostAllowed(uri, ["corp.internal"]));
    }
}