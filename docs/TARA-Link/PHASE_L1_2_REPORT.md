# Phase L1.2 Report — Staging Deployment & Production Readiness

> Date: 2026-12-27 (UTC)  
> Product: TARA Link L1 MVP (with L1.1/L1.2 hardening)  
> Branch / commit: `main` / baseline `c9b8354` + uncommitted working-tree changes (no commit/push/merge/tag performed)  
> Product status: **Development Ready: Approved · QA Ready: Conditionally Approved · Pilot Ready: Conditionally Approved · Production Ready: Not Approved**  
> Scope guard: no L2/L3/L4 feature code implemented, no Production settings changed, no secrets committed.

## 1. Executive Summary

Phase L1.2 prepared the repository-side and operational prerequisites for staging deployment and Production readiness without crossing into L2 features. Work completed and actually verified:

1. **Version/report/Git review:** reviewed L1/L1.1 reports, checklist, acceptance criteria, artifacts and working tree; grouped all 68 modified + 126 untracked files into TARA Link MVP, shared infrastructure, security, dependency, frontend, tests, docs and pre-existing user changes; produced `GIT_PRE_COMMIT_REVIEW.md` and proposed commit order/messages (not executed).
2. **Test dependency advisory:** reviewed GHSA-6527-9fp8-r4x6 / CVE-2026-118750 (`Microsoft.AspNetCore.WebUtilities >=2.3.0 <=2.3.13`, patched 2.3.14+), found it was a test-only transitive dependency via obsolete `Microsoft.AspNetCore.Http 2.3.0`. Removed that package from `TARA.UnitTests`, used `<FrameworkReference Include="Microsoft.AspNetCore.App" />`, refreshed lock file; **all projects now scan clean**, no suppression and no runtime dependency change.
3. **Trusted Proxy / Forwarded Headers:** implemented shared fail-closed policy in `TARA.Runtime.Configuration` (`KnownProxies`, `KnownNetworks` CIDR, `ForwardLimit`, header toggles, sanitizer, spoofed header protection, multi-hop chain validation) with **8 direct tests passing** and `TRUSTED_PROXY_GUIDE.md` covering IIS, VIP/L4/L7, generic reverse proxies, Cloudflare and multi-hop chains.
4. **Rate limiter policy:** retained per-node in-memory limiter for L1 and documented per-node/active-active/restart/global differences, client IP resolution, edge layering and that a strict global quota would be a Release Blocker requiring an approved design. Distributed rate limiting was **not** implemented.
5. **OpenAPI contracts:** all **30 Link operations across 21 paths** now have typed success responses, validation/auth/conflict/precondition/policy/rate-limit errors, ProblemDetails/ValidationProblemDetails schemas, ETag response headers, Idempotency-Key/If-Match parameters and pagination fields. Added typed DTOs for capabilities/ingest, `TaraLinkOpenApiOperationTransformer`, **3 contract tests** (including snapshot equality), re-exported `docs/API/management-openapi.v1.json`; no breaking API behavior.
6. **Snapshot / Rollback security review:** discovered and fixed a real LKG checksum bug (loader hashed raw formatted bytes instead of canonical `ReverseProxy` hash, so Production LKG would fail validation and Development silently fell back to appsettings). Added immutable versioned `snapshot.v{N}.json` + atomic manifest swap, manifest filename/path validation, missing-directory watcher creation, shared-delete reads, **5 LKG loader tests passing**, and HA lab verified `Loaded YARP config from LKG version N` with no checksum mismatch. Reviewed node auth, ETag, rollback authorization, replay/stale config and LKG expiration; proposed monotonic `PublishSequence` in `L2_DECISION_REVIEW.md` without changing current versioning schema (ADR required).
7. **Analytics dispatcher bottleneck fixed:** during fixed-rate load with analytics enabled at 500 RPS, queue grew to 4,095 and stayed at 3,695 after 1.5 s because dispatcher slept 1 s after every 200-event batch (~200 events/s cap). Fixed to sleep only when queue empty; after fix 500 RPS queue 288→0 settled, 1000 RPS 218→0, 0 dropped, no latency regression.
8. **Fixed arrival rate performance tests:** built dependency-free open-loop constant-rate tool (`link-constant-rate-client.mjs` + `Run-TaraLinkL1RateTest.ps1`, warmup/steady/cooldown, target RPS not concurrency). Executed local profiles 100/500/1000/2000 RPS, 5000 RPS local saturation attempt, analytics on/off, 2-node, YARP baseline vs Link-enabled, mixed YARP+Link, publish-during-load. Local 100–1000 RPS healthy (P95 3.6–9.9 ms); 2000 RPS showed severe queueing (P95 2.66 s); 5000 RPS local attempt failed (93.46% errors/drops). Official staging profiles remain Pending.
9. **Soak harness enhanced** with handles/threads/CPU/GC/thread-pool/Kestrel connections/queue/drop monitoring and validated for 15 s (4 samples, 0 failed); **24 h soak remains Pending**.
10. **Staging Deployment Plan & L2 design proposals:** complete `STAGING_DEPLOYMENT_PLAN.md` with prerequisites, services, ports, firewall, DNS, IIS bindings, certificates, service accounts, placeholder configs, migration, feature flags, health/monitoring, backup, rollback and exact owner inputs needed; `L2_DECISION_REVIEW.md` covers D-01/D-04/D-05/D-06/D-10 and single-use link consistency (SQL authoritative proposal).

