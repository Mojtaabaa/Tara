using TARA.Application.Routing;
using TARA.Contracts.Routing;

namespace TARA.UnitTests.Routing;

public class ClusterValidationTests
{
    [Fact]
    public void Rejects_duplicate_destination_ids()
    {
        var request = new CreateClusterRequest(
            "cluster-a",
            "RoundRobin",
            [
                new DestinationDto("d1", "http://127.0.0.1:8080/", 100, true),
                new DestinationDto("d1", "http://127.0.0.1:8081/", 100, true),
            ]);

        var errors = ClusterValidation.ValidateCreate(request);
        Assert.Contains(errors, e => e.Contains("Duplicate", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Rejects_destination_with_userinfo()
    {
        var request = new CreateClusterRequest(
            "cluster-a",
            "RoundRobin",
            [new DestinationDto("d1", "http://user:pass@127.0.0.1:8080/", 100, true)]);

        var errors = ClusterValidation.ValidateCreate(request);
        Assert.NotEmpty(errors);
    }
}