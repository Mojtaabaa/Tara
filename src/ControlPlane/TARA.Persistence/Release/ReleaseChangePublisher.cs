using Microsoft.Extensions.Configuration;
using TARA.Contracts.Snapshots;
using TARA.Persistence.Operations;
using TARA.Persistence.Snapshots;

namespace TARA.Persistence.Release;

/// <summary>Applies release/drain intelligence changes to the active proxy snapshot.</summary>
public sealed class ReleaseChangePublisher(
    SnapshotPublishService publish,
    MaintenanceService maintenance,
    IConfiguration configuration)
{
    public Task<PublishedSnapshot?> RepublishIfEnabledAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default) =>
        RepublishCoreAsync(environmentId, bypassMaintenance: false, cancellationToken);

    public Task<PublishedSnapshot?> RepublishForRemedialAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default) =>
        RepublishCoreAsync(environmentId, bypassMaintenance: true, cancellationToken);

    private async Task<PublishedSnapshot?> RepublishCoreAsync(
        Guid environmentId,
        bool bypassMaintenance,
        CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("Tara:Release:AutoRepublish", true))
        {
            return null;
        }

        if (!bypassMaintenance && await maintenance.IsInMaintenanceAsync(environmentId, cancellationToken))
        {
            return null;
        }

        return await publish.PublishDevelopmentSnapshotAsync(environmentId, cancellationToken);
    }
}