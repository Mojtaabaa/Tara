# Phase L2 Report — TARA Link Advanced Link Management

> Date: 2026-12-28  
> Phase status: **L2 Development Implemented on `feature/tara-link-l2`; Production not approved; L3 not started.**  
> No Push, Merge, Release Tag, Production change, or L3 implementation was performed.

## 1. MVP Checkpoint Commit

- **Commit:** `09d8c0b591481003364f90a591eccf5956f6b6e0`
- **Branch:** `feature/tara-link-mvp` (worktree `C:\Projects\Tara-link-mvp`)
- **Baseline:** `main` `c9b8354`
- **Verification on checkpoint:** restore/build success; Console build success; Unit 162 passed,
  Proxy Integration 21 passed/1 skipped, PoC 3 passed/2 skipped; OpenAPI 3 passed; dependency scan clean.
- **Details:** `MVP_CHECKPOINT_REVIEW.md`. Original working tree user changes and artifacts were excluded.

## 2. L2 Branch

- **Branch:** `feature/tara-link-l2`
- **Worktree:** `C:\Projects\Tara-link-l2` created from checkpoint commit `09d8c0b`.
- All L2 work is isolated on this branch; MVP operational validation remains on the MVP checkpoint/release track.
- Local commits only are allowed in this phase; push/merge/tag require separate approval.

## 3. Implemented Work Items

All `LINK-L2-001..019` were implemented on the L2 branch at development scope:

| Work Item | Implementation Summary | Status |
| --- | --- | --- |
| `LINK-L2-001` | QR PNG/SVG generation for short URL only, pure-managed renderer, permissions, feature flag | Completed |
| `LINK-L2-002` | QR customization (size/colors/transparent/quiet zone/ECC/logo PNG), templates, bulk ZIP | Completed |
| `LINK-L2-003` | Password-protected links: PBKDF2-SHA256 SQL hash, verification endpoint/rate limit, grant cookie, revocation epoch, FA/EN forms | Completed |
| `LINK-L2-004` | Single/Limited-use atomic SQL consumption, idempotency key, fail-closed resolver confirmation, HEAD/bot/prefetch non-consume | Completed |
| `LINK-L2-005` | Access policies: CIDR allow/deny (IPv4/IPv6), country, device, browser, OS, block bots, link rate limit; fail-closed enforcement | Completed |
| `LINK-L2-006` | RabbitMQ opt-in analytics pipeline: bounded queue, publish retries, consumer dedup, retry/DLQ, local fallback, dead-letter persistence, metrics | Completed (automated; real broker lab pending staging) |
| `LINK-L2-007` | Advanced analytics + hourly/daily rollups, dimensions, backfill/reconcile, late events, approximate unique, P95/P99 | Completed |
| `LINK-L2-008` | Advanced analytics dashboard data + secure CSV/Excel export with formula sanitization | Completed |
| `LINK-L2-009` | Bulk create/update/restore, CSV/XLSX import preview/jobs/error report, export jobs, progress/cancel/download, QR bulk | Completed |
| `LINK-L2-010` | Spreadsheet/CSV formula & Zip security gate, file/row limits, `L2_PACKAGE_REVIEW.md`, vulnerability scan clean | Completed |
| `LINK-L2-011` | Optional Redis distributed rate limiter, optional Memory/Redis response cache, invalidation, metrics, fail-closed/fail-open policy | Completed (automated; real Redis failover lab pending staging) |
| `LINK-L2-012` | Local 500 RPS L2 regression run: 0 errors/dropped, P95 4.75 ms; staging load/stress/soak remains in `LINK-OPS-008/009` | In Progress — staging evidence pending |
| `LINK-L2-013` | Blocklist Domain/UrlPrefix enforcement, quarantine excluded from publish, abuse report/resolve audit, brute-force protection | Completed |
| `LINK-L2-014` | Vue 3/Vuetify L2 pages: QR designer, Secure settings, Import/Export, Jobs, Policies, advanced analytics, FA/EN/RTL/LTR/dark/light/responsive/permission-aware | Completed |
| `LINK-L2-015` | L2 automated tests across QR decode, security, SQL concurrency, bulk, analytics, retention, RabbitMQ pipeline, proxy flows, cache/proxy policy | Completed (browser E2E for L2 UI not executed) |
| `LINK-L2-016` | L2 acceptance documentation/security review/report; staging evidence/sign-off pending via independent Release Validation | In Progress — staging evidence pending |
| `LINK-L2-017` | Scheduled links/advanced expiration via validated UTC schedule form/API + resolver existing validity checks | Completed |
| `LINK-L2-018` | Bot detection, device/browser/OS dimensions, offline CSV GeoIP resolver with fail-closed unknown behavior | Completed (approved GeoIP source required per environment) |
| `LINK-L2-019` | Retention defaults 90 days raw / 24 months aggregated, configurable, rollup-before-purge, aggregate retention, job cleanup | Completed |

