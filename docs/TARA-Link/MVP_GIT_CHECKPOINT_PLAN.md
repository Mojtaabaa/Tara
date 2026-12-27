# MVP Git Checkpoint Plan — TARA Link

> Date: 2026-12-27  
> Repository: `C:\Projects\Tara`, branch `main`, HEAD `c9b8354`  
> Current working tree: **68 modified tracked files + 133 untracked files (201 paths, including this acceptance/plan documentation set); all changes are uncommitted.**  
> **This document is a report/plan only. No `git add`, commit, push, merge, tag, reset, clean, or discard was executed. Owner approval is required for any Git action.**

## 1. Checkpoint Objective & Rules

- Create an independent, recoverable **MVP Git Checkpoint** containing TARA Link L0/L1/L1.1/L1.2 development changes and required shared infrastructure/security/dependency/test/docs changes.
- Keep pre-existing user changes (Intelligence/Console) out of Link checkpoint commits unless the owner explicitly coordinates them.
- Never `git add` a whole overlapping file without hunk/content review.
- Do not commit generated artifacts, screenshots, test logs, temporary files, secrets, local environment files, or hardware-specific results outside repository policy.
- Suggested checkpoint branch (after approval): create a dedicated branch from the approved baseline (e.g. `checkpoint/tara-link-mvp-l1` or policy-approved name) and commit in the plan below; tag/push only with separate explicit approval.
- After checkpoint approval, L2 development uses a separate branch and must not mix with MVP operational validation branch/release artifacts.

## 2. Exact Working Tree Separation

### 2.1 TARA Link MVP — Include in Checkpoint

#### Modified tracked files (excluding user/overlap/local-config listed below)

**Root / solution / dependencies**

- `TARA.slnx` — adds `TARA.LinkResolver` project.
- `Directory.Packages.props` — OpenTelemetry 1.15.x, `System.Security.Cryptography.Pkcs` 9.0.21, removal of obsolete `Microsoft.AspNetCore.Http` 2.3.0 central version.
- `src/ControlPlane/TARA.Persistence/TARA.Persistence.csproj` — direct Pkcs reference.
- `src/ControlPlane/TARA.Persistence/packages.lock.json`
- `src/ControlPlane/TARA.Management.API/packages.lock.json`
- `src/DataPlane/TARA.Proxy.Host/packages.lock.json`
- `src/Observability/TARA.Telemetry/packages.lock.json`
- `tests/TARA.UnitTests/packages.lock.json`
- `tests/TARA.Proxy.IntegrationTests/packages.lock.json`
- `tests/TARA.UnitTests/TARA.UnitTests.csproj` — FrameworkReference ASP.NET Core replaces obsolete Http 2.3.0; LinkResolver project reference.
- `src/TARA.Console/package.json`, `src/TARA.Console/package-lock.json` — Playwright dev dependency (approved E2E infra).

**Control Plane / Persistence / Management API**

- `src/ControlPlane/TARA.Application/Snapshots/GatewayLkgWriter.cs`
- `src/ControlPlane/TARA.Application/Snapshots/LkgSnapshotWriter.cs`
- `src/ControlPlane/TARA.Persistence/DependencyInjection.cs`
- `src/ControlPlane/TARA.Persistence/TaraDbContext.cs`
- `src/ControlPlane/TARA.Persistence/Migrations/TaraDbContextModelSnapshot.cs`
- `src/ControlPlane/TARA.Persistence/Nodes/ProxyNodeSyncService.cs`
- `src/ControlPlane/TARA.Persistence/Snapshots/SnapshotPublishPlanner.cs`
- `src/ControlPlane/TARA.Persistence/Snapshots/SnapshotPublishService.cs`
- `src/ControlPlane/TARA.Persistence/Stores/ActivityLogWriter.cs`
- `src/ControlPlane/TARA.Persistence/Stores/ErrorLogWriter.cs`
- `src/ControlPlane/TARA.Management.API/Program.cs`
- `src/ControlPlane/TARA.Management.API/Controllers/EnvironmentsController.cs`
- `src/ControlPlane/TARA.Management.API/Controllers/GatewayTenantsController.cs`
- `src/ControlPlane/TARA.Management.API/Controllers/NodeSyncController.cs`
- `src/ControlPlane/TARA.Management.API/Controllers/PublishController.cs`
- `src/ControlPlane/TARA.Management.API/Security/ActivityLoggingMiddleware.cs`
- `src/ControlPlane/TARA.Management.API/Security/AuditLoggingMiddleware.cs`
- `src/ControlPlane/TARA.Management.API/Security/ExceptionLoggingMiddleware.cs`
- `src/ControlPlane/TARA.Management.API/Security/JwtTokenService.cs`
- `src/ControlPlane/TARA.Management.API/Security/OidcRoleMapper.cs`
- `src/ControlPlane/TARA.Management.API/Security/TaraAuthExtensions.cs`

