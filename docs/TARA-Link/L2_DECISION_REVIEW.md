# L2 Decision Review — Approved Planning Basis (No L2 Code)

> Date: 2026-12-27  
> Status: **Proposed decisions for L2 preparation accepted as the planning basis** by the MVP Development Acceptance review. Implementation remains gated by approval of the MVP Git Checkpoint, explicit approval to start L2, and a separate L2 branch. **No L2 code, package, schema, or migration was added.**

## 1. D-01 — Redis and Atomic Usage Enforcement

### Decision Basis

- Redis **may** be used in L2 for caching, rate limiting, and distributed controls behind explicit feature flags and configuration.
- For **Single-Use** and **Limited-Use** links with strict hard limits, **SQL Server is the final/authoritative source of truth** for usage consumption.
- Consumption of a link must be **atomic**. A consume operation must have a single deterministic winner across nodes/processes; a single-use link must never be usable twice.
- If a safe, certain decision about consumption of a sensitive link cannot be made (for example database/Redis uncertainty, timeout, failed atomic operation, split-brain ambiguity), behavior must be **fail-closed**: no redirect; return the approved 410/429/503 policy response and record an auditable outcome.
- **Redis failover or loss of cached/counter data must never cause a consumed link to become reusable.** Redis is not allowed to be the sole authority for strict single/limited-use consumption.
- The **normal redirect path remains free of mandatory SQL Server or Redis calls** (L1 guarantee). Only links with sensitive L2 usage policies (single/limited use, quotas, password/access verification as approved) may require synchronous SQL verification; normal links continue serving from immutable in-memory snapshot/LKG.
- Proposed implementation approach (subject to ADR-LINK-05 and benchmark):
  - SQL atomic conditional consume (`UPDATE ... WHERE Consumed < MaxUses`/row-version transaction or equivalent) with idempotency token per consume and unique constraint; affected-row count determines redirect/fail-closed.
  - If Redis is used as an accelerator for soft counters/cache, it is non-authoritative for strict limits; reconciliation with SQL and metrics; no decrement/eviction that revives consumed uses.
  - If synchronous SQL consume cannot meet approved SLOs, a durable SQL-backed reservation/lease design with fencing/epochs must be designed and approved before implementation; Redis-only `INCR` is not accepted for strict single-use.
- Required tests: concurrent consume across two nodes (exactly one success), retry/idempotency ambiguity, crash after commit before redirect (at-most-once), Redis loss/failover (no reuse), SQL failover/retry, publish/rollback interaction, fail-closed on uncertainty.

### Status

**Accepted as L2 planning basis (proposal).** Requires ADR-LINK-05, SLO/latency design, and security approval before implementation.

## 2. D-04 — QR Code and Excel Libraries

- Candidates to review and select in L2 (not yet added):
  - **QRCoder** for QR generation (PNG/SVG and customization).
  - **ZXing.Net** for QR decode verification; if no runtime need, use **tests only**.
  - **ClosedXML** for Excel import/export.
- Before adding any package: **License Review, Security Review, Dependency Review (including transitive dependencies), Version Compatibility, .NET 10 Compatibility, Maintenance Status**, vulnerability scan, pinned version in `Directory.Packages.props`, lock-file update, and reproducible build.
- QR generation feature flag default off; enforce size/ECC/logo upload limits; no remote logo fetch (SSRF prevention); decode tests validate generated QR payloads.
- Excel import/export must mitigate formula injection, zip bombs, oversized files/rows, path traversal in archive names, and memory limits; CSV fallback remains available if a package is rejected.
- No package is added during MVP acceptance or this preparation phase.

### Status

**Accepted planning basis; package selection/version approval required before L2 code adds packages.**

## 3. D-05 — Password Storage and Password-Protected Links

- Store only a password hash in **SQL Server**; raw passwords are never stored, logged, returned, placed in snapshots, or sent to analytics.
- Password hash must never enter the L2 immutable snapshot/LKG (`links.json` may contain only a non-secret policy indicator such as `hasPassword`; verification/authorization enforced server-side per approved architecture).
- Use the existing secure .NET/hash infrastructure (e.g., ASP.NET Core `PasswordHasher<T>`/PBKDF2-HMAC-SHA256 with per-password random salt and versioned parameters); Argon2id would require explicit package/security approval.
- Password verification endpoint must have **rate limiting**, brute-force protection, audit/redaction, CSRF/antiforgery for browser flow, and no password in URL query/logs. Verification comparisons must use the secure hash comparison implementation.
- Redis is **not** the permanent sole store of password hashes. If a short-lived verification grant/token is cached in Redis, it must be opaque, signed/HMAC-bound to link/environment, short TTL, revocable; **SQL remains source of truth**, with defined **revocation and cache invalidation** on password change, link disable/delete/purge, or policy change.
- Required tests: raw password absence in DB/log/snapshot/analytics, salt uniqueness, verification rate limit/brute-force, revocation/invalidation, Redis loss/failover, cross-tenant isolation, HEAD/prefetch does not consume/verify.

