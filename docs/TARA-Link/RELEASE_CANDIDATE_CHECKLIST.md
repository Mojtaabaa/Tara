# Release Candidate Checklist - TARA Link RC

> Branch/worktree: `feature/tara-link-release-candidate` at `C:\Projects\Tara-link-rc` (base `12e4981`). Local-only commits; no Push/Merge/Tag/Production deploy/external system change.

## 1. Development Complete Gate (Local)

| Item | Status | Evidence |
| --- | --- | --- |
| L1-L4 approved capabilities verified against code | Done | `FINAL_REVIEW_PLAN.md`, `FINAL_CODE_REVIEW.md`, `FINAL_ARCHITECTURE_REVIEW.md` |
| Critical/High findings resolved in local scope | Done (0 open code findings; operational items Pending) | `FINAL_CODE_REVIEW.md`, `FINAL_SECURITY_REVIEW.md` |
| Multi-node worker safety implemented + local proof | Done (SQL claims/leases/fencing; 2-process lab 9/9; unit SQL tests) | `DISTRIBUTED_WORKERS_VALIDATION.md` |
| Hard quotas race-protected + local proof | Done (SQL applock transactions; cross-host tests + 2-process lab) | `DISTRIBUTED_QUOTAS_VALIDATION.md` |
| Combined Browser E2E L1-L4 | Done: **10 passed / 0 failed** (5.8m) | `FINAL_REGRESSION_TEST_REPORT.md` |
| .NET tests / Proxy / PoC | Done: Unit **217/217**, Proxy 33+1skip, PoC 3+2skip | `FINAL_BUILD_REPORT.md` |
| SDK validation against real local API | Done: .NET pipeline test pass (in 217), TS lab 10/10 + 4 unit, local packages built | `SDK_VALIDATION_REPORT.md` |
| OpenAPI snapshot/contract | Done: export pass, snapshot unchanged; unit contract tests pass | `FINAL_BUILD_REPORT.md` |
| EF pending model check | Done: no pending changes; migration `20261228112531_RC_DistributedCoordination` | `FINAL_DATABASE_REVIEW.md` |
| Vulnerabilities / license / secret scan | Done: vulnerability scan clean; no new packages; no high-signal secret patterns | `FINAL_BUILD_REPORT.md` |
| HA lab (LocalDB + 2 proxies + Node Agent) | Done: 15/15 PASS | `FINAL_HA_VALIDATION_REPORT.md` |
| Performance assessment | Done local profiles; 2000 RPS saturation noted/Pending owner decision; rest Pending | `FINAL_PERFORMANCE_ASSESSMENT.md` |
| RC deployment package local build | Done via `scripts/New-TaraLinkReleasePackage.ps1` | `RELEASE_READINESS_REPORT.md`, package `SHA256SUMS.txt` |
| Docs consolidated | Done | `FINAL_DEVELOPMENT_ACCEPTANCE.md`, `RELEASE_READINESS_REPORT.md`, updated existing docs |
| Clean Git working tree + local commits | Verified | Git section of final report |

## 2. Staging Gate (Not Complete — Pending)

- [ ] Real Staging deployment topology/IIS 10/.NET 10 Hosting Bundle/HTTPS/TLS/DNS/trusted proxy/firewall (`LINK-OPS-001/003/004/005`).
- [ ] SQL Server 2022 real migration/backup/restore/DR drill + RC duplicate-delivery precheck (`LINK-OPS-002/006`).
- [ ] Real Redis/RabbitMQ labs, failure/failover/outbox broker delivery.
- [ ] Real RASA contract/auth/endpoint/delivery; external webhook receiver/TLS/egress/failure.
- [ ] Real multi-host HA/quota/worker/clock-skew/graceful shutdown; harness lab (`LINK-OPS-007`).
- [ ] HTTPS fixed-rate load profiles incl. smart routing/password/single-use/limited-use + 24h soak (`LINK-OPS-008/009`).
- [ ] Secret manager integration + key/credential rotation drills.
- [ ] Independent security review/pen test + accessibility audit (`LINK-OPS-011`).
- [ ] Owner approval of RC and any remaining owner decisions (global rate limiter/2000 RPS SLO, integration scope).

## 3. Production Gate (Not Ready)

Do not deploy to Production until Staging Gate complete + owner approval + rollback rehearsal (`LINK-OPS-010`). Feature flags remain default off; Production configs untouched.

## 4. Package Contents Checklist

- [x] Framework-dependent published `management-api`, `proxy-host`, `node-agent`, `gateway` binaries (no appsettings secrets copied).
- [x] Console production `dist` static assets.
- [x] Idempotent EF migration SQL script (`tara-link-migrations-idempotent.sql`).
- [x] Sanitized config templates (management/proxy/node-agent) with placeholders only, no real secrets/dev keys.
- [x] Feature flag reference + configuration reference.
- [x] .NET SDK `.nupkg` and TypeScript SDK `.tgz` local packages (not published).
- [x] Version manifest + `SHA256SUMS.txt` covering all package files.
- [x] Release notes/deployment/rollback/DR/known limitations docs + OpenAPI snapshot.
