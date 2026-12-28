# TARA Link Release Candidate 1.0.0-rc.1 - Release Notes

> Date: 2026-12-28 | Branch `feature/tara-link-release-candidate` (base `12e4981`) | Local only; not Production deployed.

## Highlights

- **L1-L4 baseline consolidated** with final review/hardening/RC; no L5/product scope added.
- **Distributed worker safety (RC-02)**: SQL row claims (`ClaimedBy`, `ClaimToken`, `ClaimedUntilUtc`) with EF concurrency-token fencing on outbox, webhook deliveries, notifications, scheduled reports, bulk jobs; `WorkerLeases` table for lifecycle automation/destination probes/analytics rollup/retention; lease expiry/renewal and stale-worker fencing; scheduled report heartbeat renewal; webhook test delivery claim; outbox fan-out retry on failure. Validated by SQL LocalDB tests and two-process Management API lab (**9/9 checks PASS**).
- **Distributed hard quotas (RC-03)**: SQL Server `sp_getapplock` transactional serialization across Management API processes for active links, custom domains, webhooks, monthly QR/export counters, API consumer per-minute quota/usage, link-per-minute and conversion visitor anti-abuse. Validated across two hosts/processes (links/webhooks/domains/consumer quota PASS). Process-local InMemory fallback documented for tests only. Global `RequestsPerMinute` remains per-node rate limit (Redis distributed limiter Pending owner decision/ADR).
- **Security hardening (RC-04)**: webhook secret encryption key ring + key-id envelope (rotation/restart-safe/legacy fallback test), RASA adapter SSRF policy/DNS pinning/response bounds, tenant filtering fixes (`inactive-links`, dashboard/usage aggregates, tenant-scoped automation forbidden), API key prefix entropy increased, filtered unique delivery index, webhook test-send race fix, API key SHA-256 rationale documented. No bundles/secrets in package; config templates placeholders only.
- **E2E isolation fixed (RC-05)**: L3 health locator scoped by seeded link; combined L1-L4 real-Chrome suite **10 passed / 0 failed (5.8m)** — supersedes baseline combined-run failure.
- **SDKs (RC-08)**: .NET SDK added `EnableLinkAsync`/`DisableLinkAsync` + real Management API pipeline integration test; TS SDK fixed pre-aborted `AbortSignal` + test; built locally and validated against real local Management API (TS 10/10 lab checks, 4 unit tests; .NET test in 217 suite). Local `.nupkg`/`.tgz` in RC package; **not published**.
- **Database (RC-06)**: additive migration `20261228112531_RC_DistributedCoordination`; pending model check clean; idempotent SQL script in package; upgrade precheck documented for filtered unique delivery index.
- **Performance (RC-09)**: local loopback rerun 100/500/1000/2000 RPS analytics-off and 1000 RPS analytics-on; 2000 RPS achieved but P95 536 ms saturation reproduced; no unverified runtime/IIS/Kestrel changes; remaining profiles/Production capacity Pending.
- **HA (RC-11)**: existing local HA lab re-run **15/15 PASS** (two proxies/Node Agent/SQL LocalDB/LKG/publish/rollback/outage/invalid snapshot).
- **RC package (RC-13)**: local package under ignored `artifacts/TARA-Link-RC/tara-link-rc-1.0.0-rc.1/` with published hosts, console dist, migration script, sanitized templates, feature/configuration references, SDK packages, manifest and SHA-256 checksums, release docs, OpenAPI snapshot. Not installed anywhere.
- **Documentation (RC-12)**: full RC review/test/security/database/HA/performance/workers/quotas/SDK/integration/known-limitations/release/deployment/DR/rollback/acceptance docs, ADR updates, and existing L0-L4 docs addenda.

## Verification Snapshot (actual local RC runs)

- Locked restore success; Release build 0 errors (18 unique warning lines in final build (initial full scan 27 incl. 3 in-scope warnings fixed), mostly existing package prune/test-only; in-scope nullability/unread fixed; none suppressed).
- Unit/API/OpenAPI: **217 passed / 0 failed / 0 skipped** (includes 8 SQL coordination tests + 1 .NET SDK real pipeline integration + prior 208).
- Proxy: **33 passed / 0 failed / 1 skipped** (existing placeholder). PoC: **3 passed / 0 failed / 2 skipped** (existing placeholders).
- Combined Browser E2E: **10/10 passed**. Local HA lab: **15/15 passed**. Two-process RC lab: **9/9 passed**.
- TS SDK: tsc pass; **4/4 unit**; real API lab **10/10 checks**. Console build: pass, 253 precache entries.
- OpenAPI export snapshot unchanged; EF pending model check clean; vulnerability scan clean (21 projects no vulnerable packages); high-signal secret pattern scan none (dev/test placeholders only); no new packages added.

## Migrations / Upgrade Notes

- Apply additive `20261228112531_RC_DistributedCoordination` after backup; SQL idempotent script in package.
- If upgrading a DB with existing L4 data: check duplicate non-replay webhook deliveries before enabling unique filtered index:
```sql
SELECT SubscriptionId, EventId, COUNT(*) FROM links.WebhookDeliveries
WHERE ReplayOfDeliveryId IS NULL GROUP BY SubscriptionId, EventId HAVING COUNT(*) > 1;
```
- Rollback: disable L4 flags/restart; keep additive schema (see `ROLLBACK_PLAN.md`).

## Known Limitations / Pending (Not Complete)

Real RASA/RabbitMQ/Redis/external webhook/TLS; secret manager/rotation drills; multi-host Staging HA/clock-skew/graceful shutdown/DB outage; SQL Server 2022 migration/backup/restore/DR; Staging HTTPS/load profiles/24h soak; independent security review/pen test + accessibility audit; PRTG/GeoIP; `LINK-OPS-001..011` Pending. See `KNOWN_LIMITATIONS.md` and `RELEASE_READINESS_REPORT.md`. Production remains **Not Ready** pending Staging and owner approval; Development is **Conditionally Accepted / Development Complete (local)**.

## Git

Local commits only on `feature/tara-link-release-candidate` at `C:\Projects\Tara-link-rc`; no Push/Merge/Tag/Production/external change.
