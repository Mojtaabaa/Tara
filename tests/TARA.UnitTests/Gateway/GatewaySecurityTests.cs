using TARA.Common.Security;
using TARA.Gateway;

namespace TARA.UnitTests.Gateway;

public sealed class GatewaySecurityTests
{
    public const string DevGatewayApiKey = "dev-gateway-key";
    public const string DevGatewaySalt = "dev-gateway-salt";
    public static string DevGatewayApiKeyHash => GatewayApiKeyHasher.Hash(DevGatewayApiKey, DevGatewaySalt);
    [Fact]
    public void ApiKey_hash_is_case_insensitive_hex()
    {
        var hash = GatewayApiKeyHasher.Hash("test-key", "salt");
        Assert.Equal(64, hash.Length);
        Assert.Equal(hash, hash.ToLowerInvariant());
    }

    [Fact]
    public void Ip_cidr_allows_loopback()
    {
        Assert.True(GatewayIpMatcher.IsAllowed(
            System.Net.IPAddress.Loopback,
            ["127.0.0.0/8"],
            []));
    }

    [Fact]
    public void Dev_gateway_api_key_hash_is_documented()
    {
        Assert.Equal(64, DevGatewayApiKeyHash.Length);
    }
}