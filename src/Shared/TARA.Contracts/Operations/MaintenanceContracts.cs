namespace TARA.Contracts.Operations;

public sealed record MaintenanceWindowDto(
    Guid Id,
    Guid EnvironmentId,
    DateTime StartsUtc,
    DateTime EndsUtc,
    string Reason,
    string CreatedBy);

public sealed record ScheduleMaintenanceWindowRequest(
    DateTime StartsUtc,
    DateTime EndsUtc,
    string Reason);

public sealed record MaintenanceStatusDto(
    bool InMaintenance,
    MaintenanceWindowDto? ActiveWindow);

public sealed record GitOpsSnapshotExportDto(
    int Version,
    string Sha256,
    DateTime? PublishedUtc,
    object Payload);