## 2. Actual Verification Results (L1.2 Final)

| Check | Command / Source | Actual Result |
| --- | --- | --- |
| Backend build/tests | `dotnet test TARA.slnx -c Release --no-restore --verbosity minimal` | Exit 0: **Unit 162 passed / 0 failed / 0 skipped**; **Proxy 21 passed / 1 skipped** (existing live-Kestrel placeholder); **PoC 3 passed / 2 skipped** (existing placeholders) |
| Trusted proxy tests | Filter `TaraForwardedHeadersTests` | **8 passed / 0 failed** |
| LKG loader tests | Filter `LkgSnapshotLoaderTests` | **5 passed / 0 failed** |
| OpenAPI contract tests | Filter `ManagementOpenApiDocumentTests` | **3 passed / 0 failed** |
| SQL concurrency | Real SQL LocalDB suite inside unit tests | **7/7 passed** (unchanged) |
| Frontend build | `npm.cmd run build` in `src/TARA.Console` | Success (exit 0; PWA build) |
| Real browser E2E | `scripts/Run-TaraLinkL1E2E.ps1 -SkipBuild` | **3/3 passed**, duration `102,893.817 ms` (~1.7 min), 0 unexpected console/page/network/5xx errors, 13 screenshots |
| Multi-process HA lab | `scripts/Run-TaraLinkL1HaLab.ps1 -SkipBuild` | **All 15 steps passed**; LKG logs now show loaded versions/tamper rejection, no checksum mismatch |
| Dependency scan | `dotnet list TARA.slnx package --vulnerable --include-transitive` | **All projects clean**, including `TARA.UnitTests`; no WebUtilities 2.3.0 warning |
| OpenAPI export | `scripts/Export-ManagementOpenApi.ps1` | Success; snapshot updated and matches generated contract in test (ignoring host-specific servers URL) |
| Fixed-rate local load | `scripts/Run-TaraLinkL1RateTest.ps1` profiles | See section 4 below; local only |
| Soak validation | `scripts/Run-TaraLinkL1Soak.ps1 -Minutes 0.25 -SampleSeconds 5` | 15 s validation: 4 samples, 0 failed, 15.97 s wall, enhanced metrics captured (NOT 24 h soak) |
| DNS/TLS real validation | `scripts/Validate-TaraLinkDnsTls.ps1` | **Pending** — no staging domain/DNS/TLS/server access; no pass claimed |
| Staging deployment | `STAGING_DEPLOYMENT_PLAN.md` | Plan complete; **execution Pending owner inputs** |
| Git | `git status` | 68 modified + 126 untracked files; no commit/push/merge/tag; generated sandbox LKG artifacts cleaned/restored |

## 3. Key Changes / Fixes

### 3.1 Dependency Remediation (Test-only)

Files: `tests/TARA.UnitTests/TARA.UnitTests.csproj`, `Directory.Packages.props`, `tests/TARA.UnitTests/packages.lock.json`.

