using TARA.Balancing;

namespace TARA.UnitTests.Balancing;

public sealed class EwmaLatencyStoreTests
{
    [Fact]
    public void Record_updates_ewma_toward_sample()
    {
        var store = new EwmaLatencyStore();
        var before = store.GetOrWarmup("d1");
        store.Record("d1", 200);
        var after = store.GetOrWarmup("d1");
        Assert.True(after > before);
        Assert.True(after < 200);
    }
}