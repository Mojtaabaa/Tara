using Microsoft.Extensions.Configuration;
using TARA.Contracts.Snapshots;
using TARA.Persistence.Snapshots;

namespace TARA.Persistence.Release;

/// <summary>Applies release/drain intelligence changes to the active proxy snapshot.</summary>
public sealed class ReleaseChangePublisher(
    SnapshotPublishService publish,
    IConfiguration configuration)
{
    public async Task<PublishedSnapshot?> RepublishIfEnabledAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default)
    {
        if (!configuration.GetValue("Tara:Release:AutoRepublish", true))
        {
            return null;
        }

        return await publish.PublishDevelopmentSnapshotAsync(environmentId, cancellationToken);
    }
}