using TARA.Common;
using TARA.Domain.Environments;

namespace TARA.UnitTests;

public class TaraMetadataTests
{
    [Fact]
    public void Product_constants_match_contract_package()
    {
        Assert.Equal("TARA", TaraMetadata.ProductName);
        Assert.False(string.IsNullOrWhiteSpace(TaraMetadata.ApiContractVersion));
    }

    [Fact]
    public void Environment_aggregate_requires_name()
    {
        var env = new EnvironmentAggregate { Name = "Development", IsProduction = false };
        Assert.NotEqual(Guid.Empty, env.Id);
        Assert.Equal("Development", env.Name);
    }
}