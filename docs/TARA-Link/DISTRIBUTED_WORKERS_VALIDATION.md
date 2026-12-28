# Distributed Workers Validation - TARA Link RC

> Scope: multi-node worker safety for TARA Link Control Plane jobs/workers on `feature/tara-link-release-candidate`.
> **Local two-process lab** = two independent `dotnet TARA.Management.API.dll` processes sharing one SQL Server LocalDB database, plus SQL-backed unit tests. This is **not** real Staging multi-host validation (`LINK-OPS-007` remains Pending).

## 1. Design Implemented (RC-02)

- **Row claim columns** (`ClaimedBy`, `ClaimToken`, `ClaimedUntilUtc`) on `Outbox`, `WebhookDeliveries`, `Notifications`, `ScheduledReports`, `Jobs`; `ClaimToken` is an EF concurrency token for stale-worker fencing.
- **Atomic claim** via conditional SQL UPDATE (`LinkWorkClaim`) in SQL Server; InMemory provider fallback uses process-local lock only for tests.
- **Lease renewal** via independent SQL connection (`RenewClaimIsolatedAsync`) for scheduled reports heartbeat; row claims for deliveries/notifications/outbox/jobs use bounded leases (configurable `WorkerLeaseSeconds`), expired claims can be reclaimed.
- **Lease table** `links.WorkerLeases` (`LinkWorkerLeaseService`) with unique `(WorkerName, ResourceKey)` and `sp_getapplock`-serialized acquire/renew/release for environment/global resources:
  - `lifecycle-automation` per environment (hosted worker + admin API share the lease; tenant-scoped callers forbidden)
  - `destination-health-probe` per destination
  - `link-analytics-rollup` / `link-analytics-retention` global cycles
- **Fencing**: stale worker whose lease expired and row was reclaimed fails `SaveChanges` with `DbUpdateConcurrencyException`; its result is discarded. External side effects can still occur twice on crash (at-least-once), documented and never claimed as exactly-once.
- **Outbox fan-out**: claim per outbox row; if webhook/notification fan-out fails, item is not marked sent and retries; broker dedupe/short cooldown remains local stub awareness.
- **Webhook test send**: creates row with own short lease to prevent background worker double-delivery.
- **Bulk jobs**: `ProcessNextAsync`/`ProcessJobAsync` claim job row; completion/failure/cancel clears claim; stale completion fenced; lease 900s (recovery bounded).
- **Retention/rollup/probe**: leases added; analytics RabbitMQ publish/consume remains broker competing-consumer model when enabled (real RabbitMQ Pending).

## 2. Actual Local Evidence

### 2.1 SQL-backed unit tests (`LinkRcCoordinationTests`, LocalDB; final run 8/8 passed)
- `Row_claim_is_exclusive_lease_expiry_allows_reclaim_renewal_extends_and_stale_worker_cannot_overwrite`: two DbContexts; exclusive claim; renewal extends; backdated expiry allows second claim; old worker SaveChanges throws `DbUpdateConcurrencyException`; winner state preserved.
- `Worker_lease_table_is_exclusive_across_owners_expires_and_renews`: distinct owners; second acquire rejected; renew works; expiry allows new owner; stale renew/release no-op.
- `Secret_protector_key_ring_rotation_is_restart_safe_and_decrypts_legacy_values` (secret persistence across restart/key change).
- Plus hard quota cross-host tests (see `DISTRIBUTED_QUOTAS_VALIDATION.md`) and RASA SSRF test.

### 2.2 Two-process lab (`scripts/Run-TaraLinkRcLab.ps1` / `rc-link-lab-driver.mjs`; actual result 9/9 PASS)
Environment: two independent Management API processes (`127.0.0.1:5291`, `:5292`) sharing SQL Server LocalDB DB; real local HTTP webhook receiver on loopback; L4 webhook/notification/outbox workers enabled at 1s interval; leases 10s. Evidence file (ignored artifacts): `artifacts/TARA-Link-RC-Lab/rc-lab-result.json`.

| Check | Result | Detail |
| --- | --- | --- |
| Concurrent hard link quota across 2 processes | PASS | statuses `[409,409,409,409,409,409,201,409,409,409]`, total=1 |
| Concurrent max webhooks quota across 2 processes | PASS | statuses `[409,409,409,409,201,409]`, hooks=1 |
| Concurrent hard custom-domain quota across 2 processes | PASS | statuses `[409,409,409,409,201,409]`, domains=1 |
| Concurrent API consumer per-minute quota across 2 processes | PASS | statuses `[200,429]` |
| Multi-process outbox->webhook delivery processed once per event | PASS | deliveries=5 success=5 received=5 uniqueEvents=5 |
| Multi-process notifications simulated/test-double only and once per event | PASS | notifications=5 all `Simulated`/`rasa-testdouble` |
| Management API process stopped (down scenario) | PASS | taskkill/F exit detected |
| Single remaining process processed new events without duplicates | PASS | deliveries=8, received=8 |
| Restarted worker process processed event exactly once | PASS | deliveries=9, received=9 |

