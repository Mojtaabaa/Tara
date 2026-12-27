# Phase L1.1 Report — MVP Hardening, Operational Validation & Release Readiness

> Date: 2026-12-27 (UTC)  
> Product: TARA Link (L1 MVP)  
> Branch / commit: `main` / baseline `c9b8354` + uncommitted L1/L1.1 working-tree changes  
> Release disposition: **Conditional QA / Pilot readiness with Pending production validation; NOT approved for Production release or L2**  
> Scope guard: L2–L4 implementation was not started; no commits, pushes, merges, Production changes, or deletion of unrelated user changes were performed.

## 1. Executive Summary

Phase L1.1 hardened the L1 Link MVP across frontend UX, real browser E2E, SQL concurrency, multi-process HA/LKG behavior, DNS TXT verification, dependency security, bounded load testing, soak tooling, and release documentation.

Key outcomes (all actual, executed evidence):

- **Frontend hardening:** Restore, Purge (mandatory acknowledgement + `links.purge`), Duplicate, Show-deleted filter, explicit confirm dialogs, permission-aware controls, loading/error/validation/result notices, auto reload, and FA/EN × light/dark (RTL/LTR) states implemented in Vue 3/Vuetify 3.
- **Real browser E2E:** Playwright + installed system Chrome passed **3/3 tests** (`105,607 ms`), with 13 screenshots, real redirects/404/410, analytics visibility, Viewer 403, feature-flag-disabled UI, console/network error checks and mobile check. See `E2E_TEST_REPORT.md`.
- **Concurrency:** Real SQL Server LocalDB test suite passed **7/7** scenarios (custom/generated slug races, idempotency, ETag lost-update, tombstone/restore/purge race with analytics preservation, domain ownership cross-tenant/env). See `CONCURRENCY_TEST_REPORT.md`.
- **HA lab:** Real Management API + SQL LocalDB + **two independent Proxy Host processes** with Node Agent sync passed all 15 steps: publish/update/rollback propagation, control-plane outage serving from LKG, node failure/restart, node restart from LKG while control plane down, corrupt snapshot rejection with last-known-good retention. See `HA_VALIDATION_REPORT.md`.
- **DNS/TLS:** Custom DNS TXT resolver hardened (UDP timeout, TCP fallback on TC, rcode/status mapping, split/multiple TXT, min TTL, IDN, response ID checks) with **9 resolver tests + 2 DNS API tests passing**; domain verification state machine tests passing. Real production DNS/TLS validation is **Pending** (no production domain/TLS endpoint in this environment) with script + runbook provided. See `DNS_TLS_VALIDATION_REPORT.md`.
- **Dependency security:** Authorized upgrades applied — `System.Security.Cryptography.Pkcs` 9.0.21 and OpenTelemetry 1.15.x family; runtime projects scan clean. Remaining test-only `Microsoft.AspNetCore.WebUtilities 2.3.0` moderate advisory documented as requiring approval/scheduling. See `SECURITY_REVALIDATION_REPORT.md` and updated `DEPENDENCY_SECURITY_ASSESSMENT.md`.
- **Performance / soak:** Local bounded load profiles passed with 0 failures (`c=50`: 23,524 req, 1,565.95 req/s, p95 54.59 ms; `c=100`: 31,813 req, 1,587.62 req/s, p95 94.59 ms). Soak harness implemented and validated for 30 s only; **24 h soak and high-scale 500/1000 RPS load remain Pending**. See `PERFORMANCE_TEST_REPORT.md`, `SOAK_TEST_REPORT.md`.
- **Tests / build:** Final run — `dotnet build TARA.slnx -c Release` success; `TARA.UnitTests 160 passed / 0 failed / 0 skipped`; `TARA.Proxy.IntegrationTests 8 passed / 1 skipped`; `TARA.Poc.IntegrationTests 3 passed / 2 skipped`; Console `npm.cmd run build` success; OpenAPI snapshot re-exported.

No Production release recommendation is made yet: completion of real DNS/TLS validation, 24 h soak, high-scale/production-like load, security residual acceptance, and explicit approval are required.

## 2. Backlog Items Registered in L1.1

