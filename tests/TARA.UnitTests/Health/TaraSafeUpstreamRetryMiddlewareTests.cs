using TARA.Health.Resilience;

namespace TARA.UnitTests.Health;

public class TaraSafeUpstreamRetryMiddlewareTests
{
    [Theory]
    [InlineData(502, true)]
    [InlineData(503, true)]
    [InlineData(504, true)]
    [InlineData(500, false)]
    [InlineData(200, false)]
    public void ShouldRetry_matches_gateway_status_codes(int statusCode, bool expected)
    {
        Assert.Equal(expected, TaraSafeUpstreamRetryMiddleware.IsRetryableStatusCode(statusCode));
    }
}