## 4. Pending Work Items

- **LINK-L2-012 (staging part):** HTTPS staging fixed-rate load, 2000/5000 RPS bottleneck profiling, soak remains under
  `LINK-OPS-008/009` on the MVP checkpoint; no unsupported local-as-Production capacity claim.
- **LINK-L2-016 (staging/sign-off part):** staging backup/restore/rollback/security evidence and Production sign-off.
- **LINK-L2-006/007/011/018 environment labs:** real RabbitMQ broker, real Redis outage/failover, real SQL Server 2022
  migration, real GeoIP source approval/installation — require staging access and are tracked as release validation.
- **LINK-OPS-001..011:** remain Pending (independent MVP Release Validation Track; none completed by L2 work).
- **L2 browser E2E:** new UI built successfully and API integration/Proxy tests passed; a dedicated L2 Playwright E2E
  spec was not executed in this session (must be run before UI acceptance in a real environment).

## 5. Component Changes

- Shared/Common/Contracts: user-agent classifier, CIDR matcher, L2 contracts, permissions (`SecurityManage`,
  `AnalyticsExport`, `QrCode` policies), snapshot additive fields.
- Persistence: `LinkSecurityService`, `LinkPasswordHasher`, `LinkSecurityRateLimiter`, `LinkQrService`,
  `LinkQrImageRenderer`, `LinkImportExportService`, `LinkAnalyticsRollupService`, `LinkAnalyticsExportService`,
  `LinkModerationService`, `LinkCacheService`, updated `LinkService`/`LinkAnalyticsService`/`LinkSnapshotCompiler`,
  entities and `TaraDbContext`.
- Management API: security/QR/templates/bulk/jobs/advanced analytics/cache/rollup/retention/blocklist/abuse/quarantine/
  internal resolver controllers, RabbitMQ analytics pipeline & hosted services, job worker, rollup/retention workers,
  Management trusted-proxy middleware, feature flags in capabilities, OpenAPI transformer updates.
- Proxy Resolver: options, middleware password/usage/access/rate-limit flows, Redis distributed limiter, offline GeoIP
  resolver, internal protection client, event fields/classifier, analytics retry, metrics.
- Runtime.Configuration: `TaraForwardedHeadersPolicy` optional section-name overload for independent Management config.

## 6. Architecture Decisions

- `L2_DECISION_REVIEW.md` D-01/D-04/D-05/D-06/D-10 implemented; ADR-LINK-05/06/10 updated and
  `ADR-LINK-13-l2-data-model-and-feature-flags.md` added.
- SQL Server authoritative for usage consumption and password hash; Redis optional and never authoritative.
- Normal redirect path does not require SQL/Redis/RabbitMQ; only opted-in sensitive/rate-policy links call internal/Redis services.
- Additive snapshot schema v1 remains backward-compatible; password hash never included.
- New feature flags default off (except retention/rollup safety defaults), UI gates on backend capabilities.

## 7. Database Migrations

- `src/ControlPlane/TARA.Persistence/Migrations/20261227201046_L2_LinkAdvancedFeatures.cs`
  - `Links`: `PasswordHash`, `PasswordUpdatedUtc`, `UsageLimit`, `UsedCount`, `AccessPolicyJson`,
    `RateLimitPerMinute`, `RateLimitDistributed`, `RateLimitFailOpen`
  - `EnvironmentSettings`: `AnalyticsAggregateRetentionMonths` (default/backfill 24)
  - `ClickEvents`: device/browser/OS/country/UTM columns + `(EnvironmentId, ReceivedUtc)` index
  - New tables: `UsageConsumptions`, `QrTemplates`, `Jobs`, `HourlyStatistics`, `DailyStatistics`,
    `DimensionStatistics`, `AnalyticsRollupStates`, `AnalyticsDeadLetters`
- `src/ControlPlane/TARA.Persistence/Migrations/20261227202823_L2_LinkModeration.cs`
  - `Links`: `IsQuarantined`, `QuarantinedReason`, `QuarantinedUtc`, `QuarantinedBy`
  - New tables: `BlocklistEntries`, `AbuseReports`
- Additive migrations only; no destructive schema changes. Real SQL Server 2022 validation pending `LINK-OPS-002`.

