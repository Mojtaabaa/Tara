# ADR-LINK-17: Release Candidate Distributed Coordination, Hard Quotas and Key Ring

- **Status:** Accepted (RC implementation, 2026-12-28)
- **Extends:** `ADR-LINK-15-l4-enterprise-integration-platform.md`, `ADR-LINK-08-api-conventions-feature-flag.md`, `ADR-LINK-05-sensitive-links-redis-fail-closed.md`
- **Context:** L4 review found process-local quota gates/workers and single-key webhook secret encryption; RC required multi-node worker safety, race-safe hard quotas, restart/key-rotation-safe secrets, SSRF-safe RASA adapter and E2E test isolation without architecture replacement/packages.

## Decision

1. **Hard quotas use SQL Server application locks inside transactions** (`LinkSqlCoordination.ExecuteWithAppLockAsync` using `sp_getapplock @LockMode='Exclusive', @LockOwner='Transaction'`) around read-check-mutate for DB-backed hard quotas (links, domains, webhooks, monthly counters, API consumer quota/usage, conversion anti-abuse). InMemory/non-relational fallback uses process-local semaphore **for tests only**, explicitly not a production substitute.
2. **Workers use atomic row claims + fencing** (`ClaimedBy`, `ClaimToken`, `ClaimedUntilUtc`; `ClaimToken` EF concurrency token) on Outbox, WebhookDeliveries, Notifications, ScheduledReports and Jobs; conditional SQL UPDATE claims due rows; lease expiry allows reclaim; stale worker SaveChanges throws concurrency exception and result is discarded. Scheduled reports renew lease via independent SQL connection heartbeat. External deliveries remain at-least-once; no exactly-once claim.
3. **Resource-level leases** (`links.WorkerLeases` + `LinkWorkerLeaseService`) coordinate lifecycle automation per environment, destination health probes per destination, analytics rollup/retention global cycles; admin automation API shares lifecycle lease; tenant-scoped callers forbidden for env-wide automation. Campaign clock scheduler does not exist; cleanup worker not applicable/Pending ops.
4. **Webhook secret key ring** keeps `v2|keyId|...` envelope, `SecretEncryptionKeyId`, previous keys ring `id=value;...`, legacy value fallback and `Reencrypt`; configured key shared across nodes/restart; secret manager integration/rotation drill remains Pending ops.
5. **RASA adapter uses shared SSRF policy** (`LinkAddressPolicy`/DNS/pinned connection/no redirects/bounded response) with explicit private allowlist config; default remains test double `Simulated`; real RASA Pending.
6. **Rate limiting boundaries**: global `RequestsPerMinute` remains Per-Node Rate Limit; per-consumer policy quota is DB-serialized; Redis distributed limiter not implemented (requires ADR/staging/failover validation; Redis outage must not stop ordinary redirects, L2 sensitive-link Redis fail-closed unchanged).
7. **Additive migration** `20261228112531_RC_DistributedCoordination` adds claim/lease schema/indexes; filtered unique delivery index upgrade precheck documented; no destructive changes.

## Consequences

- Local SQL LocalDB cross-host tests and two independent Management API processes lab prove quota serialization and claim/fencing behavior; real multi-host Staging SQL Server 2022/RabbitMQ/Redis/HA/load/soak/DR remain Pending (`LINK-OPS-001..011`).
- No hot-path dependency added; no new packages/parallel infrastructure; rollback remains flag disable/additive schema retained.
- Known limitations/owner decisions tracked in `KNOWN_LIMITATIONS.md`, `RELEASE_READINESS_REPORT.md`, `DISTRIBUTED_WORKERS_VALIDATION.md`, `DISTRIBUTED_QUOTAS_VALIDATION.md`.