- Removed obsolete `Microsoft.AspNetCore.Http 2.3.0` direct reference in test project (source of transitive `Microsoft.AspNetCore.WebUtilities 2.3.0`), added `FrameworkReference Microsoft.AspNetCore.App`; removed unused central package version; refreshed lock file. Details in `DEPENDENCY_SECURITY_ASSESSMENT.md`.

### 3.2 Trusted Proxy (Shared Infrastructure)

Files: `src/DataPlane/TARA.Runtime.Configuration/TaraForwardedHeadersPolicy.cs` (new), `TaraForwardedHeadersExtensions.cs`, `src/DataPlane/TARA.Proxy.Host/Program.cs`, `tests/TARA.Proxy.IntegrationTests/Security/TaraForwardedHeadersTests.cs`, `docs/TARA-Link/TRUSTED_PROXY_GUIDE.md`.

- Default behavior unchanged/fail-closed (no proxy trusted, headers stripped). Explicit opt-in config with validated IPs/CIDRs, ForwardLimit 1..32, per-header toggles, chain validation and spoof prevention; invalid/wildcard fail-closed. Policy loaded at Proxy startup; restart required after config change.

### 3.3 OpenAPI Contract Completion

Files: `src/ControlPlane/TARA.Management.API/Links/LinkControllers.cs`, `Controllers/PublishController.cs`, `Program.cs`, `OpenApi/TaraLinkOpenApiOperationTransformer.cs`, `src/Shared/TARA.Contracts/Links/LinkContracts.cs`, `tests/TARA.UnitTests/ManagementApi/ManagementOpenApiDocumentTests.cs`, `docs/API/management-openapi.v1.json`.

- 209 `ProducesResponseType` attributes across 30 operations/21 paths; typed `LinkCapabilitiesDto`, `LinkAnalyticsIngestAcceptedDto`, `PublishedSnapshot` responses; ETag headers via transformer; settings GET now emits ETag header; Idempotency-Key/If-Match already bound; tests enforce schemas/statuses/headers and snapshot equality.

### 3.4 Snapshot / Rollback Security Fixes

Files: `src/Shared/TARA.Common/Snapshots/LkgPaths.cs`, `src/ControlPlane/TARA.Application/Snapshots/LkgSnapshotWriter.cs`, `src/DataPlane/TARA.Runtime.Configuration/LkgSnapshotLoader.cs`, `TaraProxyConfigProvider.cs`, `src/DataPlane/TARA.Gateway/TaraGatewayPolicyProvider.cs`, `tests/TARA.Proxy.IntegrationTests/Snapshots/LkgSnapshotLoaderTests.cs`.

- Fixed canonical checksum validation; immutable per-version snapshot filename + atomic manifest swap; manifest file name/path containment checks; watcher creates `lkg` dir; `GatewayLkgWriter`/`LkgSnapshotWriter` atomic via L1.1 helper. HA lab verified LKG loading, control-plane outage/restart, corrupt snapshot rejected; notes in `HA_VALIDATION_REPORT.md`/`SECURITY_REVALIDATION_REPORT.md`.

### 3.5 Analytics Dispatcher Throughput

File: `src/DataPlane/TARA.LinkResolver/LinkEventSink.cs`.

- Idle-only `FlushIntervalMs` delay; backlog drains continuously; verified via fixed-rate analytics-on runs (queue drops to 0, no event loss at 500/1000 RPS local).

### 3.6 Staging Plan & L2 Design

- `STAGING_DEPLOYMENT_PLAN.md`: complete staging topology, prerequisites, ports/firewall, DNS/TLS, IIS bindings, services/accounts/ACLs, placeholder config (no secrets), migration, flags, health/monitoring, backup/restore, rollback and required owner information. **Not executed** because required server/domain/TLS/SQL/access information is not available in this environment.
- `L2_DECISION_REVIEW.md`: D-01 SQL-authoritative atomic usage (Redis not authoritative for strict single-use; failover/consistency proof required), D-04 QR/Excel package proposal, D-05 PBKDF2 SQL storage/no Redis hash cache, D-06 optional RabbitMQ at-least-once + idempotent consumer, D-10 retention/rollup plan, plus PublishSequence rollback observability proposal. No L2 code/packages/schema added.

