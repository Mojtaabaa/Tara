using TARA.Contracts.Nodes;

namespace TARA.Health.ProbeReporting;

public sealed class TaraYarpNodeDestinationProbeProvider(TaraYarpDestinationHealthCollector collector)
    : INodeDestinationProbeProvider
{
    public IReadOnlyList<DestinationProbeReportDto> GetDestinationReports() => collector.Collect();
}