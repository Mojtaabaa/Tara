# TARA Link Final Development Review Plan (RC-00)

> Date: 2026-12-28
> Worktree: `C:\Projects\Tara-link-rc`, Branch: `feature/tara-link-release-candidate`, Base commit: `12e4981`
> Mission: Final review, hardening and Release Candidate preparation for TARA Link L0-L4. No L5/product scope added.

## 1. Baseline Verified

- Git repository `C:\Projects\Tara` (main) has pre-existing user modifications; left untouched.
- Existing worktrees verified before creation: `Tara-link-mvp` (`09d8c0b`), `Tara-link-l2` (`e02d490`), `Tara-link-l3` (`99d6677`), `Tara-link-l4` (`12e4981`, clean).
- Commit ancestry verified: `99d6677` (L3) and `17d8d0a` are ancestors of `12e4981`.
- RC branch/worktree created from `12e4981`: `feature/tara-link-release-candidate` at `C:\Projects\Tara-link-rc`.
- All reported L4 results were treated as prior baseline only and re-executed in RC worktree (see `FINAL_BUILD_REPORT.md`, `FINAL_REGRESSION_TEST_REPORT.md`).

## 2. Documentation and Code Discovery

Reviewed `docs/TARA-Link/` (PRD, SRS, SAD, data model, API contract, business rules, threat model, permission matrix, test plan, acceptance criteria, backlog, WBS, roadmap, readiness, operational backlog, phase reports L1-L4, security/test/release docs, ADRs), plus L1-L4 implementation code across `src/ControlPlane`, `src/DataPlane`, `src/Shared`, `src/Sdk`, `src/TARA.Console`, `sdk/tara-link-js`, tests and deployment scripts.

### 2.1 Implemented Capabilities (code-verified)
- L1: domains/verification, links CRUD/lifecycle/bulk, categories/tags, query policy, snapshot/LKG/publish/rollback, resolver/redirect/error pages, analytics ingestion/retention, RBAC/tenant scoping, console UI, OpenAPI contract, SQL/HA lab scripts.
- L2: security policies (password/single-use/limited-use/schedule), moderation/quarantine/release, QR, bulk import/export jobs, advanced analytics/exports, cache/rate-limit configuration, console L2, E2E.
- L3: multi-destination routing, declarative rule engine shared with resolver, simulator, experiments/conversions, health checks/probes, failover/503, trace/history, console L3, E2E.
- L4: enterprise policies/quotas, applications/ownership, API consumers + `X-Tara-Api-Key`, outbox event fan-out, webhooks (HMAC/SSRF/retry/DLQ/replay/test/stats), RASA notification port/test double, campaigns/UTM/conversions, scheduled reports (CSV/XLSX), lifecycle automation, enterprise dashboard, developer docs, .NET 10 and TypeScript SDKs, console L4, E2E.