## 8. API Changes

- Existing Link DTO/settings extended additively with optional fields (password presence/metadata, usage, policies,
  quarantine status, aggregate retention, capabilities features).
- New endpoints: Link security (`GET`, password PUT/DELETE, usage PUT, access-policy PUT); QR generate POST/GET; QR template
  CRUD; bulk create/update/restore/QR/import preview/import/export/jobs/job errors/download/cancel; advanced analytics,
  advanced export, cache status/invalidate, rollups backfill/reconcile, retention run, pipeline status; quarantine/release;
  blocklist list/add/delete; abuse report list/create/resolve; internal resolver password verify/usage consume;
  settings retention existing PUT.
- OpenAPI snapshot re-exported (`docs/API/management-openapi.v1.json`); contract tests pass (3/3).

## 9. Frontend Changes

- New pages under `src/TARA.Console/src/pages/links/`:
  `qr.vue`, `secure.vue`, `import.vue`, `jobs.vue`, `policies.vue`.
- Updated `analytics.vue` (advanced metrics/dimensions + CSV/XLSX export gated by permission),
  `settings.vue` (aggregate retention), `linkCapabilities.ts` (feature flags), `useTaraNavItems.ts` (permission-aware L2 nav).
- Locale updates in `en.json`/`fa.json` for all L2 keys (menu, QR, security, analytics, bulk, jobs, policies, retention);
  pages use existing Vuetify/Tara components, RTL/LTR-aware containers, loading/error/empty states, dark/light compatible.
- TypeScript build output and route/component typings regenerated/verified.

## 10. Dependency Changes

- `Directory.Packages.props`: added `QRCoder 1.10.0`, `ZXing.Net 0.16.11`, `ClosedXML 0.105.1`.
- `TARA.Persistence.csproj`: `QRCoder`, `ClosedXML`, `StackExchange.Redis`.
- `TARA.LinkResolver.csproj`: `StackExchange.Redis`.
- `TARA.Management.API.csproj`: project reference to `TARA.Runtime.Configuration` (reuse trusted-proxy policy).
- `TARA.UnitTests.csproj`: `ZXing.Net` (test-only QR decode verification).
- Lock files updated for Persistence, Management.API, LinkResolver, Proxy.Host, UnitTests, Proxy.IntegrationTests.
- Review/security gate: `L2_PACKAGE_REVIEW.md`; vulnerability scan clean (20 projects).

## 11. Security Review

Implemented and verified:
- Password storage PBKDF2-SHA256 (210k, salt), no hash/plaintext in responses/snapshot/outbox/logs/analytics; rate-limited
  verification and brute-force lockout; password-change revocation epoch; no password in query string; CSRF signed tokens;
  form CSP/form-action self; no-store; FA/EN RTL/LTR; grant cookie HttpOnly/Secure/SameSite=Lax.
- Single/Limited use SQL atomic conditional update + consumption audited; 20-way concurrency exact limit and same-key
  idempotency verified on real SQL LocalDB; internal endpoints require node key; ambiguous/missing dependency fails closed;
  HEAD/prefetch/bot confirmation does not consume.
- Access policy fail-closed on invalid geo/policy source; CIDR IPv4/IPv6 validation; trusted-proxy/forwarded spoof
  protections preserved on Proxy; independent default-off Management trusted proxy with fail-closed policy.
- QR only short URL; SVG logo/oversize/malformed logos rejected; PNG parser bounded; bulk ZIP capped/sanitized names.
- Bulk import/export: 2 MB/2000-row/100-ID caps, formula cells rejected on import, formula injection neutralized on export,
  password/secret columns rejected, no hash/password export, tenant/job isolation verified.
- RabbitMQ/DLQ pipeline bounded; analytics outages/redirect independence verified; Redis rate limiter/cache failure
  fail-closed (rate) / fallback-to-source (cache); normal links do not call Redis.
- Blocklist/quarantine/abuse reports audited; quarantined links excluded from snapshot.
- Residual risks: real broker/Redis/GeoIP/staging security validation pending; brute-force limiter local by default until
  Redis configured; global rate-limit policy decision still pending for MVP release; independent penetration test decision
  remains under `LINK-OPS-011`.

## 12. Test Results (Executed on L2 Branch)