## 4. Fixed Arrival Rate Local Performance Results (Summary)

Full table/metrics in `PERFORMANCE_TEST_REPORT.md`; artifacts `artifacts/TARA-Link-Load/rate-*.json`.

| Local scenario (steady state) | Target → Achieved RPS | P50 / P95 / P99 ms | Errors / Dropped | Notes |
| --- | --- | --- | --- | --- |
| Link 1-node 100 RPS (analytics off) | 100 → 100 | 1.38 / 3.60 / 12.21 | 0 / 0 | P95 low |
| Link 1-node 500 RPS (analytics off) | 500 → 500 | 2.23 / 4.60 / 7.86 | 0 / 0 | healthy |
| Link 1-node 1000 RPS (analytics off) | 1000 → 1000 | 3.41 / 9.90 / 14.65 | 0 / 0 | healthy linear region |
| Link 1-node 2000 RPS (analytics off) | 2000 → 2000 | 2130 / 2658 / 2830 | 0 / 0 | **severe queueing/saturation**; not acceptable capacity evidence |
| Link 1-node 500 RPS (analytics on, post-fix) | 500 → 500 | 2.63 / 4.83 / 6.76 | 0 / 0 | queue 288→0 settled, 0 dropped |
| Link 1-node 1000 RPS (analytics on, post-fix) | 1000 → 1000 | 3.40 / 19.58 / 57.30 | 0 / 0 | queue 218→0, 0 dropped |
| Link 2-node 500 RPS | 500 → 500 | 1.98 / 5.29 / 14.73 | 0 / 0 | client alternated both nodes |
| Link 500 RPS publish during load | 500 → 500 | 2.65 / 5.53 / 13.84 | 0 / 0 | publish HTTP 200 v2 in 119 ms |
| Mixed 50% Link + 50% YARP 500 RPS | 500 → 500 | 3.10 / 9.91 / 14.46 | 0 / 0 | 2500×302 + 2500×200 |
| YARP baseline 500 RPS | 500 → 500 | 3.08 / 16.13 / 31.93 | 0 / 0 | before Link resolver enabled |
| YARP with Link resolver 500 RPS | 500 → 500 | 3.15 / 12.44 / 24.37 | 0 / 0 | comparable; no regression observed |
| Link 5000 RPS local attempt | 5000 → 4114 (incl. failures) | 10566 / 12048 / 12086 | 93.46% / 4429 dropped | **local capacity exceeded**; 18,471 timeouts, 467 ECONNREFUSED; not valid capacity result |

- Metrics captured per run: process CPU delta, working-set/private MB, handles/threads, Prometheus GC collections, GC heap allocated, thread-pool threads, Kestrel connections, Link request/redirect counters, analytics queue/dropped, publish status; host network adapter deltas saved but host-wide (not per-process). Warmup/steady/cooldown recorded per run (local profiles used short 1–3 s warmup, 10–15 s steady, 1–2 s cooldown; official staging durations Pending).
- **Pending:** staging real HTTPS/2-host/VIP load, 100/500/1000/2000/5000 RPS official evidence, mixed YARP normal traffic with separate load generator, publish during load under HTTPS, network/CPU profiling for 2000/5000 bottleneck, and LB before/after Link comparison in staging.
- Tooling note: k6 is not installed on this host; constant arrival rate achieved with dependency-free Node open-loop client + PowerShell runner. Use `Run-TaraLinkL1RateTest.ps1` for local or prepare k6 scripts for staging if preferred.

## 5. Pending / Production Blockers