| Work Item | Status | Summary |
| --- | --- | --- |
| `LINK-L1-HARDEN-001` | Done | Frontend Restore/Purge/Duplicate/filter/confirmations/loading/errors/permission-aware/4 states/i18n |
| `LINK-L1-HARDEN-002` | Done | Real browser Playwright E2E with Chrome, artifacts, diagnostics, responsive/RTL checks |
| `LINK-L1-HARDEN-003` | Done | Real SQL LocalDB concurrency suite + security isolation regression tests |
| `LINK-L1-HARDEN-004` | Done | Multi-process HA lab (2 proxies + Node Agent + SQL LocalDB + LKG/outage/rollback/invalid snapshot) |
| `LINK-L1-HARDEN-005` | Done | DNS TXT resolver hardening + domain verification failure/replay/expiry state machine |
| `LINK-L1-HARDEN-006` | Done | Authorized dependency upgrades and vulnerability scan revalidation |
| `LINK-L1-HARDEN-007` | Partial | Local bounded load scripts/profiles executed; high-scale 500/1000 RPS & production-like load Pending |
| `LINK-L1-HARDEN-008` | Pending | Soak harness validated; 24 h soak execution Pending |
| `LINK-L1-HARDEN-009` | Pending | Real production DNS/TXT + TLS certificate validation Pending |
| `LINK-L1-HARDEN-010` | Done (residual risks pending approval) | Security revalidation report + new security regression tests |
| `LINK-L1-HARDEN-011` | Done | Dependency assessment, deployment guide, operations runbook, backlog/acceptance updates |
| `LINK-L1-HARDEN-012` | Done | Release checklist, phase report, evidence index (awaiting approval) |

## 3. Implementation Details

### 3.1 Frontend Hardening

Files: `src/TARA.Console/src/pages/links/list.vue`, `[id].vue`, `create.vue`, `domains.vue`, `categories.vue`, `tags.vue`, `settings.vue`, `components/links/LinkForm.vue`, `stores/linkCapabilities.ts`, `composables/useTaraNavItems.ts`, `locales/en.json`, `locales/fa.json`, `@layouts/...` integration.

- Link list/detail actions: Restore, Purge, Duplicate, Enable/Disable, Delete, Edit.
- Confirmation dialogs for destructive/sensitive actions; Purge confirm button disabled until the irreversible acknowledgement checkbox is checked; permission `links.purge` required for Purge UI and backend policy.
- Show-deleted (`onlyDeleted`) filter, search, status/domain filters, pagination, auto reload after mutations.
- Result/error/validation notices, loading/busy states, copy-to-clipboard with success/error notices.
- Permission-aware navigation/actions using capabilities store; Viewer hides Create/Settings and gets permission-denied guard on create route; backend 403 enforced.
- Four UI states verified in browser: FA RTL light/dark, EN LTR light/dark; URL/slug remains LTR/ASCII; responsive mobile check.
- Locale fixes: escaped Vuetify/i18n special tokens (`admin{'@'}tara.local`, `/api/*`) to prevent message compilation console errors; added missing `links.common.search`, `links.domains.tls`, and L1.1 action/confirmation strings.

### 3.2 E2E Harness

Files: `src/TARA.Console/playwright.config.ts`, `src/TARA.Console/e2e/link-l1.spec.ts`, `scripts/Run-TaraLinkL1E2E.ps1`, `scripts/e2e-link-destination-server.mjs`, `src/TARA.Console/package.json` (devDependency `@playwright/test@1.66.1`).

- Playwright browser download was blocked by CDN HTTP 403; used installed system Chrome `channel: 'chrome'` (147.0.7727.139), approved workaround.
- Harness creates isolated temp sandbox appsettings and starts real built Management API/Proxy DLLs, destination server and Vite Console; cleans processes/ports/temp files.
- Diagnostics capture console errors, page errors, failed requests, 5xx responses; 404/410 console resource errors are whitelisted because tests intentionally visit missing/disabled links.
- Artifacts: `artifacts/TARA-Link-E2E/e2e-results.json`, logs, 13 screenshots, `publish-1.json`, `final-lkg`.

### 3.3 Concurrency & Persistence

Files: `tests/TARA.UnitTests/Links/LinkConcurrencyTests.cs`, `src/ControlPlane/TARA.Persistence/Links/LinkService.cs`, related domain/link services.