**Data Plane / shared infrastructure / telemetry / contracts**

- `src/DataPlane/TARA.Gateway/TaraGatewayPolicyProvider.cs`
- `src/DataPlane/TARA.Node.Agent/NodeManagementClient.cs`
- `src/DataPlane/TARA.Proxy.Host/Program.cs`
- `src/DataPlane/TARA.Proxy.Host/TARA.Proxy.Host.csproj` — links `TARA.LinkResolver`.
- `src/DataPlane/TARA.Runtime.Configuration/LkgSnapshotLoader.cs`
- `src/DataPlane/TARA.Runtime.Configuration/TaraForwardedHeadersExtensions.cs`
- `src/DataPlane/TARA.Runtime.Configuration/TaraProxyConfigProvider.cs`
- `src/DataPlane/TARA.Runtime.Configuration/TaraRuntimeConfigurationExtensions.cs`
- `src/Shared/TARA.Common/Sandbox/TaraSandboxConfigurationExtensions.cs`
- `src/Shared/TARA.Common/Snapshots/LkgPaths.cs`
- `src/Shared/TARA.Contracts/Security/TaraClaimTypes.cs`
- `src/Shared/TARA.Contracts/Security/TaraRoles.cs`
- `src/Observability/TARA.Telemetry/TaraMeters.cs`
- `src/Observability/TARA.Telemetry/TaraTelemetryExtensions.cs`

**Console (non-overlap)**

- `src/TARA.Console/src/stores/auth.ts`
- `src/TARA.Console/auto-imports.d.ts` (generated; verify diff contains only Link additions after user changes resolved)
- `src/TARA.Console/components.d.ts` (LinkForm addition verified; recheck after final build)
- `src/TARA.Console/typed-router.d.ts` (Link routes addition; verify after final build)

**OpenAPI/docs/root docs (include; see also docs group)**

- `docs/API/management-openapi.v1.json`
- `docs/Contracts/openapi.yaml`
- `docs/README.md`

#### New/untracked source, tests, scripts, docs