### Status

**Accepted planning basis; implementation requires ADR/D-05 design confirmation and security review.**

## 4. D-06 — Analytics Transport

- Use the existing **RabbitMQ, Outbox, and Event Management** infrastructure (do not build an unrelated transport).
- Requirements: asynchronous processing, batch processing, idempotency, deduplication (e.g., unique `EventId` in SQL), bounded buffers, backpressure, retry/backoff, dead-letter handling where needed, and monitoring/alerting.
- Analytics failure (broker down, queue full, consumer failure, DLQ growth) **must not stop normal redirects**. Redirect remains non-blocking; proxy buffer/Drop policy and metrics apply as approved.
- Publisher confirms/persistent/quorum topology and consumer prefetch bounds per broker capabilities; HTTP ingestion remains supported as fallback/rollback path under feature flag until RabbitMQ path is proven.
- No secret in queue payload/log/DLQ; TLS/auth to broker; tenant/environment scope validated by consumer.
- Required tests: broker outage while redirects continue, retry/requeue, duplicate delivery dedup, DLQ inspection/replay, bounded buffer high load, consumer restart, idempotent reconciliation.

### Status

**Accepted planning basis; implementation requires broker topology/access approval and L2 scope.**

## 5. D-10 — Analytics Retention

- Proposed default policy (configurable per environment/tenant, aligned with organization privacy policy):
  - **Raw Click Events: 90 days**
  - **Aggregated Statistics: 24 months**
- Configurable values must be validated and documented; changing retention must not silently break reporting/rollups.
- Design required: cleanup job (bounded batches to avoid lock escalation/timeouts), index strategy supporting time-range and tenant/link queries without over-indexing, rollup strategy (hourly/daily aggregation before raw purge), and database growth management/monitoring/capacity estimates.
- SQL Server remains the durable analytics store (once moved beyond in-memory L1 pattern); privacy: visitor identifiers remain hashed/rotated without raw IP storage; retention/purge must honor environment/tenant scope and audit.
- Required tests: cleanup boundary (older than retention deleted, newer preserved), idempotent/restartable cleanup, rollup correctness vs raw sample, index/query plans, DB growth at target load, tenant isolation, configurable values and invalid values.

### Status

**Accepted planning basis with default 90 days raw / 24 months aggregated; requires Data Owner/privacy approval and L2 design.**

## 6. Supplementary — Monotonic Publish Sequence for Rollback Observability (Proposed)

L1 `ConfigurationVersion.VersionNumber` is reused when an authorized rollback reactivates an older version. Authorization, audit, node-only active fetch and LKG checksum provide control, but monitoring cannot distinguish an authorized rollback to v1 from stale/replayed v1 by number alone. Proposal for an ADR in L2: add a monotonic `PublishSequence`/activation epoch incremented on every publish and rollback, independent of content version; include in node snapshot/ETag/monitoring. No schema/versioning change is made until ADR approved.

## 7. Decision Summary

| Decision | Accepted Planning Basis | Gate Before Code |
| --- | --- | --- |
| D-01 | Redis allowed for cache/rate limiting/distributed controls; SQL authoritative atomic strict usage; fail-closed; Redis failover never re-enables consumed link; normal redirect no mandatory SQL/Redis | ADR-LINK-05 + SLO/security approval |
| D-04 | Review/select QRCoder, ZXing.Net (test-only if no runtime need), ClosedXML with license/security/dependency/.NET10/maintenance review | Package/version approval + scans |
| D-05 | Password hash in SQL Server only; no raw/log/snapshot/analytics; rate-limited verification; secure hashing; Redis not sole permanent store; revocation/cache invalidation | Security/ADR approval |
| D-06 | Existing RabbitMQ/Outbox/Event Management; async/batch/idempotent/dedup/bounded/backpressure/retry/DLQ/monitoring; analytics outage never stops redirect | Broker/topology/secret approval |
| D-10 | Default raw 90 days, aggregated 24 months, configurable; cleanup/index/rollup/DB growth design; privacy aligned | Data Owner/privacy approval |
| PublishSequence | Proposed monotonic activation identifier for rollback observability | ADR; not implemented in MVP |

## Implementation Status Update (2026-12-28)

- L2 implementation completed on `feature/tara-link-l2` after MVP checkpoint `09d8c0b`.
- Final ADRs: updated ADR-LINK-05/06/10 and added ADR-LINK-13; package gate review in `L2_PACKAGE_REVIEW.md`.
- See `PHASE_L2_REPORT.md` for implemented work items, actual test results, pending staging evidence and rollback.
- No L3/L4 implementation; Production remains Not Approved/Pending.