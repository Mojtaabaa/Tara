# MVP Release Checklist — TARA Link L1.1

> Date: 2026-12-27 (UTC)  
> Release candidate: L1 + L1.1 hardening (working tree, not committed)  
> Disposition: **CONDITIONAL / NOT YET APPROVED FOR PRODUCTION RELEASE OR L2**

## 1. Release Gate Summary

| Gate | Status | Evidence / Condition |
| --- | --- | --- |
| Build (solution Release) | PASS | `dotnet build TARA.slnx -c Release --no-restore` exit 0 |
| Automated tests | PASS | `TARA.UnitTests` 160 passed; `TARA.Proxy.IntegrationTests` 8 passed / 1 skipped; `TARA.Poc.IntegrationTests` 3 passed / 2 skipped |
| Real browser E2E | PASS | `E2E_TEST_REPORT.md`; 3/3 Playwright tests, 0 failures; `artifacts/TARA-Link-E2E/` |
| Concurrency (real SQL) | PASS | `CONCURRENCY_TEST_REPORT.md`; 7/7 SQL LocalDB tests |
| HA multi-process lab | PASS | `HA_VALIDATION_REPORT.md`; 2 proxies + Management API + SQL LocalDB; all 15 steps |
| DNS TXT parser + verification tests | PASS | `DNS_TLS_VALIDATION_REPORT.md`; 9 resolver tests + 2 DNS API tests |
| Real production DNS/TLS validation | **PENDING** | No production domain/TLS binding in lab; run `scripts/Validate-TaraLinkDnsTls.ps1` + runbook |
| Local bounded load test | PASS (lab only) | `PERFORMANCE_TEST_REPORT.md`; 50/100 concurrency, 0 failures, ~1.57–1.59k req/s local loopback |
| High-scale load (500/1000 RPS, production-like) | **PENDING** | k6 not installed; local loopback only; no production sizing claim |
| 24-hour soak | **PENDING** | Harness validated for 30 s only (`SOAK_TEST_REPORT.md`); 24 h not run |
| Security revalidation | PASS with residual risks | `SECURITY_REVALIDATION_REPORT.md`; rate limiter per-node & trusted-proxy design pending |
| Dependencies (authorized upgrades) | PASS with residual | Pkcs 9.0.21; OTel 1.15.x; runtime scan clean; test-only WebUtilities 2.3.0 advisory pending approval |
| Console production build | PASS | `npm.cmd run build` exit 0 |
| OpenAPI snapshot | PASS | `scripts/Export-ManagementOpenApi.ps1` updated `docs/API/management-openapi.v1.json` |
| Feature flags default off in Production | PASS | `Tara:Link:Enabled=false`, `Tara:Link:ResolverEnabled=false`; disabled API tests pass |
| Docs / runbooks / rollback | PASS (updated) | This report set + updates to existing docs below |

## 2. Functional Readiness Checklist

- [x] Link create/edit/update with ETag preconditions and If-Match (UI + API + E2E).
- [x] Auto slug generation (CSPRNG, 8 chars) and custom slug validation/uniqueness/case-insensitivity/reserved/tombstone.
- [x] Domain management, verification via AdminApproval (dev/e2e), DNS TXT state machine and failure evidence.
- [x] Categories and tags create/list/delete wiring in UI/API (E2E happy path).
- [x] Duplicate link action (UI detail + API).
- [x] Soft delete, show deleted filter, restore, purge with mandatory irreversibility acknowledgement + `links.purge` permission.
- [x] Enable/disable link and publish propagation (302 -> 410 -> 302) in E2E.
- [x] Publish snapshot, LKG writing, Node sync, rollback to previous version (API + HA lab).
- [x] Redirect policy/query string allow-list/fixed/UTM/priority and GET/HEAD/405/404/410/503 tests.
- [x] Analytics ingestion auth/idempotency/summary/link analytics and dashboard UI.
- [x] Viewer permission-aware navigation and backend 403; cross-tenant and cross-environment isolation tests.
- [x] FA/EN RTL/LTR, light/dark, mobile responsive screenshots (13 screenshots).
- [ ] Automated axe/WCAG and keyboard-only audit (recommended, not executed).
- [ ] Real production DNS/TXT verification and TLS binding/certificate validation (Pending).

## 3. Non-Functional / Operational Checklist