| Suite | Result |
| --- | --- |
| Backend build (`dotnet build TARA.slnx -c Release --no-restore`) | **Success**, 0 errors |
| Unit tests (`TARA.UnitTests`) | **178 passed, 0 failed, 0 skipped** |
| Proxy integration tests (`TARA.Proxy.IntegrationTests`) | **26 passed, 1 skipped** (existing placeholder), 0 failed |
| PoC integration tests (`TARA.Poc.IntegrationTests`) | **3 passed, 2 skipped** (existing placeholders), 0 failed |
| OpenAPI contract tests | **3 passed, 0 failed**; snapshot re-exported and equality verified |
| Frontend `npm ci` + `npm run build` | **Success** (PWA build; see final run log) |
| Dependency audit (`dotnet list TARA.slnx package --vulnerable --include-transitive`) | **No vulnerable packages in 20 projects** |
| SQL LocalDB concurrency tests | Includes new single-use concurrency limit and same-key idempotency tests; all unit tests green |

Test areas covered by new tests: QR PNG decode (colors/size/transparent/logo) via ZXing, SVG rejection/limits,
template CRUD, bulk QR ZIP; password hash/verify/redaction/flag/revocation/brute-force; SQL single-use limit & idempotency;
access policy validation and geo/bot gating; CSV/XLSX preview/import/duplicate policies/formula rejection/export
sanitization/download/tenant isolation; analytics dedup/rollup/reconcile/late events/retention/purge boundary/export;
cache hit/miss/invalidation/scope/Redis outage; Management forwarded-header policy; RabbitMQ pipeline retry/bounded
queue/fallback/DLQ/consumer retry; Proxy password/CSRF/rate-limit/grant epoch; usage interstitial/bot/prefetch/outage;
CIDR/device/bot/geo-fail-closed; distributed rate limit policy scoping/fail-closed/fail-open; blocklist/quarantine/abuse.

## 13. Performance Results

- No new Production capacity claim is made. Local MVP baseline results remain as recorded in
  `PERFORMANCE_TEST_REPORT.md` / `MVP_OPERATIONAL_BACKLOG.md` (100/500/1000 RPS healthy local; 2000 RPS local
  saturation P95 ~2.66 s; 5000 RPS local failed) and are development-only.
- L2 normal-link redirect path remains snapshot/memory-driven; L2 expensive/optional controls are behind flags and
  only opted-in links call SQL/Redis/RabbitMQ; normal link regression tests pass.
- **Local L2 regression run (2026-12-28, open-loop constant rate, `Run-TaraLinkL1RateTest.ps1 -SkipBuild -TargetRps 500 -WarmupSeconds 3 -SteadySeconds 10 -CooldownSeconds 2`):**
  achieved 500 RPS, steady 5000/5000 requests all HTTP 302, 0 failed/dropped; steady P50 2.47 ms, P95 4.75 ms,
  P99 8.99 ms, max 45.9 ms. Artifact: `artifacts/TARA-Link-Load/rate-link-500rps-1node-analytics-off-20261228-000257.json`
  (ignored artifact, local development baseline only; not Production capacity).
- Staging HTTPS load/stress/soak for L2 remains pending (`LINK-L2-012`, `LINK-OPS-008/009`); no Kestrel/Runtime tuning
  was performed.

## 14. Regression Results

- Full existing MVP unit/integration/Proxy/PoC suites remain green on the L2 branch.
- Snapshot canonical compatibility test confirms default L2 fields are omitted for legacy v1 snapshots/checksum.
- YARP/Gateway/normal redirect behavior regression suite passed (Proxy 26 passed / 1 skip).
- Existing OpenAPI contract test updated for additive L2 paths and binary responses; snapshot matches generated contract.

## 15. Known Issues

- Real RabbitMQ broker connectivity/TLS/queue behavior not executed (implementation + fake-broker tests only).
- Real Redis server outage/failover/restart lab not executed (implementation + fake limiter/cache tests/invalid endpoint fallback only).
- Real SQL Server 2022 migration/backup/restore not executed (LocalDB concurrency + InMemory tests only).
- Real GeoIP database/source not shipped; country rules fail closed until approved source configured/enabled.
- L2 UI browser E2E not executed (frontend build succeeded; backend/API/Proxy tests pass).
- Password grant multi-node requires `Tara:Link:Security:GrantSigningKey` secret configured consistently on all nodes;
  missing key falls back to per-process random (grants not shared); deployment docs require secret store.
- QR logo supports PNG only by design; SVG logos are rejected for security.
- Scheduled changes require snapshot publish (existing L1 publish model) before resolver serves updated windows.

## 16. Technical Debt

- L2 cache currently integrated for advanced analytics responses (TTL 30s default, env invalidation); more Management
  read endpoints could opt in later.
