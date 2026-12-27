# Git Pre-Commit Review — TARA Link L1/L1.1/L1.2

> Date: 2026-12-27 (UTC)  
> Branch / HEAD: `main` / `c9b8354`  
> Working tree status: **68 modified tracked files + 128 untracked files** (196 paths; includes pre-existing user work and L0/L1/L1.1/L1.2 changes).  
> **No Commit, Push, Merge, Tag or Production change was performed. Owner approval is required before any Git action.**

## 1. New Files (Untracked)

### TARA Link L1/L1.1/L1.2 source

- Data Plane resolver: `src/DataPlane/TARA.LinkResolver/` (classes + project/lock; 38 files including bin/obj ignored? tracked source list: `LinkEventSink.cs`, `LinkMetrics.cs`, `LinkRateLimiter.cs`, `LinkResolverMiddleware.cs`, `LinkResolverOptions.cs`, `LinkResolverPolicyProvider.cs`, `TaraLinkResolverExtensions.cs`, `TARA.LinkResolver.csproj`, `packages.lock.json`).
- Control Plane persistence: `src/ControlPlane/TARA.Persistence/Links/` (8 files: `DnsTxtResolver.cs`, `LinkAnalyticsService.cs`, `LinkDomainService.cs`, `LinkService.cs`, `LinkSettingsService.cs`, `LinkSnapshotCompiler.cs`, `LinkSupport.cs`, `LinkTaxonomyService.cs`), `Entities/LinkRecords.cs`, `Properties/AssemblyInfo.cs`, migration `Migrations/20261227124409_P10_LinkManagement.cs` + `.Designer.cs`.
- Management API: `src/ControlPlane/TARA.Management.API/Links/` (5 files: controllers, feature gate, rate limit filter, controller base, retention service), `OpenApi/TaraLinkOpenApiOperationTransformer.cs`, `Security/LinkControllerScope.cs`, `Security/LinkPermissionAuthorizationHandler.cs`.
- Shared: `src/Shared/TARA.Common/IO/AtomicFile.cs`, `src/Shared/TARA.Common/Links/` (3 files), `src/Shared/TARA.Common/Security/SensitiveDataRedactor.cs`, `src/Shared/TARA.Common/Snapshots/LinkLkgPaths.cs`, `src/Shared/TARA.Contracts/Links/` (3 files), `src/Shared/TARA.Contracts/Security/TaraPermissions.cs`, `src/DataPlane/TARA.Runtime.Configuration/TaraForwardedHeadersPolicy.cs`.
- Console: `src/TARA.Console/src/pages/links/` (10 pages), `src/TARA.Console/src/components/links/LinkForm.vue`, `src/TARA.Console/src/stores/linkCapabilities.ts`, `src/TARA.Console/e2e/link-l1.spec.ts`, `src/TARA.Console/playwright.config.ts`.
- Tests: `tests/TARA.UnitTests/Links/` (7 files), `tests/TARA.UnitTests/Security/SensitiveDataLoggingIntegrationTests.cs`, `SensitiveDataRedactorTests.cs`, `tests/TARA.Proxy.IntegrationTests/Links/LinkResolverProxyTests.cs`, `Security/TaraForwardedHeadersTests.cs`, `Snapshots/LkgSnapshotLoaderTests.cs`.
- Scripts: `scripts/Run-TaraLinkL1E2E.ps1`, `Run-TaraLinkL1HaLab.ps1`, `Run-TaraLinkL1LoadTest.ps1`, `Run-TaraLinkL1RateTest.ps1`, `Run-TaraLinkL1Soak.ps1`, `Validate-TaraLinkDnsTls.ps1`, `e2e-link-destination-server.mjs`, `link-load-client.mjs`, `link-constant-rate-client.mjs`.
- Docs (all under untracked `docs/TARA-Link/`, 52 files: 40 top-level docs/reports + 12 ADR files): L0/L1 documents + L1.1/L1.2 reports + `PHASE_L1_2_REPORT.md`, `STAGING_DEPLOYMENT_PLAN.md`, `TRUSTED_PROXY_GUIDE.md`, `GIT_PRE_COMMIT_REVIEW.md`, `L2_DECISION_REVIEW.md`, etc.

### Pre-existing user work (untracked, not created by Link)

- `src/TARA.Console/src/composables/useCapacitySuggestionI18n.ts` — Intelligence/Console user change; preserve separately.

## 2. Modified Tracked Files (68)

### TARA Link MVP / shared Link code

