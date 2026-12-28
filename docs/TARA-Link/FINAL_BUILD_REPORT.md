# Final Build and Verification Report - TARA Link RC (RC-10)

> Date: 2026-12-28
> Worktree: `C:\Projects\Tara-link-rc`, Branch `feature/tara-link-release-candidate`, base `12e4981`.
> All results below are actual local executions in the RC worktree unless explicitly marked Pending.

## 1. Build Commands and Results

| Step | Command | Actual Result |
| --- | --- | --- |
| Locked restore | `dotnet restore TARA.slnx --locked-mode` | **Success** (all projects restored, no package changes) |
| Release build | `dotnet build TARA.slnx -c Release --no-restore -v minimal` | **Success: 0 errors**; warnings (see §3) |
| Solution tests | `dotnet test TARA.slnx -c Release --no-build --verbosity minimal` | Unit **217 passed / 0 failed / 0 skipped**; Proxy **33 passed / 0 failed / 1 skipped**; PoC **3 passed / 0 failed / 2 skipped** |
| Frontend production build | `node node_modules/vite/bin/vite.js build` in `src/TARA.Console` | **Pass**; PWA precache **253 entries** |
| TypeScript SDK build/test | `tsc -p sdk/tara-link-js/tsconfig.json`; `node --test sdk/tara-link-js/test/client.test.mjs` | **tsc exit 0; 4 tests passed / 0 failed** (`dist/` ignored, no registry publish) |
| .NET SDK pack | performed by `scripts/New-TaraLinkReleasePackage.ps1` | **Success** (local nupkg under ignored artifacts, not published) |
| OpenAPI export | `scripts/Export-ManagementOpenApi.ps1` | **Pass**; snapshot unchanged vs current contract; unit OpenAPI contract/snapshot tests pass (part of 217) |
| EF pending model | `dotnet ef migrations has-pending-model-changes ...` | **No changes** since migration `20261228112531_RC_DistributedCoordination` |
| Dependency vulnerability scan | `dotnet list TARA.slnx package --vulnerable --include-transitive` | **Clean** — 21 projects report no vulnerable packages |
| License review | package list review + existing `DEPENDENCY_SECURITY_ASSESSMENT.md` | No new packages in RC/L4; no GPL/AGPL/SSPL package identifier observed in transitive list; existing approved dependency set unchanged. Full legal review remains organizational process. |
| Secret scan | `git grep` high-signal patterns (`PRIVATE KEY`, AWS/GitHub/Slack token patterns) excluding docs/tests/sandbox/dev placeholders | **No high-signal real secret pattern found**; 48 dev/test placeholder references intentionally remain (dev-only/test-only/pilot-only/change-me) |

### Test Run Stability Note (Actual, Not Hidden)

Three full `dotnet test TARA.slnx` runs were executed in RC:
- Run 1: Unit 216/217 — one failure `LinkL2QrAndBulkTests.Qr_render_png_svg_logo_templates_bulk_zip_and_permissions` (`DecodeQr` returned null under full parallel solution load); the test passed when run individually and in subsequent full runs.
- Run 2: Unit 216/217 — one failure `LinkL3HealthProbeTests.Probe_to_loopback_server_respects_private_allowlist_status_size_and_timeout` (100 ms loopback timeout race under CPU/parallel load returned success); the test passed individually and in the next full run.
- Run 3 (final): **all projects passed** — Unit **217/217**, Proxy 33+1skip, PoC 3+2skip.
These are pre-existing timing/parallel-sensitive tests, not skipped/deleted/relaxed in RC; RC added SQL LocalDB hosted-app tests that increase full-suite CPU contention. The flakiness is recorded as residual test-stability observation; no assertions were weakened. A controlled CI isolation or test margin adjustment is recommended before production gating.

## 2. Skipped Tests (Existing, Unchanged)

- `TARA.Tests.ProxyIntegration.ProxyHostRoutingTests.Placeholder_LiveSmokeInScript` — 1 skipped (pre-existing placeholder).
- `TARA.Poc.IntegrationTests.YarpProxyHealthTests.Placeholder_LiveSmokeInScript`; `...YarpProxyRoutingTests.Placeholder_LiveSmokeInScript` — 2 skipped (pre-existing placeholders).
- No test was skipped/deleted/disabled to pass RC; new tests all executed.

## 3. Build Warnings Audit (final no-incremental build: 18 unique warning lines; initial scan 27 included 3 in-scope warnings now fixed; no errors)

| Warning | Projects / Files | Root Cause | Severity | Recommended Resolution | Status |
| --- | --- | --- | --- | --- | --- |
| CS9113 Parameter `settings` unread | `TARA.Persistence/Links/LinkDomainService.cs` | Unused dependency parameter | Low | Removed parameter in RC | Resolved |
| CS8600 null literal to non-nullable | `TARA.Persistence/Links/LinkService.cs:1337` | Generic request nullability | Low | Null-forgiving on `object normalized = request!` | Resolved |
| CS8601 possible null assignment | `TARA.Common/Links/LinkQueryPolicy.cs:108` | Null query value assignment | Low | Skip null incoming query values | Resolved |
| xUnit2013 (12 occurrences) | `LinkL2ResolverProxyTests` (9), `ConfigurationPortabilityServiceTests` (1), `LinkL2InfrastructureTests` (2) | Assert.Equal for collection size / collection count | Informational (tests only) | Use Assert.Empty/Single; low priority, no functional risk | Open/Low (documented) |
| CA2014 stackalloc in loop | `DnsTxtResolverTests.cs:143` | Test helper stackalloc inside loop | Low (test) | Move stackalloc outside loop next test cleanup | Open/Low (documented) |
| CS0649 fields never assigned | `LinkRoutingEngineTests.cs:67,74` | Test context builder fields not assigned default | Informational (tests only) | Remove unused test helpers or assign defaults | Open/Info (documented) |
| NU1510 PackageReference will not be pruned (8 occurrences) | `TARA.Node.Agent`, `TARA.Runtime.Configuration`, `TARA.UnitTests` | Existing explicit package references in SDK-style projects (package pruning advice) | Informational / dependency governance | Do not remove/change without owner package approval; existing baseline refs retained | Open/Info (documented, no suppression) |

All security/runtime/nullability-affecting warnings inside TARA Link scope identified in RC were fixed without suppression. Remaining warnings are existing package-reference prune advisories and test-only analyzer/informational warnings, not suppressed; no package changes made without approval.

## 4. RC Migration / Schema

- New migration `20261228112531_RC_DistributedCoordination`: additive claim columns (`ClaimedBy`, `ClaimToken`, `ClaimedUntilUtc`) on Outbox/WebhookDeliveries/Notifications/ScheduledReports/Jobs; `links.WorkerLeases` table; `IX_Outbox_SentUtc_NextAttemptUtc`; filtered unique `IX_WebhookDeliveries_SubscriptionId_EventId` where replay null.
- Pending model check clean; idempotent SQL script generated into RC package by package script; no Production DB touched. Details: `FINAL_DATABASE_REVIEW.md`.

## 5. Pending Verification (Not Executed / Not Claimed)

- Real Staging HTTPS/TLS/DNS/trusted-proxy, real SQL Server 2022 migration/backup/restore/DR, real Redis/RabbitMQ/outbox broker, real RASA endpoint/contract, external webhook receivers/egress, multi-host HA/quota/worker load, 24h soak, independent security/accessibility review. See `KNOWN_LIMITATIONS.md` and `RELEASE_READINESS_REPORT.md`.