- Real SQL LocalDB per fixture; EF migrations; parallel HTTP requests through real DI/controllers.
- Per-idempotency-key semaphore in `LinkService.CreateAsync`; DB unique indexes remain final authority; failed tracked entity changes cleared on concurrency/unique errors to avoid audit middleware rethrow.
- 7 tests cover custom slug race (20), generated slug race (50), same idempotency key replay (20), same key different payload (20), same-ETag update race (2), tombstone/restore/purge/recreate race with analytics preservation, cross-tenant/env domain host conflict.
- Security regression added: cross-environment GET/PUT/DELETE -> 404; Viewer purge -> 403; node ETag version regression; spoofed forwarded-host proxy test.

### 3.4 HA / LKG / Node Agent Hardening

Files: `scripts/Run-TaraLinkL1HaLab.ps1`, `src/Shared/TARA.Common/IO/AtomicFile.cs`, `src/DataPlane/TARA.Node.Agent/NodeManagementClient.cs`, `src/DataPlane/TARA.LinkResolver/LinkResolverPolicyProvider.cs`, `src/DataPlane/TARA.Runtime.Configuration/LkgSnapshotLoader.cs`, `src/ControlPlane/TARA.Persistence/Nodes/ProxyNodeSyncService.cs`, `src/ControlPlane/TARA.Persistence/Links/LinkSnapshotCompiler.cs`, `src/ControlPlane/TARA.Application/Snapshots/{LkgSnapshotWriter,GatewayLkgWriter}.cs`, `src/Shared/TARA.Common/Sandbox/TaraSandboxConfigurationExtensions.cs`.

- Real multi-process lab with SQL LocalDB DB, deterministic second node row, separate sandbox roots per proxy, Node Agent poll 5 s, publish/rollback versions 1–4.
- Fixed Node snapshot ETag to include version (`"<version>-<sha256>"`) so link-only publishes and rollbacks propagate to agents (previously 304 kept stale links).
- Fixed Agent ETag commit after successful LKG write + ack; creates LKG directory before watcher; atomic writes with retries and shared-delete reads.
- Fixed sandbox configuration precedence so environment variables override sandbox JSON (standard deployment behavior).
- Verified LKG consistency (`links.json` version == `active.json` version == published snapshot version) after each propagation; validator rejected tampered checksum and retained previous valid version.

### 3.5 DNS TXT / Domain Verification

Files: `src/ControlPlane/TARA.Persistence/Links/DnsTxtResolver.cs`, `src/ControlPlane/TARA.Persistence/Links/LinkDomainService.cs`, `src/ControlPlane/TARA.Persistence/Properties/AssemblyInfo.cs` (`InternalsVisibleTo` for tests), `tests/TARA.UnitTests/Links/DnsTxtResolverTests.cs`, `tests/TARA.UnitTests/Links/LinkApiIntegrationTests.cs`.

- Resolver statuses/behavior: `Ok`, `NoData`, `NotFound`, `Timeout`, `TemporaryFailure`, `Truncated`, `Error`; UDP timeout, TCP fallback on TC, multiple/split TXT, min TTL, IDN Punycode with underscore, response ID match, RCODE mapping.
- Verification domain state: failure status recorded in `DnsStatus`, no auto-verify, expired challenge marked `Expired` + new token, verified recheck reuses original token, mismatch keeps previous pending token, expired records filtered.
- Cross-tenant/environment host uniqueness enforced (tests pass).

### 3.6 Dependency Security

Files: `Directory.Packages.props`, `src/ControlPlane/TARA.Persistence/TARA.Persistence.csproj`, lock files (`packages.lock.json` across affected projects).

- Upgraded `System.Security.Cryptography.Pkcs` from transitive 9.0.4 to direct 9.0.21.
- Upgraded OpenTelemetry: `Extensions.Hosting` 1.15.3, `Instrumentation.AspNetCore` 1.15.2, `Instrumentation.Http` 1.15.1, `Instrumentation.Runtime` 1.15.1, `Exporter.OpenTelemetryProtocol` 1.15.3, `Exporter.Prometheus.AspNetCore` 1.15.3-beta.1.
- Scan result: no vulnerable packages in runtime projects; `TARA.UnitTests` only retains `Microsoft.AspNetCore.WebUtilities 2.3.0` moderate `GHSA-6527-9fp8-r4x6` (outside initially authorized upgrade list; approval required to remediate by adding/upgrading package).
- `dotnet restore TARA.slnx --force-evaluate` succeeded; lock files updated.

