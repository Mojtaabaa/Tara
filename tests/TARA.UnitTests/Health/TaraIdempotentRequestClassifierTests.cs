using Microsoft.AspNetCore.Http;
using TARA.Health.Resilience;

namespace TARA.UnitTests.Health;

public class TaraIdempotentRequestClassifierTests
{
    [Theory]
    [InlineData("GET", true)]
    [InlineData("HEAD", true)]
    [InlineData("POST", false)]
    [InlineData("PUT", false)]
    public void Safe_methods_only_for_readonly_verbs(string method, bool expected)
    {
        var headers = new HeaderDictionary();
        Assert.Equal(expected, TaraIdempotentRequestClassifier.IsSafeToRetry(method, headers));
    }

    [Fact]
    public void Post_with_idempotency_key_is_safe()
    {
        var headers = new HeaderDictionary
        {
            [TaraIdempotentRequestClassifier.IdempotencyKeyHeader] = "key-1",
        };

        Assert.True(TaraIdempotentRequestClassifier.IsSafeToRetry("POST", headers));
    }

    [Fact]
    public void Post_with_tara_marker_is_safe()
    {
        var headers = new HeaderDictionary
        {
            [TaraIdempotentRequestClassifier.TaraIdempotentHeader] = "true",
        };

        Assert.True(TaraIdempotentRequestClassifier.IsSafeToRetry("POST", headers));
    }
}