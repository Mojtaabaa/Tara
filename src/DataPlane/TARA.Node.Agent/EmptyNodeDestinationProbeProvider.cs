using TARA.Contracts.Nodes;

namespace TARA.Node.Agent;

internal sealed class EmptyNodeDestinationProbeProvider : INodeDestinationProbeProvider
{
    public IReadOnlyList<DestinationProbeReportDto> GetDestinationReports() => [];
}