### 3.7 Load & Soak Tooling

Files: `scripts/link-load-client.mjs`, `scripts/Run-TaraLinkL1LoadTest.ps1`, `scripts/Run-TaraLinkL1Soak.ps1`, `scripts/Validate-TaraLinkDnsTls.ps1`.

- Node load client: keep-alive HTTP/1.1, warmup + measured window, per-request latency percentiles, status/error counts, JSON artifact; exits non-zero on failures.
- Load results as in `PERFORMANCE_TEST_REPORT.md`; local loopback only, rate limit/analytics disabled.
- Soak runner: 24 h default, periodic health/redirect/API probes and RSS, JSONL observations; 30 s validation only (4 samples, 0 failed, max redirect 41.75 ms, max API latency 50.61 ms, Proxy RSS 104.5 MB, API RSS 137.8 MB).
- DNS/TLS validator: TXT `_tara-link.<domain>`, A/CNAME, TLS handshake/cert expiry/chain/hostname, HTTPS status, JSON output; skips validated for syntax smoke only, no live production target tested.

## 4. Verification Results (Actual)

| Check | Command | Actual Result |
| --- | --- | --- |
| Solution build | `dotnet build TARA.slnx -c Release --no-restore` | Success (exit 0) |
| Full tests | `dotnet test TARA.slnx -c Release --no-build --verbosity minimal` | Unit 160 passed/0 failed/0 skipped; Proxy 8 passed/1 skipped; Poc 3 passed/2 skipped |
| Console build | `npm.cmd run build` (in `src/TARA.Console`) | Success (exit 0; PWA precache 219 entries) |
| OpenAPI export | `scripts/Export-ManagementOpenApi.ps1` | Success; `docs/API/management-openapi.v1.json` updated |
| E2E | `scripts/Run-TaraLinkL1E2E.ps1 -SkipBuild` | 3 passed (1.8 min); `expected=3`, `unexpected=0`, `flaky=0` |
| HA lab | `scripts/Run-TaraLinkL1HaLab.ps1 -SkipBuild` | All 15 steps PASS; summary JSON `result=Passed` |
| Load c=50 | `Run-TaraLinkL1LoadTest.ps1 -SkipBuild -Concurrency 50 -DurationSeconds 15 -WarmupSeconds 2` | 23,524/23,524 success, 0 failed, 1,565.95 req/s, p95 54.59 ms |
| Load c=100 | `Run-TaraLinkL1LoadTest.ps1 -SkipBuild -Concurrency 100 -DurationSeconds 20 -WarmupSeconds 2` | 31,813/31,813 success, 0 failed, 1,587.62 req/s, p95 94.59 ms |
| Soak harness validation | `Run-TaraLinkL1Soak.ps1 -SkipBuild -Minutes 0.5 -SampleSeconds 10` | 4 samples, 0 failed (30 s only; NOT 24 h soak) |
| Vulnerability scan | `dotnet list TARA.slnx package --vulnerable --include-transitive` | Runtime projects clean; test-only WebUtilities 2.3.0 advisory remains |

Note: skipped proxy/poc tests are pre-existing live-Kestrel placeholder tests (`Placeholder_LiveSmokeInScript`), not Link failures. No unrun load/soak/DNS/TLS result is claimed as executed.

## 5. Defects Found and Fixed in L1.1

1. ETag response property casing (`eTag` vs `etag`) broke Console If-Match update flow -> fixed contract `[JsonPropertyName("etag")]`; E2E edit/publish passes.
2. Link menu navigation used path strings; group did not render correctly under layout -> named route objects.
3. i18n message compilation errors from `@` and `{**catch-all}` in locales -> escaped/rewritten; E2E console clean.
4. `UnauthorizedAccessException` on atomic LKG/snapshot replace while proxy reader active -> `AtomicFile` unique temp + retry + reader share delete.
5. Node snapshot ETag did not change on link-only publishes -> ETag includes version; regression test.
6. Node Agent cached ETag before apply success -> commit after LKG write + ack.
7. LKG watcher skipped when `lkg` directory absent at startup -> create directory before watcher.
8. Sandbox JSON overrode environment variables -> re-apply environment variables after JSON (standard precedence).
9. DNS failure states could mislead verification/token handling -> normalized statuses and state machine tests.
10. HA lab setup issue: Management publish writes LKG under `TARA_SANDBOX_ROOT/TARA.Proxy.Host`, so isolated temp mgmt root now includes proxy appsettings (`Run-TaraLinkL1HaLab.ps1` fixed; no production impact).
11. Playwright browser CDN 403 -> system Chrome channel; E2E harness cleans isolated config/processes.