- `docs/TARA-Link/**` — entire directory including L0/L1/L1.1/L1.2 docs, ADR/ (12 files), acceptance/backlog/L2 planning docs (all untracked).
- `scripts/Run-TaraLinkL1E2E.ps1`
- `scripts/Run-TaraLinkL1HaLab.ps1`
- `scripts/Run-TaraLinkL1LoadTest.ps1`
- `scripts/Run-TaraLinkL1RateTest.ps1`
- `scripts/Run-TaraLinkL1Soak.ps1`
- `scripts/Validate-TaraLinkDnsTls.ps1`
- `scripts/e2e-link-destination-server.mjs`
- `scripts/link-load-client.mjs`
- `scripts/link-constant-rate-client.mjs`
- `src/DataPlane/TARA.LinkResolver/` — `LinkEventSink.cs`, `LinkMetrics.cs`, `LinkRateLimiter.cs`, `LinkResolverMiddleware.cs`, `LinkResolverOptions.cs`, `LinkResolverPolicyProvider.cs`, `TARA.LinkResolver.csproj`, `TaraLinkResolverExtensions.cs`, `packages.lock.json` (exclude bin/obj).
- `src/DataPlane/TARA.Runtime.Configuration/TaraForwardedHeadersPolicy.cs`
- `src/ControlPlane/TARA.Management.API/Links/` — `LinkAnalyticsRetentionHostedService.cs`, `LinkApiRateLimitFilter.cs`, `LinkControllerBase.cs`, `LinkControllers.cs`, `LinkFeatureGate.cs`.
- `src/ControlPlane/TARA.Management.API/OpenApi/TaraLinkOpenApiOperationTransformer.cs`
- `src/ControlPlane/TARA.Management.API/Security/LinkControllerScope.cs`, `LinkPermissionAuthorizationHandler.cs`
- `src/ControlPlane/TARA.Persistence/Entities/LinkRecords.cs`
- `src/ControlPlane/TARA.Persistence/Links/` — `DnsTxtResolver.cs`, `LinkAnalyticsService.cs`, `LinkDomainService.cs`, `LinkService.cs`, `LinkSettingsService.cs`, `LinkSnapshotCompiler.cs`, `LinkSupport.cs`, `LinkTaxonomyService.cs`.
- `src/ControlPlane/TARA.Persistence/Migrations/20261227124409_P10_LinkManagement.cs`, `20261227124409_P10_LinkManagement.Designer.cs`
- `src/ControlPlane/TARA.Persistence/Properties/AssemblyInfo.cs`
- `src/Shared/TARA.Common/IO/AtomicFile.cs`
- `src/Shared/TARA.Common/Links/` — `LinkQueryPolicy.cs`, `LinkSlugRules.cs`, `LinkUrlRules.cs`.
- `src/Shared/TARA.Common/Security/SensitiveDataRedactor.cs`
- `src/Shared/TARA.Common/Snapshots/LinkLkgPaths.cs`
- `src/Shared/TARA.Contracts/Links/` — `LinkContracts.cs`, `LinkEvents.cs`, `LinkSnapshotContracts.cs`.
- `src/Shared/TARA.Contracts/Security/TaraPermissions.cs`
- `src/TARA.Console/e2e/link-l1.spec.ts`
- `src/TARA.Console/playwright.config.ts`
- `src/TARA.Console/src/components/links/LinkForm.vue`
- `src/TARA.Console/src/pages/links/` — `[id].vue`, `analytics.vue`, `categories.vue`, `create.vue`, `domains.vue`, `edit.vue`, `index.vue`, `list.vue`, `settings.vue`, `tags.vue`.
- `src/TARA.Console/src/stores/linkCapabilities.ts`
- `tests/TARA.Proxy.IntegrationTests/Links/LinkResolverProxyTests.cs`
- `tests/TARA.Proxy.IntegrationTests/Security/TaraForwardedHeadersTests.cs`
- `tests/TARA.Proxy.IntegrationTests/Snapshots/LkgSnapshotLoaderTests.cs`
- `tests/TARA.UnitTests/Links/` — `DnsTxtResolverTests.cs`, `LinkApiFixture.cs`, `LinkApiIntegrationTests.cs`, `LinkConcurrencyTests.cs`, `LinkFeatureDisabledTests.cs`, `LinkRulesTests.cs`, `LinkSnapshotTests.cs`.
- `tests/TARA.UnitTests/Security/SensitiveDataLoggingIntegrationTests.cs`, `SensitiveDataRedactorTests.cs`
- Modified tests:
  - `tests/TARA.UnitTests/ManagementApi/ManagementOpenApiDocumentTests.cs`
  - `tests/TARA.UnitTests/Nodes/NodeSyncApiTests.cs`

### 2.2 Pre-existing User Changes — DO NOT Include in Link Checkpoint

