namespace TARA.Poc.IntegrationTests;

/// <summary>
/// YARP forwarding is validated by <c>scripts/Run-P0Smoke.ps1</c> (live Kestrel).
/// In-memory TestServer cannot exercise outbound YARP HTTP reliably.
/// </summary>
public class YarpProxyRoutingTests
{
    [Fact(Skip = "Live Kestrel smoke — run scripts/Run-P0Smoke.ps1 (TC-P0-02).")]
    public void Placeholder_LiveSmokeInScript() => Assert.True(true);
}