## 6. Changed Files (Summary)

New L1.1 source/test/tooling files:

- `src/Shared/TARA.Common/IO/AtomicFile.cs`
- `src/ControlPlane/TARA.Persistence/Properties/AssemblyInfo.cs`
- `tests/TARA.UnitTests/Links/DnsTxtResolverTests.cs`
- `tests/TARA.UnitTests/Links/LinkConcurrencyTests.cs`
- `src/TARA.Console/playwright.config.ts`, `src/TARA.Console/e2e/link-l1.spec.ts`
- `scripts/Run-TaraLinkL1E2E.ps1`, `scripts/e2e-link-destination-server.mjs`
- `scripts/Run-TaraLinkL1HaLab.ps1`
- `scripts/Run-TaraLinkL1LoadTest.ps1`, `scripts/link-load-client.mjs`
- `scripts/Run-TaraLinkL1Soak.ps1`
- `scripts/Validate-TaraLinkDnsTls.ps1`
- `docs/TARA-Link/{PHASE_L1_1_REPORT,MVP_RELEASE_CHECKLIST,E2E_TEST_REPORT,CONCURRENCY_TEST_REPORT,HA_VALIDATION_REPORT,DNS_TLS_VALIDATION_REPORT,PERFORMANCE_TEST_REPORT,SOAK_TEST_REPORT,SECURITY_REVALIDATION_REPORT}.md`

Modified L1.1 files (in addition to existing L1 working-tree changes):

- `src/Shared/TARA.Common/Sandbox/TaraSandboxConfigurationExtensions.cs`
- `src/Shared/TARA.Contracts/Links/LinkContracts.cs` (etag serialization)
- `src/ControlPlane/TARA.Persistence/Links/{DnsTxtResolver,LinkDomainService,LinkService,LinkSnapshotCompiler}.cs`
- `src/ControlPlane/TARA.Persistence/Nodes/ProxyNodeSyncService.cs`
- `src/ControlPlane/TARA.Application/Snapshots/{LkgSnapshotWriter,GatewayLkgWriter}.cs`
- `src/DataPlane/TARA.Node.Agent/NodeManagementClient.cs`
- `src/DataPlane/TARA.LinkResolver/LinkResolverPolicyProvider.cs`
- `src/DataPlane/TARA.Runtime.Configuration/LkgSnapshotLoader.cs`
- `src/TARA.Console/src/pages/links/*`, `src/TARA.Console/src/components/links/LinkForm.vue`, `src/TARA.Console/src/stores/linkCapabilities.ts`, `src/TARA.Console/src/composables/useTaraNavItems.ts`, `src/TARA.Console/src/locales/{en,fa}.json`
- `Directory.Packages.props`, `src/ControlPlane/TARA.Persistence/TARA.Persistence.csproj`, affected `packages.lock.json`, `src/TARA.Console/package.json`, `package-lock.json`
- `tests/TARA.UnitTests/Links/LinkApiIntegrationTests.cs`, `tests/TARA.UnitTests/Nodes/NodeSyncApiTests.cs`, `tests/TARA.Proxy.IntegrationTests/Links/LinkResolverProxyTests.cs`
- `docs/API/management-openapi.v1.json`, and updated docs listed in section 8.

Working tree also contains pre-existing user modifications (Intelligence/Console/etc.) and L1 baseline changes that were preserved; generated `sandbox/TARA.Proxy.Host/lkg` test artifacts should not be committed (restore tracked LKG files and remove untracked `links.json` before commit).

## 7. Known Issues / Pending / Risks

