using TARA.Application.Release;
using TARA.Contracts.Release;

namespace TARA.UnitTests.Release;

public sealed class CanaryAutoRollbackEvaluatorTests
{
    [Theory]
    [InlineData(0, 10, 100, false)]
    [InlineData(9, 5, 50, false)]
    [InlineData(10, 5, 50, true)]
    [InlineData(100, 29, 30, false)]
    [InlineData(100, 30, 30, true)]
    public void ShouldRollback_uses_threshold_and_min_requests(
        long requests,
        long errors,
        double maxPercent,
        bool expected)
    {
        var errorPercent = requests == 0 ? 0 : errors * 100.0 / requests;
        var dto = new CanaryAnalyticsDto("5m", requests, errors, errorPercent);
        var result = CanaryAutoRollbackEvaluator.ShouldRollback(dto, minCanaryRequests: 10, maxCanaryErrorPercent: maxPercent);
        Assert.Equal(expected, result);
    }
}