Lab is a controlled local test of two processes, not multi-host HA; it proves SQL claim/fencing/lease behavior under contention and process stop/restart for outbox/webhook/notification paths.

## 3. Scenario Coverage Matrix (14 Required Scenarios)

| # | Scenario | Evidence | Status |
| --- | --- | --- | --- |
| 1 | Concurrent Job Claim | SQL claim test + two-process lab concurrent claims (outbox/webhook/notifications) + quota tests | Locally Validated |
| 2 | Worker Crash | Unit lease expiry reclaim + lab API1 terminated (taskkill /F) while API2 processed/continued; restarted API1 recovered | Locally Validated (local lab; real staging crash/soak Pending) |
| 3 | Worker Restart | Lab restarted API1 and processed next event once; key-ring restart-safe secret test | Locally Validated |
| 4 | Lease Expiration | SQL backdated expiry test; WorkerLeases expiry test; claim predicates include expired claims | Locally Validated |
| 5 | Lease Renewal | `RenewClaimIsolatedAsync` test; WorkerLeases `RenewAsync`; scheduled report heartbeat implementation (code) | Locally Validated (helper/lease); long report heartbeat runtime Pending |
| 6 | Stale Worker Completion | Concurrency-token fencing test throws `DbUpdateConcurrencyException`, winner preserved | Locally Validated |
| 7 | Duplicate Message | Lab unique event ids/deliveries/notifications; filtered unique delivery index; at-least-once documented, no exactly-once claim | Locally Validated (no duplicate under tested contention; network/crash duplicate semantics documented) |
| 8 | Retry Recovery | Existing L4 webhook retry/DLQ tests + fan-out failure retry code; lab receiver 200 path only | Automatically Tested; failure lab pending |
| 9 | Database Unavailability | Worker loops catch/log and retry; no direct DB outage lab performed in RC | Pending (not executed; operational staging/chaos) |
| 10 | RabbitMQ Unavailability | Local RabbitMQ not running/disabled; broker stub used; real broker failure/recovery | Pending/Blocked by environment |
| 11 | Clock Skew | Workers use UTC `DateTime.UtcNow`; SQL applock/claims on same DB; no multi-host clock-skew lab | Pending (operational staging; documented risk) |
| 12 | Graceful Shutdown | `BackgroundService` cancellation tokens propagated; claim release/cancellation paths reviewed; lab used forced termination rather than graceful host stop | Code reviewed/partial; graceful controlled shutdown lab Pending |
| 13 | Unexpected Process Termination | Lab taskkill/F of API1 and later restart; remaining API processed; claim/lease expiry design | Locally Validated |
| 14 | Multi-Node Execution | Two independent processes lab 9/9 checks | Locally Validated (local two-process; real multi-host HA Pending `LINK-OPS-007`) |

## 4. Worker Inventory Status

| Worker | Coordination in RC | Status |
| --- | --- | --- |
| Outbox Dispatcher | Per-row SQL claim + token fencing; fan-out failure retry | Implemented/Lab validated |
| Event Consumer (webhook/notification enqueue) | Triggered within claimed outbox dispatch; idempotent dedupe | Implemented/Lab validated |
| Analytics Dispatcher/Publisher/RabbitMQ Consumer | Broker competing-consumer when RabbitMQ enabled; local stub/disabled | Pending real RabbitMQ |
| Analytics Rollup Worker | Global `WorkerLeases` lease around cycle | Implemented (lease) |
| Analytics Retention Worker | Global lease around retention cycle | Implemented (lease) |
| Webhook Delivery Worker | Per-row claim + fencing; retry/circuit/DLQ existing | Implemented/Lab validated |
| Webhook Retry Worker | Same worker processes Retrying rows + manual replay audited | Implemented/Lab/API tests |
| Notification Worker | Per-row claim + fencing; test double `Simulated` | Implemented/Lab validated |
| Scheduled Report Worker | Per-report claim + heartbeat renewal | Implemented/API tests; long heartbeat runtime not load-tested |
| Link Lifecycle Worker | Per-env lease; admin API shares lease; tenant forbidden | Implemented/API tests |
| Campaign Scheduler | No clock scheduler exists (API-driven status transitions) | Not Applicable (no worker) |
| Import/Export Worker | Per-job claim + fencing; stale completion discarded | Implemented/API tests; multi-process lab pending for jobs specifically |
| Destination Health Probe Worker | Per-destination lease | Implemented/L3 tests pass |
| Cleanup Worker | No automatic L4 cleanup worker exists (report/delivery retention Pending ops) | Not Applicable / Pending ops |

## 5. Pending Operational Validation

Real Staging multi-host SQL Server 2022/RabbitMQ/Redis environment, broker unavailability/retry/dead-letter, DB outage/chaos, clock skew across hosts, graceful shutdown under load, long-running report/job lease heartbeat under load, 24h soak. These remain Pending/Blocked operational items and are not claimed complete from the local two-process lab.
