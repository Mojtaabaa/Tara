using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Operations;

namespace TARA.Persistence.Operations;

public sealed class GitOpsSnapshotExporter(TaraDbContext db)
{
    public async Task<GitOpsSnapshotExportDto> ExportActiveAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        var state = await db.EnvironmentStates.AsNoTracking()
            .FirstOrDefaultAsync(s => s.EnvironmentId == environmentId, cancellationToken)
            ?? throw new KeyNotFoundException($"Environment '{environmentId}' has no active configuration.");

        var version = await db.ConfigurationVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.EnvironmentId == environmentId && v.VersionNumber == state.ActiveVersionNumber,
                cancellationToken)
            ?? throw new KeyNotFoundException("Active configuration version payload was not found.");

        var payload = JsonSerializer.Deserialize<object>(version.PayloadJson)
            ?? new { };
        return new GitOpsSnapshotExportDto(
            state.ActiveVersionNumber,
            state.ActiveSha256,
            version.CreatedUtc,
            payload);
    }
}