- `TARA.slnx` (adds TARA.LinkResolver), `Directory.Packages.props` (Link packages + dependency changes + removal of obsolete Http 2.3.0), `src/ControlPlane/TARA.Persistence/TaraDbContext.cs`, `DependencyInjection.cs`, `Migrations/TaraDbContextModelSnapshot.cs`, `Snapshots/SnapshotPublishPlanner.cs`, `Snapshots/SnapshotPublishService.cs`, `src/ControlPlane/TARA.Application/Snapshots/{GatewayLkgWriter,LkgSnapshotWriter}.cs`, `src/ControlPlane/TARA.Persistence/Nodes/ProxyNodeSyncService.cs`, `src/DataPlane/TARA.Node.Agent/NodeManagementClient.cs`, `src/DataPlane/TARA.Proxy.Host/Program.cs`, `TARA.Proxy.Host.csproj`, `src/DataPlane/TARA.Runtime.Configuration/{LkgSnapshotLoader,TaraForwardedHeadersExtensions,TaraProxyConfigProvider,TaraRuntimeConfigurationExtensions}.cs`, `src/DataPlane/TARA.Gateway/TaraGatewayPolicyProvider.cs`, `src/Shared/TARA.Common/Sandbox/TaraSandboxConfigurationExtensions.cs`, `src/Shared/TARA.Common/Snapshots/LkgPaths.cs`.
- Management API: `Program.cs`, `Controllers/{EnvironmentsController,GatewayTenantsController,NodeSyncController,PublishController}.cs`, `Security/{ActivityLoggingMiddleware,AuditLoggingMiddleware,ExceptionLoggingMiddleware,JwtTokenService,OidcRoleMapper,TaraAuthExtensions}.cs`, `src/ControlPlane/TARA.Persistence/Stores/{ActivityLogWriter,ErrorLogWriter}.cs`, `src/Shared/TARA.Contracts/Security/{TaraClaimTypes,TaraRoles}.cs`, `src/Observability/TARA.Telemetry/{TaraMeters,TaraTelemetryExtensions}.cs`.
- Config/docs/tooling: `sandbox/TARA.Management.API/appsettings.Development.json`, `sandbox/TARA.Proxy.Host/appsettings.Development.json` (development-only Link config/auth/test flags), `docs/API/management-openapi.v1.json` (regenerated L1/L1.1/L1.2 contract), `docs/Contracts/openapi.yaml` (L1 version bump), `docs/README.md`.

### Frontend / Console (Link + shared Console integration)

- `src/TARA.Console/src/composables/useTaraNavItems.ts`, `src/TARA.Console/src/stores/auth.ts`, `src/TARA.Console/src/locales/en.json`, `fa.json`, `src/TARA.Console/package.json`, `package-lock.json`, generated `auto-imports.d.ts`, `components.d.ts`, `typed-router.d.ts`.

### Pre-existing user changes (unrelated to TARA Link; do NOT include in Link commits without owner decision)

- `src/Shared/TARA.Contracts/Intelligence/IntelligenceContracts.cs`
- `src/Shared/TARA.Intelligence/CapacitySuggestionEngine.cs`
- `src/TARA.Console/src/pages/intelligence.vue`
- `src/TARA.Console/src/composables/useCapacitySuggestionI18n.ts` (untracked)
- `src/TARA.Console/src/pages/clusters.vue`
- `src/TARA.Console/src/components/TaraPublishPanel.vue`
- `src/TARA.Console/src/components/tara/TaraPagination.vue`
- `src/TARA.Console/src/@core/scss/base/_components.scss`
- Note: `useTaraNavItems.ts` was also touched by L1 Link integration; review ownership split before commit (user changes around nav/filter vs Link menu additions). Locale files include both Link strings and user/Console strings (`publish.flowHintRtl/Ltr` etc.); split/verify before commit if user commits separately.

## 3. Grouped Change Plan