- Rate limiting local vs Redis policy is link-scoped for resolver; tenant/domain policies rely on existing domain limits
  and Management API rate limiter; broader tenant policy expansion can follow if approved.
- Analytics unique visitors are approximate sums across hourly buckets (explicitly labeled approximate).
- Import category column is accepted/validated but not applied automatically (import creates links; categories remain
  managed via API/UI); document/close in future iteration.
- Real broker/Redis/GeoIP integration labs and L2 browser E2E should be added to staging validation runbooks.

## 17. Deployment Requirements

- Apply migrations `20261227201046_L2_LinkAdvancedFeatures` then `20261227202823_L2_LinkModeration` (additive;
  backup first; validate on SQL Server 2022 staging under `LINK-OPS-002`).
- Deploy updated Management API, Proxy Host, Console build, and shared libraries with updated lock files.
- Configure secret store values (never commit real values): `Tara:Link:Resolver:ApiKey` (Management),
  `Tara:Link:Security:NodeKey`, `Tara:Link:Security:GrantSigningKey`, analytics ingest key; optional Redis connection
  strings (TLS/auth), RabbitMQ credentials/TLS (`Tara:Integrations:RabbitMq:*`), approved offline GeoIP CSV path.
- Enable L2 feature flags per environment explicitly; keep defaults false for sensitive/bulk/QR/distributed/cache/RabbitMQ.
- Configure `Tara:Management:ForwardedHeaders` only with explicit staging proxy IPs/CIDRs if Management needs forwarded headers.
- Run rollup/retention/job workers only when flags enabled/monitored; monitor pipeline counters and dead-letter table.

## 18. Rollback Procedure

1. Disable affected feature flags (`Qr`, `Password`, `Usage`, `AccessPolicy`, `BotDetection`, `GeoIp`, `Bulk`,
   `Analytics:RabbitMq`, `Cache`, `RateLimit:Distributed`, `Retention`) and restart Management/Proxy as required;
   normal link redirect continues from snapshot/LKG.
2. Roll back Management API/Proxy binaries to previous approved build; additive schema columns/tables remain compatible
   with previous code (previous EF model ignores new columns/tables). Snapshot schema remains v1 compatible.
3. If analytics transport/cache/Redis misbehaves, disable those flags; redirects remain unaffected; for global failures
   restore previous configuration/snapshot version via existing publish rollback or configuration rollback procedure.
4. In a disaster, restore SQL backup and LKG backup per `OPERATIONS_RUNBOOK.md` / `LINK-OPS-006/010`; password hashes
   and usage counts revert only with SQL restore (no Redis-only reconstruction permitted).
5. No destructive down-migration is automatic; any schema rollback requires DBA-approved backup/restore procedure.

## 19. L2 Acceptance Criteria

- Functional scope `LINK-L2-001..019` implemented and verified by automated tests as listed in section 12.
- Security controls and fail-closed behaviors verified in automated tests; no secret/hash leakage in DTO/snapshot/log/outbox/export.
- Regression suite green; OpenAPI contract updated and green; dependency scan clean.
- **Pending for release acceptance:** real environment staging evidence (`LINK-OPS`), real broker/Redis/GeoIP/SQL
  staging labs, L2 UI browser E2E, staging load/soak, Production security sign-off.

## 20. Production Readiness

- **Production: Not Approved / Pending.** L2 development completion is not Production acceptance.
- MVP `LINK-OPS-001..011` remain Pending on the independent Release Validation Track; L2 operational requirements
  add real RabbitMQ/Redis/GeoIP/SQL staging validation. No Production change or deploy occurred.

## 21. L3 Readiness

- **L3: Not Started; awaiting explicit owner approval after L2 acceptance.**
- No L3/L4 code, routing rules, experiments, campaigns, webhooks, consumers or integrations were implemented.
- L2 phase report is ready for owner review; L3 should start only after owner accepts L2 and confirms operational scope.


## L2 Development Gate Addendum (2026-12-28)

- Real Playwright/Chrome L2 E2E executed and passed **3/3** (128,035 ms; 14 screenshots, ignored artifacts); see `L2_DEVELOPMENT_GATE_REPORT.md`.
- Security re-review added multi-node resolver single-use/idempotency/replay, disconnect-after-commit fail-closed, quarantine/disable multi-host snapshot propagation; Proxy tests **28 passed / 1 skipped**; Unit **178 passed**.
- Real Redis/RabbitMQ local services unavailable -> labs remain Pending (harness/tests ready); `LINK-OPS-001..011` remain Pending.
- L2 Checkpoint created after gate; see `L2_CHECKPOINT_REVIEW.md`.
