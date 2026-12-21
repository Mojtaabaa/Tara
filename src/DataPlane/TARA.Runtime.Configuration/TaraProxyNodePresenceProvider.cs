using TARA.Contracts.Nodes;

namespace TARA.Runtime.Configuration;

public sealed class TaraProxyNodePresenceProvider(TaraGracefulDrainState drainState)
    : INodeRuntimePresenceProvider
{
    public string GetReportedPresenceState() =>
        drainState.IsDraining ? NodePresenceStates.Degraded : NodePresenceStates.Online;
}