| Group | Files / Scope | Notes |
| --- | --- | --- |
| 1. TARA Link MVP | LinkResolver project, Persistence/Links, Management Links controllers/entities/migration, Link contracts/common, Link Console pages/components/store/nav routes, Link config dev, API OpenAPI snapshot, docs/TARA-Link L0/L1/L1.1/L1.2 | Core feature; includes L1.1/L1.2 hardening |
| 2. Shared Infrastructure Fixes | `AtomicFile`, `LkgPaths`, `LkgSnapshotWriter`, `GatewayLkgWriter`, `LkgSnapshotLoader`, `TaraProxyConfigProvider`, `TaraGatewayPolicyProvider`, `ProxyNodeSyncService`, `NodeManagementClient`, `TaraSandboxConfigurationExtensions`, `TaraForwardedHeadersPolicy/Extensions`, health predicate changes, `LinkEventSink` dispatcher drain | Should be reviewed/committed with or before Link where builds depend; ideally shared infra PR separate from Link business logic |
| 3. Security Fixes | Trusted proxy policy/tests, LKG checksum/path validation/versioned snapshot, redaction (L1), permission handlers, JWT/OIDC/claim changes, audit redaction, Link feature/permission policies | Many are L1/L1.1 baseline security controls; combine with relevant group or separate security commit |
| 4. Dependency Updates | `Directory.Packages.props`, `TARA.Persistence.csproj`, `TARA.Proxy.Host.csproj`, `TARA.Telemetry` (csproj unchanged? package versions central), all `packages.lock.json`, `src/TARA.Console/package.json` + `package-lock.json`, `tests/TARA.UnitTests/TARA.UnitTests.csproj` (FrameworkReference replacing Http 2.3.0) | Includes authorized Pkcs 9.0.21 / OpenTelemetry 1.15.x and L1.2 test-only WebUtilities fix; no new runtime package besides Playwright dev dependency (approved E2E infra) |
| 5. Frontend | `src/TARA.Console/src/pages/links/*`, `components/links/*`, `stores/linkCapabilities.ts`, `useTaraNavItems.ts`, `locales/{en,fa}.json`, `auth.ts`, `playwright.config.ts`, `e2e/`, generated d.ts | Separate pre-existing user changes (`clusters.vue`, `intelligence.vue`, `TaraPublishPanel.vue`, `TaraPagination.vue`, `_components.scss`, i18n capacity) |
| 6. Tests | `tests/TARA.UnitTests/Links/*`, `Security/*`, `Nodes/NodeSyncApiTests.cs`, `ManagementApi/ManagementOpenApiDocumentTests.cs`, `tests/TARA.Proxy.IntegrationTests/Links/*`, `Security/*`, `Snapshots/*`, project/lock changes | New tests count: unit 162 total; proxy 21 pass/1 skip |
| 7. Documentation | `docs/TARA-Link/` (all untracked L0-L1.2 docs/ADR), `docs/API/management-openapi.v1.json`, `docs/Contracts/openapi.yaml`, `docs/README.md` | Keep docs commit separate from runtime code where practical |
| 8. Pre-existing unrelated user changes | Intelligence contracts/engine/vue/i18n, Console clusters/publish/pagination/scss, locale user keys | Owner should commit or stash separately; not part of Link PR; do not reset/delete |

### Migrations

- New EF Core migration `20261227124409_P10_LinkManagement` (+ Designer) and `TaraDbContextModelSnapshot.cs`; additive schema `links` + related tables/settings columns. Must be reviewed/committed with persistence model (and before deployment). No destructive migration.

### Lock Files Changed

- `src/ControlPlane/TARA.Management.API/packages.lock.json`
- `src/ControlPlane/TARA.Persistence/packages.lock.json`
- `src/DataPlane/TARA.Proxy.Host/packages.lock.json`
- `src/Observability/TARA.Telemetry/packages.lock.json`
- `tests/TARA.Proxy.IntegrationTests/packages.lock.json`
- `tests/TARA.UnitTests/packages.lock.json`
- `src/TARA.Console/package-lock.json`

These support the dependency upgrades/test project framework reference/Playwright dev dependency. Verify lock consistency in the commit (`dotnet restore --locked-mode` in CI if applicable, `npm ci` in Console).

## 4. Generated/Test Files and Ignored Artifacts

- **Do not commit generated test outputs**: `artifacts/TARA-Link-E2E/`, `artifacts/TARA-Link-HA/`, `artifacts/TARA-Link-Load/`, `artifacts/TARA-Link-Soak/`, root `artifacts/*.out`.
- **Do not commit build outputs**: `bin/`, `obj/`, `src/TARA.Console/dist/`, `node_modules/` (ignored).
- **Generated sandbox LKG artifacts were cleaned before review**: `sandbox/TARA.Proxy.Host/lkg/{active.json,snapshot.json}` restored to HEAD; untracked `links.json`, `snapshot.v1.json`, `snapshot.v2.json` removed. Tests/scripts may recreate them under temp or sandbox; never commit them. `sandbox/TARA.Proxy.Host/lkg` tracked files should remain unchanged in final commit.
- **Generated Console typing files** (`auto-imports.d.ts`, `components.d.ts`, `typed-router.d.ts`) are tracked and modified by the Console build for Link routes/pages; these are normally committed with frontend changes, not excluded.

## 5. Secret / Sensitive Data Scan