### 2.2 Gaps / Simulated Integrations / Debt Identified
| Area | Finding | Handling in RC |
| --- | --- | --- |
| Distributed workers | L4 webhook/notification/report/automation/outbox/bulk workers lacked atomic multi-node claiming/leases; bulk job worker could process same job concurrently; lifecycle/probe/rollup/retention had no cross-process lease | Hardened with SQL Server row claims + concurrency-token fencing + lease table; validated by SQL unit tests and two-process lab |
| Distributed quotas | Hard quota checks used process-local `GetGate` and non-transactional counts/counters; API consumer auth used process-local semaphore/counter | Hard DB-backed quotas now use SQL Server `sp_getapplock` in transactions across hosts; validated by two-process lab; Redis distributed rate limiter remains Pending (no Redis environment/ADR approval) |
| Webhook secret key rotation | Single encryption key; key change would break stored secrets | Added key-id format `v2|keyId|...` + previous-key ring config and legacy fallback; rotation/re-encryption helper + test; secret manager/drill Pending |
| RASA HTTP adapter | Configurable adapter lacked shared SSRF validation / DNS pinning / bounded response read | Uses shared `LinkAddressPolicy`, DNS validation, pinned connection, no redirects, bounded response; default remains test double; real RASA contract Pending |
| Tenant isolation | `inactive-links` only filtered environment; dashboard usage/analytics aggregates lacked tenant filtering; automation run could be invoked by tenant-scoped caller with permission | Fixed to scope links/usage/analytics by access; environment-scoped automation forbidden for tenant-scoped callers; tests added/pending run |
| E2E isolation | Combined L1-L4 run failed L3 due non-unique `health-row-Primary` locator across leftover L1/L2 data | Fixed L3 spec with deterministic link-scoped locator; combined full run executed |
| API key prefix | 4-byte prefix (32-bit) collision risk | Increased to 8-byte prefix (`tara_l4_<16hex>`); SHA-256 storage decision reviewed and documented |
| SDK coverage/tests | .NET SDK lacked enable/disable methods; no real API integration test; TS SDK only fake fetch tests | Added enable/disable; .NET SDK integration test against real Management API pipeline; TS SDK local build + real process lab |
| Bulk/conversion idempotency DB constraints | Conversion idempotency relied on queries; fan-out dedupe had no DB unique index | Serialized conversion recording with SQL app lock; unique filtered webhook delivery index added; conversion unique constraints documented as follow-up |
| Build warnings | 24 warnings in baseline; need audit/classify | Audit documented in `FINAL_BUILD_REPORT.md`; in-scope warnings fixed where safe |
| Performance | 2000 RPS collapse unresolved in baseline | Investigated/measured with existing local load harness; local numbers not Production capacity; 2000/5000 RPS gap documented and owner decision required |

### 2.3 External Integration Status
- RASA: designed port + adapter + test double (`Simulated`); no real endpoint/contract/credentials -> real validation Pending.
- RabbitMQ: abstraction/RabbitMQ publisher exists; local L4 lab/outbox uses logging stub/broker; no local RabbitMQ service available -> real broker validation Pending.
- Redis: existing Redis cache/rate-limit code not enabled; no local Redis service -> distributed limiter/failover Pending (per-node rate limit remains).
- Webhook: local loopback receiver validated end-to-end with HMAC; public/external/TLS/egress Pending.
- JAM/TMS/LMS/RAAVI/CDN: no external adapters/samples beyond L4 backlog entries (009/010 not implemented); Pending/not claimed.

## 3. Hardening Scope and Acceptance Criteria

1. No Critical/High unresolved code findings inside TARA Link development scope.
2. Multi-node worker safety implemented and evidenced with two independent local Management API processes sharing SQL Server LocalDB + SQL fencing tests.
3. Hard organizational quotas protected against cross-process race for links, webhooks, custom domains, monthly counters, conversions and API consumer quota; lab evidence recorded.
4. Full combined Playwright/Chrome L1-L4 suite passes with fixed test isolation (10/10).
5. .NET and TypeScript SDKs validated against a real local Management API; local packages built (not published).
6. OpenAPI snapshot matches implementation; EF pending model check clean; migration SQL/upgrade paths reviewed.
7. Dependency vulnerability scan clean; secret scan performed; license review recorded.
8. RC deployment package locally generated with manifest/checksums and no real secrets.
9. Documentation consolidated with honest status vocabulary; operational backlog `LINK-OPS-001..011` and L4 ops items preserved as Pending with evidence requirements.
10. Clean Git working tree; local commits only; no Push/Merge/Tag/Production/external system changes.

## 4. Work Package Dependencies

- RC-01 review -> RC-02/03 implementation (coordination/schema) -> migration/build.
- RC-02/03 -> SQL unit tests + two-process lab -> reports.
- RC-04 security review -> fixes (SSRF/tenant/secret rotation) -> re-test.
- RC-05 E2E isolation fix -> combined full regression run.
- RC-06 migration review after RC-02/03 schema.
- RC-07 external integration checks (ports/services availability) independent.
- RC-08 SDK integration after SDK changes.
- RC-09 performance lab independent (uses local load harness).
- RC-10 final build/test after all code changes.
- RC-11 HA lab independent.
- RC-12 docs consolidation after verification.
- RC-13 package after final build.
- RC-14 backlog preservation.
- RC-15 final acceptance gate.