- [x] Atomic LKG/snapshot write helper with retry + shared reader mode.
- [x] Node Agent ETag versioning so link-only publishes and rollbacks propagate; regression test.
- [x] Node Agent ETag commit only after LKG write + ack; LKG watcher creates missing directory.
- [x] Sandbox config precedence re-applies environment variables after JSON (deployment overrides work).
- [x] Multi-process HA lab: publish/update/rollback, control-plane outage, node failure/restart, invalid snapshot rejection.
- [x] Local load baseline with reproducible script (`Run-TaraLinkL1LoadTest.ps1`).
- [x] Soak harness and short validation (`Run-TaraLinkL1Soak.ps1`).
- [ ] 24 h soak in staging/pilot with evidence attached.
- [ ] 500/1000 RPS and production-like load/TLS/HA test executed.
- [ ] Real DNS/TLS validation artifacts attached to release approval.
- [ ] Rate limiting production design decision: current in-memory per-node limiter documented; distributed Redis is L2 and requires approval.
- [ ] Trusted proxy allowlist / real client IP handling behind IIS/VIP approved before relying on per-client limits/analytics visitor keys.
- [ ] Test-only `Microsoft.AspNetCore.WebUtilities 2.3.0` advisory remediation approved or risk accepted (new package upgrade outside original authorization).
- [ ] Staging backup/restore and migration rollback drill recorded.

## 4. Configuration / Deployment Checklist

- [ ] Production `Tara:Link:Enabled` remains `false` until release approval.
- [ ] Production `Tara:Link:ResolverEnabled` remains `false` until release approval.
- [ ] `Tara:Link:PublicScheme=https` in Production.
- [ ] Secrets (`IngestApiKey`, node API keys, JWT signing key) provided via secret store/environment, not repo config.
- [ ] SQL migration `20261227124409_P10_LinkManagement` applied after backup and verified; rollback plan documented.
- [ ] Proxy app directories have writable `lkg` or startup can create it; service accounts ACL verified.
- [ ] Health probes `/health/live`, `/health/ready`, `/health/details` and `/metrics` verified in target environment.
- [ ] Console built from `src/TARA.Console` deployed to IIS/static host with API base URL configured.

## 5. Required Approvals Before Any Release / L2

1. Product/Engineering approval of L1.1 report and acceptance of pending operational items (DNS/TLS, 24 h soak, high-scale load) or scheduling them in staging before go-live.
2. Security approval of residual risks: per-node rate limiter limitation, trusted-proxy IP design, test-only dependency advisory, custom DNS client limitations.
3. Approval of any new dependency needed for test-only advisory remediation or managed DNS resolver (L2 recommendation).
4. Explicit Production deployment approval; L1.1 work is uncommitted in the working tree and has not been pushed/merged.
5. Explicit L2 approval only after L1 release gate is accepted; **no L2–L4 implementation performed**.

## 6. Release Artifacts Index

- `PHASE_L1_1_REPORT.md`
- `E2E_TEST_REPORT.md`
- `CONCURRENCY_TEST_REPORT.md`
- `HA_VALIDATION_REPORT.md`
- `DNS_TLS_VALIDATION_REPORT.md`
- `PERFORMANCE_TEST_REPORT.md`
- `SOAK_TEST_REPORT.md`
- `SECURITY_REVALIDATION_REPORT.md`
- `DEPENDENCY_SECURITY_ASSESSMENT.md` (updated)
- `ACCEPTANCE_CRITERIA.md`, `PRODUCT_BACKLOG.md`, `DEPLOYMENT_GUIDE.md`, `OPERATIONS_RUNBOOK.md` (updated)
- Generated evidence under `artifacts/TARA-Link-E2E/`, `artifacts/TARA-Link-HA/`, `artifacts/TARA-Link-Load/`, `artifacts/TARA-Link-Soak/` (not source commits)

## L1.2 Release Checklist Update (2026-12-27)

> Overall disposition remains: **PRODUCTION RELEASE NOT APPROVED**. L1.2 completed repository hardening, trusted proxy, OpenAPI, dependency remediation, snapshot/security fixes, local performance validation, staging plan and L2 design proposals. Staging execution and real environmental evidence remain Pending owner inputs/approval.

### Updated Production Release Gate Status

