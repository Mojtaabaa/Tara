# Final Architecture Review - TARA Link RC

> Scope: L0-L4 baseline + RC hardening changes on `feature/tara-link-release-candidate` (`C:\Projects\Tara-link-rc`, base `12e4981`).

## 1. Architecture Compliance

| Principle / ADR | Assessment | Evidence / Notes |
| --- | --- | --- |
| Control Plane / Data Plane separation | Compliant | Management API controllers/services/workers in Control Plane; Proxy Host + LinkResolver + Node Agent consume immutable snapshots; no redirect hot-path call added by L4/RC |
| No SQL/Redis/RabbitMQ/LLM in ordinary redirect hot path | Compliant | Redirect still resolution of in-memory snapshot; L4 policy/outbox/webhook/quota logic in Management API; RC coordination uses SQL only in management/worker paths |
| Fail closed 503 when no eligible destination | Preserved | L3 resolver behavior unchanged; tests pass |
| Snapshot immutability/LKG/rollback | Preserved | Compiler additive; L4 excludes service-disabled links; no side channel; HA lab re-run pending/recorded in HA report |
| Existing Identity/RBAC/Audit/Activity | Preserved | API consumers reuse permission catalog/policies/tenant scope; no parallel identity or permission store |
| Existing Outbox/Event architecture | Extended, not replaced | `LinkEventPublisher` writes existing `LinkOutbox`; new claims on Outbox record; fan-out to webhooks/notifications; real RabbitMQ still Pending |
| No parallel Frontend/Theme | Compliant | L4 pages added under existing TARA Console Vue/Vuetify/Materialize layout; EN/FA RTL/LTR, dark/light preserved |
| Additive schema/API | Compliant | New L4 tables + additive columns; RC migration `20261228112531_RC_DistributedCoordination` adds claim/lease columns/table/indexes; no destructive migration |
| Default-off feature flags | Compliant | Production config templates/flags default off; dev/E2E temp config only |

## 2. RC Architectural Changes

1. **Distributed coordination layer** (`TARA.Persistence/Links/LinkDistributedCoordination.cs`):
   - `LinkSqlCoordination.ExecuteWithAppLockAsync`: SQL Server `sp_getapplock` inside transaction for cross-process quota serialization; process-local semaphore fallback only for non-SQL test providers (documented non-production substitute).
   - `LinkWorkClaim`: atomic row claims (`ClaimedBy`, `ClaimToken`, `ClaimedUntilUtc`) with EF concurrency-token fencing (`ClaimToken`) and lease renewal; InMemory fallback guarded by local lock for tests.
   - `LinkWorkerLeaseService`: `WorkerLeases` table lease/exclusive ownership/renew/release for resource-level workers (lifecycle automation per environment, destination health probes, analytics rollup/retention).
2. **Workers updated**:
   - Outbox dispatcher claims each outbox row; fan-out failure now retries instead of marking sent.
   - Webhook delivery worker claims batches per row, skips claimed rows, verifies subscription, discards stale result on concurrency fencing; test webhook delivery holds its own lease so background workers cannot double-deliver.
   - Notification worker claims per row with fencing; test double remains `Simulated`.
   - Scheduled report worker claims per report with independent-connection lease heartbeat renewal.
   - Bulk import/export job worker claims per job with fencing and clears claims on success/failure/cancel.
   - Lifecycle automation worker holds per-environment lease; admin API uses same lease; tenant-scoped caller forbidden.
   - Destination probe, analytics rollup/retention workers use lease table.
   - Analytics publisher/consumer (RabbitMQ pipeline) remain broker-driven per-process consumers when enabled (Pending real broker lab).
3. **Hard quota transactions**: link create, domain create, webhook create, monthly quotas, API consumer auth/usage, and conversion recording use SQL app locks/transactions for cross-process serialization where relational; multi-node lab passed.
4. **Secret key ring**: `LinkSecretProtector` v2 format carries key id; previous key ring config supports rotation/restart-safe decryption; legacy L4 values fallback. Real secret-manager integration/rotation drill Pending.
5. **RASA outbound hardening**: configurable adapter uses shared SSRF IP policy, DNS resolution, pinned connection, no redirects, bounded response read.

## 3. Dependencies / Coupling Check

- No new packages added; no new external services. SDKs use existing package refs/local Node built-ins.
- Dependency direction preserved (Shared/Common -> Persistence/Application -> Management API; Data Plane independent of Persistence at runtime except existing snapshot contracts).
- L4 services depend on existing tenant/outbox/analytics/notification abstractions; no circular dependency introduced (`LinkWebhookService` already depends on policy service; `LinkScheduledReportService` now takes `IConfiguration` for worker lease config).
- Test project references SDK project only for SDK tests.

## 4. Remaining Architecture Limitations (Pending)

- Global distributed rate limiter using Redis is not implemented; global API rate limit remains per-node in-memory; API consumer per-minute quota is DB-serialized. Redis failure/failover/horizontal rate limiting requires staging lab/ADR.
- Workers are still hosted only in Management API process; multi-node execution tested on two local processes/SQL LocalDB, not real Staging multi-host HA.
- Scheduled report/automation/bulk job processing is sequential within each worker instance; durability relies on leases/claims.
- Report run content stored in DB; cleanup/streaming/object storage Pending.
- Real RASA/RabbitMQ/service-bus integrations and external webhook egress/TLS Pending.