- `src/Shared/TARA.Contracts/Intelligence/IntelligenceContracts.cs`
- `src/Shared/TARA.Intelligence/CapacitySuggestionEngine.cs`
- `src/TARA.Console/src/pages/intelligence.vue`
- `src/TARA.Console/src/pages/clusters.vue`
- `src/TARA.Console/src/components/TaraPublishPanel.vue`
- `src/TARA.Console/src/components/tara/TaraPagination.vue`
- `src/TARA.Console/src/@core/scss/base/_components.scss`
- `src/TARA.Console/src/composables/useCapacitySuggestionI18n.ts` (untracked)
- User-authored locale keys inside `src/TARA.Console/src/locales/en.json` and `fa.json` (observed `publish.flowHintLtr`, `publish.flowHintRtl`/related user wording); do not include these hunks in Link commit.

### 2.3 Overlapping / Mixed Files — Hunk-Level Review Required (Do NOT Blindly Stage)

| File | Overlap | Required action |
| --- | --- | --- |
| `src/TARA.Console/src/locales/en.json` | Link `links.*`/menu strings + user `publish.flowHint*` (and possible user wording) | Review diff hunk-by-hunk; split using `git add -p` or let user commit their keys first; stage only Link-owned hunks. Do not stage whole file blindly. |
| `src/TARA.Console/src/locales/fa.json` | Same as `en.json`; RTL user keys + Link keys | Same hunk-level split/coordinate with user. |
| `src/TARA.Console/src/composables/useTaraNavItems.ts` | Link menu/capabilities integration + shared Console navigation/tenant filter behavior | Review hunks with Console/Intelligence owner; Stage only Link integration hunks or commit jointly after explicit owner approval. |
| `src/TARA.Console/auto-imports.d.ts`, `components.d.ts`, `typed-router.d.ts` | Build-generated typing for Link additions; may also reflect user pages/components | Commit user work first then rebuild; verify generated diff includes only Link entries before staging. |
| `sandbox/TARA.Management.API/appsettings.Development.json` | Local/dev configuration (`Tara:Link` enabled dev settings + formatting changes) | **Local configuration — conditional.** Prefer excluding from MVP checkpoint; if repository dev scripts require `Tara.Link` section (E2E/HA/rate scripts mutate it), include only a minimal reviewed dev-only Link block (no secrets) after owner approval; do not stage full file with unrelated reformat. |
| `sandbox/TARA.Proxy.Host/appsettings.Development.json` | Local/dev configuration (`Tara:Link` defaults + whole-file PowerShell JSON reformat) | Same conditional rule; exclude full-file formatting churn; if needed, produce minimal Link-only dev block in separate reviewed commit/config change. |

### 2.4 Never Commit (Excluded Generated/Test/Secret/Local Data)

- `artifacts/**` (ignored): E2E screenshots/reports/traces, HA logs/summary, load/rate JSON/logs, soak observations/summaries, `artifacts/e2e-run.out`, `ha-run.out`, `rate-*.out`, install/update packages.
- `src/TARA.Console/dist/`, `node_modules/`, `bin/`, `obj/`.
- `sandbox/TARA.Proxy.Host/lkg/` generated test state: tracked `active.json`/`snapshot.json` were restored to HEAD; untracked `links.json`, `snapshot.v1.json`, `snapshot.v2.json` removed. Do not commit generated LKG files; verify clean before commit.
- Temporary files/lock artifacts in `%TEMP%`, trace zips/screenshots, Playwright test-results/traces, logs.
- Secrets/tokens/passwords/private keys/cert PFX; dev placeholders must never be replaced with real secrets in checkpoint/config; staging uses secret-store injection.
- Hardware-specific local benchmark/load result files outside repository policy (`artifacts/TARA-Link-Load/rate-*.json` etc.) remain untracked; summaries are documented in repo Markdown only.

