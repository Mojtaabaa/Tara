using System.Text.Json.Nodes;
using TARA.Contracts.Routing;

namespace TARA.Contracts.Configuration;

public sealed record EnvironmentConfigurationExport(
    int SchemaVersion,
    JsonObject Routes,
    IReadOnlyList<ClusterDto> Clusters);

public sealed record ConfigurationImportRequest(
    int SchemaVersion,
    IReadOnlyList<CreateClusterRequest> Clusters,
    bool ReplaceExisting = false,
    JsonObject? Routes = null);