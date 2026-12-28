# Scheduled Reporting and Lifecycle Automation Design - TARA Link L4

> Status: Implemented, Automatically Tested, Locally Validated (E2E CSV run/download + automation run). Staging/Production not claimed.

## 1. Scheduled Reports

### Model
`LinkScheduledReports` (`LinkScheduledReportRecord`): `Id`, `EnvironmentId`, optional `TenantId`, `Name`, `Frequency` (`Daily`/`Weekly`/`Monthly`/`Custom`), `TimeZone` (IANA id, defaults `UTC`, validated via `TimeZoneInfo`), `Scope` (`Environment`/`Tenant`/`Campaign`), `ScopeEntityId` (required for Campaign), `Format` (`Csv`/`Xlsx`), `Channel` (`Rasa`/`DownloadOnly`), `RecipientRefsJson` (1-20 non-whitespace refs), `Enabled`, `Paused`, `NextRunUtc`, `LastRunUtc`, `LastStatus`, `LastError`, audit fields + ETag.
`LinkScheduledReportRuns` (`LinkScheduledReportRunRecord`): run status (`Succeeded`/`Failed`), row count, content type, file name, stored `Content` bytes and `ContentBytes` count, error, triggered-by, started/completed UTC, environment/tenant.

### API
Base `/api/v1/environments/{environmentId}/link-scheduled-reports` (feature `ScheduledReportsEnabled` + master):
- `GET` list / `GET /{id}` require `links.analytics.view`.
- `POST` create, `PUT /{id}` update, `POST /{id}/pause`, `POST /{id}/resume`, `POST /{id}/run`, `DELETE /{id}` require `links.analytics.export`; pause/resume/update/delete use `If-Match` (resource ETag).
- `GET /{id}/runs` (view permission, paginated); `GET /{id}/runs/{runId}/download` (export permission, returns file).
- Create validation: name 1-128, frequency allowed, timezone valid, scope allowed, tenant scope needs tenant, campaign scope needs valid campaign in environment/tenant, custom frequency requires future `FirstRunUtc`, format allowed, channel allowed, recipients 1-20; `FirstRunUtc` (if supplied) must be future; default next run computed from frequency/timezone.
- Creation/update/delete publish outbox events (`scheduled_report.created/deleted`).

### Execution and Formats
- `LinkScheduledReportHostedService` polls every `Tara:Link:ScheduledReports:WorkerIntervalSeconds` (default 30, sandbox 5) with batch size config; runs due reports (`Enabled && !Paused && NextRunUtc <= now`), updates next run/failure status.
- Manual `RunAsync` executes immediately and returns `LinkScheduledReportRunDto`.
- Content generation:
  - Non-campaign scopes reuse the existing L2 analytics export service (`LinkAnalyticsExportService.ExportAsync`) with an internal system access context scoped to the report; tenant scope passes report `TenantId`; row count recorded as 1 (export summary) as implemented.
  - Campaign scope uses `LinkCampaignService.BuildReportRowsAsync` with CSV or ClosedXML XLSX (reusing existing XLSX dependency); CSV includes UTF-8 BOM and spreadsheet-cell sanitization; XLSX cells sanitized for formula injection.
- Delivery: `DownloadOnly` requires manual download; `Channel=Rasa` enqueues notification(s) for recipient refs through `LinkNotificationService` (uses configured RASA port/test double and records `Simulated` when test double).
- Storage/retention of run content is database-backed in this phase; run cleanup/retention and object storage are operational follow-ups. Report download enforces `links.analytics.export` even if run exists (view-only users see runs but cannot download).

### UI
`/links/scheduled-reports`: list, create/edit, pause/resume, delete, run now, latest runs summary and download button (only with export permission). View-only users get read-only notice and no create/run/download buttons. Recipients field required for creation.

## 2. Lifecycle Automation

### Service
`LinkAutomationService` (in `LinkEnterpriseDashboardService.cs`) gated by `Tara:Link:Enterprise:AutomationEnabled` (and master); hosted worker `LinkLifecycleAutomationHostedService` runs per environment every `Automation:WorkerIntervalSeconds` (default 300, min 5). Manual API `POST /link-enterprise/automation/run` requires `links.tenants.manage`; result DTO `LinkAutomationRunResultDto` (ExpiredDisabled, ExpiringNotified, Archived, PolicyViolations, Quarantined, InactiveIdentified).

### Rules (config)
- `ExpiringWindowHours` default 72 (1..720): active enabled links with `ValidUntilUtc` in future within window emit `tara.link.expiring` once per link/hour (claimed via `LinkEventInbox` with deterministic MD5 event id + handler `expiring`; dedupe across worker runs).
- Expired enabled links (`ValidUntilUtc <= now`) are disabled (`IsEnabled=false`, UpdatedBy `system:automation`) and emit `tara.link.expired`.
- `ArchiveExpiredAfterDays` default 0 (disabled): when >0, disabled links expired earlier than cutoff get `ArchivedUtc` set and emit `tara.link.archived`. No automatic purge/delete.
- Policy violations: destinations outside allowed/blocked domain lists or redirect status not allowed; detected and counted; if `AutoQuarantineViolations=true` (default false), enabled non-quarantined link is quarantined with reason and event `tara.link.security.quarantined`. Report-only otherwise.
- Inactive links: enabled non-archived links whose `LastAccessedUtc` older than `InactiveDays` default 30 (or never accessed and created before cutoff) are counted; `GET /link-enterprise/inactive-links?days=` lists them (`LinkInactiveLinkDto` up to 500) for review. No automatic disable/delete on inactivity.
- Only links whose effective policy `ServiceEnabled=true` are processed for expiry/notification/archive/violation (effective merge is stricter: AND of environment/tenant enablement and intersection of allow/feature lists, union of blocked domains).

### Limitations / Pending
- Processes links sequentially per environment; multi-node duplicate execution is not prevented beyond inbox claims for expiring notifications and deterministic state changes (idempotent updates but event duplicates possible in multi-replica).
- `LinkEventInbox` claims are local DB rows; no TTL cleanup implemented.
- Campaign scheduled start/end auto transitions are not processed by automation (API-driven only).
- Scheduled report delivery to real RASA, large report memory/streaming, report run retention/cleanup, DR/restore drill and PRTG metrics are Pending operational items.