## 3. Proposed Checkpoint Commit Sequence (Not Executed)

Because this working tree accumulated L1/L1.1/L1.2 uncommitted together, commits are logically separated. If strict build-per-commit is required, combine Commit 2–4 into a single backend checkpoint and Commit 5–6 accordingly; the owner should choose exact granularity.

1. **Commit 1 — Dependency/security upgrade + test framework fix**
   - Message: `chore(deps): upgrade Pkcs and OpenTelemetry and remediate test Http packages`
   - Files: `Directory.Packages.props`, `src/ControlPlane/TARA.Persistence/TARA.Persistence.csproj`, runtime/test `packages.lock.json` updates (Management.API, Persistence, Proxy.Host, Telemetry, UnitTests, Proxy.IntegrationTests), `tests/TARA.UnitTests/TARA.UnitTests.csproj` FrameworkReference change. Note: LinkResolver project reference in test csproj belongs with backend commit if splitting buildable commits; adjust sequencing accordingly.
2. **Commit 2 — TARA Link backend, persistence, resolver, migration, contracts**
   - Message: `feat(link): add L1-L1.2 link management, resolver, persistence and snapshot support`
   - Files: `TARA.slnx`, `src/DataPlane/TARA.LinkResolver/**`, `src/ControlPlane/TARA.Persistence/{Entities/LinkRecords.cs,Links/**,Migrations/20261227124409_P10_LinkManagement*.cs,Properties/AssemblyInfo.cs,TaraDbContext.cs,DependencyInjection.cs,Migrations/TaraDbContextModelSnapshot.cs,Snapshots/**,Nodes/ProxyNodeSyncService.cs,Stores/**}`, `src/ControlPlane/TARA.Application/Snapshots/**`, `src/ControlPlane/TARA.Management.API/{Links/**,OpenApi/**,Security/Link*,Program.cs,Controllers/**,Security/**}`, `src/DataPlane/TARA.Proxy.Host/{Program.cs,TARA.Proxy.Host.csproj}`, `src/DataPlane/TARA.Node.Agent/NodeManagementClient.cs`, `src/DataPlane/TARA.Gateway/TaraGatewayPolicyProvider.cs`, `src/DataPlane/TARA.Runtime.Configuration/**`, `src/Shared/TARA.Common/{Links/**,Snapshots/**,IO/AtomicFile.cs,Security/SensitiveDataRedactor.cs,Sandbox/TaraSandboxConfigurationExtensions.cs}`, `src/Shared/TARA.Contracts/{Links/**,Security/TaraPermissions.cs,TaraClaimTypes.cs,TaraRoles.cs}`, `src/Observability/TARA.Telemetry/**`.
3. **Commit 3 — Shared/security/infrastructure hardening** (may be folded into Commit 2 if one backend checkpoint preferred)
   - Message: `fix(infra): harden snapshots, trusted proxies and config precedence`
   - Files: `TaraForwardedHeadersPolicy.cs`/`Extensions.cs`, `TaraProxyConfigProvider.cs`, `LkgSnapshotLoader.cs`, `LkgPaths.cs`, `LkgSnapshotWriter.cs`, `GatewayLkgWriter.cs`, `TaraGatewayPolicyProvider.cs`, `LinkEventSink.cs`, `TaraSandboxConfigurationExtensions.cs`, `ProxyNodeSyncService.cs`, `NodeManagementClient.cs`, corresponding tests `TaraForwardedHeadersTests.cs`, `LkgSnapshotLoaderTests.cs`.
4. **Commit 4 — Console Link UI + E2E harness** (excluding user overlaps; package files as appropriate)
   - Message: `feat(console): add hardened Link UI and Playwright E2E harness`
   - Files: `src/TARA.Console/src/pages/links/**`, `src/TARA.Console/src/components/links/**`, `src/TARA.Console/src/stores/linkCapabilities.ts`, `src/TARA.Console/src/stores/auth.ts`, `src/TARA.Console/playwright.config.ts`, `src/TARA.Console/e2e/link-l1.spec.ts`, `src/TARA.Console/package.json`, `package-lock.json`, selected Link hunks of `useTaraNavItems.ts`/`locales/{en,fa}.json` after split, verified generated `*.d.ts` files.