| Gate | Status | Evidence / Remaining Condition |
| --- | --- | --- |
| Backend Build | PASS | Release build success after all L1.2 code changes |
| Frontend Build | PASS | `npm.cmd run build` success |
| Unit Tests | PASS | 162 passed / 0 failed / 0 skipped |
| Integration Tests | PASS | Proxy 21 passed / 1 skipped (existing live placeholder); PoC 3 passed / 2 skipped (existing placeholders) |
| E2E Tests | PASS | Real Chrome Playwright 3/3 passed, latest 102,893.817 ms (~1.7 min), 13 screenshots, clean diagnostics |
| SQL Concurrency Tests | PASS | 7/7 real SQL LocalDB included |
| Tenant Isolation | PASS | tenant isolation + cross-environment IDOR tests |
| Security Review | PASS with residual risks | Trusted proxy tests pass; LKG checksum/snapshot security fixed; rate limiter per-node policy documented; no independent pen-test; global rate limit policy decision required if product requires it |
| Dependency Audit | PASS | All projects clean (`dotnet list ... --vulnerable --include-transitive`); WebUtilities 2.3.0 advisory remediated via FrameworkReference in test project; no suppression |
| Trusted Proxy Tests | PASS | 8/8 `TaraForwardedHeadersTests`; guide with IIS/VIP/Cloudflare/multi-hop published |
| OpenAPI Validation | PASS | 30 Link ops / 21 paths typed schemas & statuses; ETag/Idempotency/If-Match; 3 contract tests; snapshot equality |
| DNS/TLS Validation | **PENDING** | Requires staging domain/DNS/TXT/TLS certificate/access; script & staging plan ready; no validation claimed |
| Fixed Arrival Rate Load | PARTIAL | Local open-loop 100/500/1000/2000 RPS + analytics on/off + 2-node + YARP baseline/with-link + mixed + publish-during-load executed; 5000 RPS local saturated/failed. Official staging HTTPS/multi-host profiles Pending |
| P95/P99 Analysis | PARTIAL | Local latency analyzed: 1000 RPS P95 9.9 ms; 2000 RPS queueing P95 2.66 s; 5000 RPS local 93.46% errors; analytics dispatcher bug fixed. Staging bottleneck analysis Pending |
| Soak Test 24h | **PENDING** | Enhanced harness validated 15 s only; 24 h stable-environment run and evidence not executed |
| Multi-Node HA | PASS (lab) / PARTIAL staging | HA lab all steps pass with 2 real proxy processes/SQL LocalDB; real multi-host/VIP/IIS staging validation Pending |
| Backup | **PENDING** | Staging SQL/LKG backup + restore drill evidence Pending |
| Migration Validation | **PENDING** | Staging SQL Server 2022 apply/rollback validation Pending (LocalDB tests passed) |
| Rollback | PASS (API/HA lab/flags) / PENDING staging | Publish rollback + flag-off rollback proven in lab/tests; staging disaster recovery drill Pending |
| Deployment Documentation | PASS | `STAGING_DEPLOYMENT_PLAN.md`, `TRUSTED_PROXY_GUIDE.md`, updated deployment/ops/dependency/security/performance/soak/L2 docs |
| Git Management | PASS (review only) | `GIT_PRE_COMMIT_REVIEW.md`; no commit/push/merge/tag performed, awaiting owner approval |

### Explicit Staging Blockers / Inputs Needed

Provide `STAGING_DEPLOYMENT_PLAN.md` section 1 inputs (servers/IPs, staging domain + DNS/TTL access, TLS cert/binding, SQL instance/DB, service accounts, secret-store mechanism, staging access/window, optional RabbitMQ/observability details). Then execute DNS/TLS validation, staging constant-rate load (including 5000 RPS if capacity), 24 h soak, backup/restore, migration/rollback drill, multi-host HA, and collect evidence.

### Approvals Required

1. Owner approval of L1.2 report, Git commit plan, and staging execution window/details.
2. Security sign-off on residual risks (per-node rate limiter/global requirement, no independent penetration test, Management API forwarded-header support, LKG multi-file non-transactional publish, PublishSequence ADR).
3. Approval of L2 decisions D-01/D-04/D-05/D-06/D-10 and any new packages before L2 implementation.
4. Production release approval only after all gates above have real evidence. No L2 code, commit, push, merge, tag or Production change has been made.