1. **Real production DNS/TLS validation Pending** (no production domain/TLS binding available here); script/runbook ready. Not to be marked Passed without artifacts.
2. **24 h soak Pending**; 30 s harness validation is not a soak result.
3. **High-scale / production-like load Pending**: no k6 installed; only local loopback c=50/100 (~1.59k req/s) measured; 500/1000 RPS, TLS/WAN/HA and analytics-enabled load not executed.
4. **Rate limiter limitations:** `InMemoryLinkRateLimiter` is per-node, fixed-window, resets on restart, cluster limit scales with nodes; not distributed. Must not be described as distributed. Redis is forbidden in L1 hot path and remains L2 with approval.
5. **Client IP behind IIS/VIP:** forwarded headers are stripped from all clients and no trusted proxies/networks are configured; `RemoteIpAddress` is the direct peer. Per-client rate limit/analytics visitor key may see proxy address behind IIS/VIP. Trusted-proxy allowlist design requires approval.
6. **Test-only vulnerable package:** `Microsoft.AspNetCore.WebUtilities 2.3.0` (GHSA-6527-9fp8-r4x6, Moderate) in `TARA.UnitTests`; remediation requires a package change outside original authorization, so Pending approval/risk acceptance.
7. **Custom DNS resolver limitations:** no EDNS/DNSSEC/DoH; managed resolver recommended for L2.
8. **Automation gaps:** no automated axe/WCAG/keyboard audit; no independent penetration test/DAST; HA lab is single-host loopback, not multi-host network partition; LocalDB single instance.
9. **OpenAPI response schemas:** Link controller responses currently return `IActionResult` without full typed response metadata, so generated OpenAPI documents request schemas and paths but not every response DTO (e.g. `LinkDto`); request schema coverage was updated. Improving response schemas may be considered later without breaking APIs.
10. **Feature flags unchanged:** `Tara:Link:Enabled` and `Tara:Link:ResolverEnabled` remain default off in Production; sandbox Development remains enabled for L1 testing as before.

## 8. Documentation Updated

New: `PHASE_L1_1_REPORT.md`, `MVP_RELEASE_CHECKLIST.md`, `E2E_TEST_REPORT.md`, `CONCURRENCY_TEST_REPORT.md`, `HA_VALIDATION_REPORT.md`, `DNS_TLS_VALIDATION_REPORT.md`, `PERFORMANCE_TEST_REPORT.md`, `SOAK_TEST_REPORT.md`, `SECURITY_REVALIDATION_REPORT.md`.

Updated existing: `DEPENDENCY_SECURITY_ASSESSMENT.md`, `ACCEPTANCE_CRITERIA.md`, `PRODUCT_BACKLOG.md`, `DEPLOYMENT_GUIDE.md`, `OPERATIONS_RUNBOOK.md`, `CHANGELOG.md` (L1.1 entry), `TEST_PLAN.md` (L1.1 test references).

## 9. Rollback Plan

- L1.1 source changes are uncommitted and separable in `git status`; do not reset user changes. Review diff and commit on a dedicated branch/topic as approved.
- Runtime rollback for L1 remains feature flags `Tara:Link:Enabled=false` and `Tara:Link:ResolverEnabled=false` + restart; resolver health/readiness reports healthy when disabled (no links served) and management endpoints return 404.
- Database migration `20261227124409_P10_LinkManagement` is additive; rollback keeps schema (or restore pre-deploy backup) and disables flag. LKG files are ignored by resolver when flag disabled; invalid LKG rejected and last valid state retained.
- Dependency upgrade rollback: revert `Directory.Packages.props`/csproj/lock changes and restore previous package versions; note Pkcs/OTel HIGH/MODERATE advisories return if rolled back — security approval needed.

## 10. Decisions Requested / Waiting for Approval

1. Approve L1.1 report and accept/park the Pending production gates (DNS/TLS, 24 h soak, high-scale load) before any release action.
2. Decide on rate limiter/trusted-proxy design (keep per-node L1 limitation vs implement/approve L2 Redis or trusted proxy).
3. Approve or schedule remediation for test-only `Microsoft.AspNetCore.WebUtilities 2.3.0` advisory (new package change).
4. Approve real DNS/TLS validation window/environment and 24 h soak window in staging/pilot.
5. Explicit approval required before any commit/push/merge, Production deployment, Release sign-off, or L2 implementation.