5. **Commit 5 — Tests + lab/load tooling**
   - Message: `test(link): add Link unit, integration, security and operational validation tooling`
   - Files: `tests/TARA.UnitTests/Links/**`, `tests/TARA.UnitTests/Security/**`, `tests/TARA.UnitTests/ManagementApi/ManagementOpenApiDocumentTests.cs`, `tests/TARA.UnitTests/Nodes/NodeSyncApiTests.cs`, `tests/TARA.Proxy.IntegrationTests/Links/**`, `tests/TARA.Proxy.IntegrationTests/Security/**`, `tests/TARA.Proxy.IntegrationTests/Snapshots/**`, `scripts/Run-TaraLinkL1*.ps1`, `scripts/Validate-TaraLinkDnsTls.ps1`, `scripts/e2e-link-destination-server.mjs`, `scripts/link-*.mjs`.
6. **Commit 6 — MVP/L1-L1.2 docs + API contract snapshot + roadmap/backlog**
   - Message: `docs(link): record MVP acceptance, L1-L1.2 reports, operational backlog and L2 planning`
   - Files: `docs/TARA-Link/**` (all 57 files: 45 top-level docs/reports + 12 ADR files, including `MVP_DEVELOPMENT_ACCEPTANCE.md`, `MVP_OPERATIONAL_BACKLOG.md`, `MVP_GIT_CHECKPOINT_PLAN.md`, `L2_DECISION_REVIEW.md`, `L2_IMPLEMENTATION_PLAN.md`, `RELEASE_READINESS_MATRIX.md`, `PRODUCT_BACKLOG.md`, `ROADMAP.md`), `docs/API/management-openapi.v1.json`, `docs/Contracts/openapi.yaml`, `docs/README.md`.
7. **Separate Owner Commit(s) — Pre-existing user work (not in Link checkpoint)**
   - Suggested owner-controlled commit message: `feat(console): add capacity recommendations and RTL/table UX improvements` (or owner's own wording) for Intelligence/Console files and user locale keys; do not mix with TARA Link PR/checkpoint; no reset/discard.

## 4. Pre-Commit Verification Checklist (Before Owner-Run Commit)

- [ ] Owner approves this plan, commit grouping, branch name, and checkpoint tag name (tag not created now).
- [ ] Split overlapping `.json`/locale/nav/d.ts files with hunk review; user work committed/kept separately as agreed.
- [ ] Decide local sandbox dev config conditional inclusion; if excluded, verify E2E/HA/rate scripts behavior or add separate approved script/config fix later. Do not commit whole formatted config blindly.
- [ ] Run `git diff --check`/line-ending normalization per repository policy; avoid noisy CRLF/LF churn.
- [ ] Verify `docs/TARA-Link/**`, scripts, tests, source lists match plan; no generated artifacts staged.
- [ ] Run final build/tests/Console build/OpenAPI snapshot test (or verify CI on staged tree); `dotnet test TARA.slnx -c Release --no-restore`, `npm.cmd run build`, `scripts/Export-ManagementOpenApi.ps1` if any controller changed.
- [ ] Secret scan staged diff (dev placeholders allowed only if policy approves; no real credentials/keys/certs/PFX).
- [ ] Verify no `sandbox/TARA.Proxy.Host/lkg` generated changes (`git status --short sandbox` only appsettings dev conditional).
- [ ] Owner approval recorded for commit; Push/Merge/Tag remain separately gated.

## 5. Current State

**No Git Commit/Push/Merge/Tag has been performed.** Working tree remains uncommitted; this plan is ready for owner review. After approval, create the checkpoint independently before starting L2 implementation.
