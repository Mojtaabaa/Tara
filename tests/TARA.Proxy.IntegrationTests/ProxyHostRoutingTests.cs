namespace TARA.Tests.ProxyIntegration;

/// <summary>
/// YARP forwarding uses real Kestrel sockets. Run <c>scripts/Run-P1RoutingSmoke.ps1</c> (TC-P1-02).
/// </summary>
public class ProxyHostRoutingTests
{
    [Fact(Skip = "Live Kestrel smoke — run scripts/Run-P1RoutingSmoke.ps1 (TC-P1-02).")]
    public void Placeholder_LiveSmokeInScript() => Assert.True(true);
}