1. **Staging environment inputs/access** (list in `STAGING_DEPLOYMENT_PLAN.md` section 1): server inventory/IPs/OS, staging domain/DNS/TTL control, TLS cert source/SAN, SQL Server 2022 instance/DB/backup path, service accounts, secret-store mechanism, access method/window, optional RabbitMQ/observability details. Required before staging deployment/DNS/TLS/rollback/backup drills.
2. **Real DNS/TXT/TLS validation Pending** (`DNS_TLS_VALIDATION_REPORT.md`): no staging domain/certificate/binding tested yet.
3. **Official fixed-rate performance tests Pending** on staging (100/500/1000/2000/5000 RPS, HTTPS, 1/2 nodes, analytics on/off, YARP normal traffic, publish during load, LB before/after Link); local 2000 RPS saturation and 5000 RPS local failure must be investigated; local results are not Production capacity.
4. **24-hour soak Pending** (`SOAK_TEST_REPORT.md`); only 15 s harness validation executed.
5. **Backup/restore drill, staging migration validation, staging disaster-recovery rollback drill, multi-host HA validation** Pending.
6. **Rate limiter global policy decision:** per-node in-memory retained for L1 with documented limits; if Product/Security requires strict global rate limit/quota in Production, it is a Release Blocker requiring approved L2/Redis/SQL design (not implemented).
7. **Security sign-off / residual risks:** no independent penetration test/DAST; Management API does not consume trusted forwarded headers; Proxy `/health/details` and `/metrics` are anonymous and must be network-restricted; LKG multi-file publish not a single filesystem transaction; no max-LKG-age expiry policy; `PublishSequence` rollback observability proposal needs ADR; node mTLS/HTTPS cert validation must remain enforced (`DangerousSkipServerCertificateValidation=false`).
8. **L2 decisions approval:** D-01/D-04/D-05/D-06/D-10 and any new packages pending owner/architect/security approval; no L2 code.

## 6. Decisions Requested

1. Provide staging environment information/access and approve staging deployment window/details so Pending stages can execute.
2. Decide strict global rate-limit requirement (keep L1 per-node limitation vs Release Blocker + approved design) and Management API trusted-proxy support.
3. Approve or reject L2 decision proposals and package choices; approve ADR for monotonic PublishSequence if desired.
4. Approve Git commit plan/commit splitting and any commit/push/merge/tag actions; separate pre-existing user Console/Intelligence changes from Link PRs.
5. Approve security residual risk acceptance after staging evidence and before Production release.

## 7. Rollback Notes for L1.2

- Runtime rollback remains feature flags `Tara:Link:Enabled=false`, `Tara:Link:ResolverEnabled=false` + service restart.
- **LKG format rollback caution:** L1.2 writes `snapshot.v{N}.json` referenced by `active.json`; pre-L1.2 binaries expect `snapshot.json`. Before binary rollback to older Proxy build, either keep feature resolver disabled/reconfigure or restore/produce a legacy `snapshot.json` LKG with compatible manifest; do not manually place tampered snapshots. Rollback to previous application version does not require reverting the test-only FrameworkReference change. Restoring old dependency versions reintroduces Pkcs/OTel/WebUtilities advisories — security approval required.
- Trusted proxy rollback: disabling `Tara:ForwardedHeaders:Enabled`/omitting config restores fail-closed stripping of forwarded headers; behind IIS/VIP this may cause rate limiter/analytics visitor keys to see proxy IP again — update edge rate limits accordingly.
- Analytics dispatcher fix rollback would reintroduce 200 events/s throughput cap and queue growth; not recommended.

## 8. Artifacts / Reports Index

- New L1.2 docs: `PHASE_L1_2_REPORT.md`, `STAGING_DEPLOYMENT_PLAN.md`, `TRUSTED_PROXY_GUIDE.md`, `GIT_PRE_COMMIT_REVIEW.md`, `L2_DECISION_REVIEW.md`.
- Updated docs: `DNS_TLS_VALIDATION_REPORT.md`, `PERFORMANCE_TEST_REPORT.md`, `SOAK_TEST_REPORT.md`, `SECURITY_REVALIDATION_REPORT.md`, `DEPENDENCY_SECURITY_ASSESSMENT.md`, `MVP_RELEASE_CHECKLIST.md`, `ACCEPTANCE_CRITERIA.md`, `DEPLOYMENT_GUIDE.md`, `OPERATIONS_RUNBOOK.md`, `PRODUCT_BACKLOG.md`, `E2E_TEST_REPORT.md` (final duration update).
- Evidence artifacts (ignored, not for commit): `artifacts/TARA-Link-E2E/`, `artifacts/TARA-Link-HA/`, `artifacts/TARA-Link-Load/rate-*.json`, `artifacts/TARA-Link-Soak/`.
- **Owner approval required before any Commit, Push, Merge, Tag, Production deployment, or L2 implementation.**
