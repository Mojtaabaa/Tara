# Final Database and Migration Review - TARA Link RC

> Standard target: SQL Server 2022 Enterprise. Local validation used LocalDB + EF Core 10 migrations + tests; no Production database was touched.

## 1. Schema Review

- L1-L4 migrations chain verified by running full EF migration from scratch on SQL Server LocalDB in tests/fixtures:
  - L1 `P10_LinkManagement` (+ early schemas) -> L2/L3 migrations -> L4 `20261228062624_L4_Enterprise` -> RC `20261228112531_RC_DistributedCoordination`.
- `dotnet ef migrations has-pending-model-changes` result: **No changes since last migration** (after RC migration build).
- Keys/FKs/indexes: existing L1-L3 primary/FK/indexes preserved. L4 tables use `Guid` PKs, environment/tenant indexes, audit/rowversion where mutable (`Policies`, `Applications`, `Consumers`, `WebhookSubscriptions`, `Campaigns`, `NotificationRules`, `ScheduledReports`).
- RC migration adds:
  - `ClaimedBy` (nvarchar(128), nullable), `ClaimToken` (uniqueidentifier, nullable concurrency token), `ClaimedUntilUtc` (datetime2, nullable) to `links.WebhookDeliveries`, `links.Notifications`, `links.ScheduledReports`, `links.Jobs` and `integrations.Outbox`.
  - `links.WorkerLeases` table (`Id` PK, worker/resource unique index, owner/token/acquired/renewed/expires, expires index).
  - `IX_Outbox_SentUtc_NextAttemptUtc`; converts `IX_WebhookDeliveries_SubscriptionId_EventId` to a filtered unique index `[ReplayOfDeliveryId] IS NULL` to enforce fan-out idempotency.
- No destructive column/table drops. No data deletion in migration. Changing the delivery index to unique can fail during upgrade if pre-existing duplicate non-replay rows exist; L4 was not deployed to Production, and fresh/local upgrade validation passed. Pre-upgrade duplicate check SQL should be run before applying to a DB with live L4 data (`SELECT SubscriptionId, EventId, COUNT(*) FROM links.WebhookDeliveries WHERE ReplayOfDeliveryId IS NULL GROUP BY SubscriptionId, EventId HAVING COUNT(*) > 1`).

## 2. Migration Compatibility Paths

| Path | Local Validation | Status / Notes |
| --- | --- | --- |
| Fresh installation | Full migration chain from empty LocalDB database executed in RC SQL fixture/tests and lab | Locally validated on LocalDB |
| Existing TARA DB without Link module | Additive Link migrations; no FK drop/rename; not separately rehearsed on pre-Link seed DB | Pending/covered by migration script review; staging SQL Server 2022 validation Pending (LINK-OPS-002) |
| Upgrade from MVP (L1) / L2 / L3 | Linear additive migration chain exists; existing L1-L3 schema retained; L2/L3/L4 migration runs in tests on fresh DB; not executed against actual MVP/L2/L3 snapshots | Pending staging-style upgrade rehearsal; local chain compiles/applies on fresh DB |
| Upgrade from L4 to Final RC | RC migration applied on top of L4 schema in fresh LocalDB migration chain; new columns/tables/indexes applied | Locally validated fresh chain; duplicate-delivery precheck documented |
| Production | Not executed | Prohibited; no Production access |

## 3. SQL Script and Deployment

- Generated idempotent SQL script in RC package: `scripts/tara-link-migrations-idempotent.sql` (from EF `migrations script --idempotent`).
- Recommended deployment: full DB backup -> pre-upgrade duplicate check -> apply script in maintenance window -> verify `__EFMigrationsHistory`, pending model check, smoke endpoints. Rollback = restore backup or keep additive schema and disable flags (no destructive down migration required for flag rollback).
- Transaction behavior: EF migration execution inside transaction where supported; app lock/claim operations use explicit transactions or conditional updates.

## 4. Data Integrity, Concurrency, Retention

- Quota counters have unique `(EnvironmentId, TenantId, CounterType, PeriodStartUtc)` index; quota mutations wrapped in SQL app lock/transaction for relational providers.
- Worker claims use `ClaimToken` concurrency token so stale workers cannot overwrite after lease expiry/reclaim.
- `WorkerLeases` unique `(WorkerName, ResourceKey)` prevents duplicate lease rows; app-lock serialized acquisition.
- Analytics storage growth/retention remains existing L2 retention worker; L4 report/notification/webhook/delivery tables do not yet have automated cleanup/retention beyond manual/ops procedures -> documented Pending operational follow-up.
- SQL Server 2022 actual server, backup/restore drill, isolation/deadlock under production load remain Pending (`LINK-OPS-002`, `LINK-OPS-006`, etc.).
- No raw secrets in DB: API consumer key hash only; webhook secret encrypted (`v2|keyId|...` AES-GCM); logs/exports redacted.
- Query efficiency: L4 list endpoints paginated/clamped; added indexes for claim queries/outbox sent+attempt; tenant filtering added to dashboard/usage aggregates; no N+1 regression introduced in RC fixes.

## 5. Findings / Follow-ups

1. Filtered unique delivery index upgrade precheck (above) — documented release note.
2. Conversion `ExternalConversionId`/`IdempotencyKey` uniqueness relies on SQL app-lock serialization + query checks; optional filtered unique DB constraints deferred to avoid failing existing data and because SQL Server filtered unique semantics need explicit validation.
3. Report run content bytes stored in DB; large report/object storage/cleanup Pending.
4. Real SQL Server 2022 migration/backup/restore/DR remains Pending operational evidence.