- Pattern scan over changed/untracked files found only known development/test placeholders:
  - `sandbox/TARA.Management.API/appsettings.Development.json`: existing dev-only `SigningKey: "dev-only-signing-key-change-in-production-min-32-chars!!"`.
  - Test/lab scripts use dev credentials `admin@tara.local` / `Admin123!` and placeholder ingestion keys (e.g. `e2e-ingest-key`, `rate-test-only-ingest-key`, `dev-node-key-change-me`) against isolated temp InMemory/Development sandboxes only.
  - Unit tests contain redaction fixtures (`P@ssw0rd-Leak`, raw-secret) purely for tests.
- No Production secret, real Connection String, certificate private key, or API key found in diff/docs. `STAGING_DEPLOYMENT_PLAN.md` uses placeholders (`<INJECT_FROM_SECRET_STORE>`), no real values.
- Before staging deployment, rotate/avoid using dev keys in any shared environment; enable staging OIDC/real secret store as in staging plan.

## 6. Proposed Commit Sequence & Messages (not executed)

Recommended separate commits/PRs in dependency/build order (owner must approve; land pre-existing user work separately first or split):

1. `chore(deps): update Pkcs and OpenTelemetry and refresh lock files`
   - `Directory.Packages.props`, `TARA.Persistence.csproj`, runtime `packages.lock.json` updates (authorized upgrades).
2. `fix(infra): harden LKG snapshots, configuration precedence and trusted proxy handling`
   - `AtomicFile`, `LkgPaths`, `LkgSnapshotWriter`/Loader, `TaraProxyConfigProvider`, `TaraGatewayPolicyProvider`, `ProxyNodeSyncService`, `NodeManagementClient`, `TaraSandboxConfigurationExtensions`, `TaraForwardedHeadersPolicy/Extensions`, `LinkEventSink`, health checks.
3. `test(unit): use ASP.NET Core shared framework in test project`
   - `tests/TARA.UnitTests/TARA.UnitTests.csproj`, central removal of `Microsoft.AspNetCore.Http` 2.3.0, test `packages.lock.json`; removes WebUtilities advisory from test project.
4. `feat(link): add L1 link management, resolver, analytics and persistence`
   - Link resolver/persistence/Migration/entities/contracts/management controllers/security/policies, Console Link pages/components/store/nav/config, database migration `P10_LinkManagement`, OpenAPI snapshot & docs supporting schema. (Can be split into backend + frontend if desired: backend first, Console second.)
5. `feat(security): add trusted proxy policy and complete Link OpenAPI contracts`
   - Trusted proxy policy/tests/docs + OpenAPI transformer/attributes/DTO contract tests (if not already in earlier commits; keep security-focused commit reviewable).
6. `feat(console): harden Link UI and add Playwright E2E harness`
   - Link UI hardening, E2E test/config/scripts, Console package.json lock (Playwright dev dependency).
7. `test(link): add DNS, concurrency, security and OpenAPI regression tests`
   - Link unit/proxy tests + NodeSync/OpenAPI tests + lab scripts/load/soak scripts + LKG loader tests.
8. `docs(link): add L1/L1.1/L1.2 reports, staging plan, trusted proxy guide and L2 decision review`
   - `docs/TARA-Link/`, updated deployment/ops/dependency/acceptance/backlog/security/performance/soak/DNS docs.
9. **Separate owner commit(s) — do not mix with Link PR:**
   - Intelligence contracts/engine/Console changes (`IntelligenceContracts.cs`, `CapacitySuggestionEngine.cs`, `intelligence.vue`, `useCapacitySuggestionI18n.ts`, `TaraPublishPanel.vue`, `TaraPagination.vue`, `clusters.vue`, `_components.scss`, relevant locale keys) as pre-existing user work, with owner review.

Recommended PR split if constrained: (A) dependency/infrastructure/security fixes; (B) TARA Link backend + migration + tests + OpenAPI; (C) Console UI/E2E + docs. Ensure each commit builds/tests; a single huge PR is not recommended.

## 7. Pre-Commit Checks Still Required by Owner

- Review pre-existing user files and locale splitting (`en.json`/`fa.json`, `useTaraNavItems.ts`) so user work is not accidentally attributed/overwritten.
- Run `git diff --check` / line-ending normalization policy (repository shows LF→CRLF warnings for several files; normalize per repo `.gitattributes`/editor config before commit; do not rewrite unrelated files unnecessarily).
- Do not commit `bin/obj/dist/artifacts/node_modules/generated LKG` outputs.
- Verify no dev secrets are used in any commit env/config intended for shared staging; rotate node/JWT/ingest keys.
- Owner approval required for commit, push, merge, tag, Production deployment, and L2 implementation.
