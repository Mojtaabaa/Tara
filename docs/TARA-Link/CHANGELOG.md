# تغییرات TARA Link (CHANGELOG)

> قالب: تاریخ — شناسه فاز/آیتم — خلاصه — فایل‌ها — تست/شواهد.  
> تا زمان پیاده‌سازی L1، تمام ردیف‌ها فقط مستندات L0 هستند.

## 2026-12-28 - Phase L4 - Enterprise Integration & Automation (Local Implementation)

- **Scope**: enterprise policies/quotas, applications/ownership, API consumers + `X-Tara-Api-Key` middleware, outbox event catalog/fan-out, signed webhooks with SSRF controls/retry/DLQ/replay, RASA notification adapter + honest test double, campaigns/UTM, goal conversions, scheduled reports (CSV/XLSX), lifecycle automation, enterprise dashboard, developer docs and .NET 10/TypeScript SDKs.
- **Branch/commits**: `feature/tara-link-l4` at `C:\Projects\Tara-link-l4` from L3 head `99d6677`; local commits only (backend/tests, console/E2E, SDK, docs); no push/merge/tag/Production/external-system change.
- **Schema**: additive migration `20261228062624_L4_Enterprise` (new L4 tables/indexes + additive `Links.ApplicationId/Owner/ArchivedUtc`).
- **Feature flags**: all default off (`Tara:Link:Enterprise:*`); dev sandbox/E2E temp config only; Production untouched.
- **Security**: SHA-256 API keys one-time/rotation/revocation; AES-GCM webhook secrets; HMAC-SHA256 signatures; shared SSRF address policy; tenant/isolation/permission tests; no new packages; vulnerability scan clean.
- **Verification**: unit 208/208; proxy 33 passed +1 skipped; PoC 3 passed +2 skipped; L4 E2E 2/2; L1/L2/L3 regression E2E re-run; console production build pass; OpenAPI snapshot re-exported/matched; TypeScript SDK local build + 3 tests; .NET SDK tests 3.
- **Docs**: `PHASE_L4_REPORT.md`, `L4_IMPLEMENTATION_PLAN.md`, `ENTERPRISE_INTEGRATION_DESIGN.md`, `API_CONSUMER_GUIDE.md`, `ENTERPRISE_POLICY_DESIGN.md`, `CAMPAIGN_MANAGEMENT_DESIGN.md`, `CONVERSION_TRACKING_DESIGN.md`, `WEBHOOK_DESIGN.md`, `EVENT_CATALOG.md`, `RASA_INTEGRATION_GUIDE.md`, `SDK_DEVELOPER_GUIDE.md`, `SCHEDULED_REPORTING_DESIGN.md`, `L4_SECURITY_REVIEW.md`, `L4_TEST_REPORT.md`, `L4_RELEASE_CHECKLIST.md`, `TARA_LINK_FINAL_DEVELOPMENT_REPORT.md`, ADR-LINK-15/16 + addenda to existing docs.
- **Pending/Explicit**: real RASA/RabbitMQ/external webhook endpoints, multi-node quota/worker leasing, secret rotation drills, staging/HTTPS/load/soak/DR, independent security review, `LINK-OPS-001..011` — all Pending, not claimed complete.

## 2026-12-27 — Phase L0 — Discovery & Architecture Design (Documentation only)

- ایجاد بسته مستندات `docs/TARA-Link/` شامل README، PRD، SRS، SAD، BUSINESS_RULES، DATA_MODEL، API_CONTRACT، openapi.yaml، SECURITY_THREAT_MODEL، PERMISSION_MATRIX، INTEGRATION_GUIDE، TEST_PLAN، ACCEPTANCE_CRITERIA، PRODUCT_BACKLOG، WBS، ROADMAP، IMPLEMENTATION_PLAN، DEPLOYMENT_GUIDE، OPERATIONS_RUNBOOK، TROUBLESHOOTING، CHANGELOG و PHASE_L0_REPORT.
- ایجاد ۱۲ ADR (`ADR-LINK-01` تا `ADR-LINK-12`).
- ارزیابی ۳۰ قابلیت موجود TARA با شواهد کد (`CURRENT_ARCHITECTURE_ASSESSMENT.md`).
- تحلیل شکاف (`GAP-01..30`) و تصمیم‌های باز (`D-01..D-12`).
- Baseline واقعی Build/Test در 2026-12-27 اجرا و ثبت شد:
  - `dotnet restore TARA.slnx --locked-mode`: موفق (هشدارهای آسیب‌پذیری بسته‌های موجود).
  - `dotnet build TARA.slnx -c Release --no-restore`: موفق (۰ خطا، ۲۸ Warning).
  - `dotnet test`: ۱ تست از پیش ناموفق (`OpenApi_info_version_matches_api_metadata`: `0.3.9.1` vs `0.3.8`)؛ سایر تست‌ها Passed/Skipped طبق `TEST_PLAN.md`.
- **هیچ تغییر کد، Schema، Migration، Config یا API در این فاز اعمال نشد.**
- **وضعیت:** منتظر تأیید مالک برای شروع L1 و تصمیم‌های باز.

## 2026-12-27 — Phase L1 — URL Shortener MVP (Implementation)

- **D-08:** به‌روزرسانی `docs/Contracts/openapi.yaml` info.version به `0.3.9.1` (رفع شکست از پیش موجود تست Baseline) و بازتولید `docs/API/management-openapi.v1.json` پس از افزودن APIهای Link.
- **Redaction:** افزودن `SensitiveDataRedactor` و اعمال در Activity/Audit/Exception Middleware و ActivityLogWriter/ErrorLogWriter؛ تست‌های واحد و Integration.
- **Dependency Assessment:** ثبت `DEPENDENCY_SECURITY_ASSESSMENT.md` برای Pkcs و OpenTelemetry (بدون ارتقای بدون تأیید).
- **Schema:** Migration افزایشی `20261227124409_P10_LinkManagement` (Schema `links` و ۱۱ جدول L1).
- **Backend/API:** دامنه‌ها (CRUD، Default، Verify TXT/Admin، TLS metadata، Delete Guard، یکتایی سراسری Host)، لینک‌ها (CRUD، Slug امن/Custom/Tombstone، Idempotency، ETag، Lifecycle/Bulk/Restore/Purge/Duplicate، Category/Tag)، Query Policy، Settings، Analytics پایه + Ingestion/Retention، Permission Claim و Tenant Scope، Feature Gate و Rate Limit API.
- **Snapshot/Data Plane:** `LinkSnapshotCompiler`/`LinkLkgWriter` (`links.json` امضا‌شده با SHA-256) در Publish/Rollback؛ Node Sync انتقال Snapshot؛ کتابخانه جدید `src/DataPlane/TARA.LinkResolver/` با Provider/Watcher/Checksum/Middleware Redirect/Error Pages/Rate Limit/Health/Metrics/Event Sink؛ ثبت آن در `TARA.Proxy.Host`.
- **Frontend:** منوی Link Permission/Flag-Aware و صفحات داشبورد، لیست، ایجاد، ویرایش، جزئیات، دامنه‌ها، دسته‌بندی‌ها، برچسب‌ها، گزارش بازدید، تنظیمات؛ کلیدهای FA/EN؛ استفاده از کامپوننت‌های موجود.
- **Config:** افزودن بخش‌های `Tara:Link` به Sandbox Development (Management روشن؛ Proxy Resolver پیش‌فرض خاموش)؛ Production پیش‌فرض خاموش.
- **Tests:** `dotnet build` موفق؛ `dotnet test TARA.slnx -c Release --no-build` موفق: Unit 141/141، Proxy Integration 7 Passed +1 Skipped، Poc Integration 3 Passed +2 Skipped؛ Console `npm run build` موفق.
- **Pending:** E2E UI مرورگر، Load/Stress/Soak L1، تست چند‌Node واقعی، DNS/TLS واقعی، تست Concurrency اختصاصی؛ جزئیات در `PHASE_L1_REPORT.md`.

## L1.1 — MVP Hardening, Operational Validation & Release Readiness (2026-12-27)

### Added

- Frontend Link actions and UX hardening: Restore, Purge, Duplicate, show-deleted filter, explicit confirmation dialogs (irreversible purge acknowledgement + permission), permission-aware navigation/actions, loading/error/validation/result notices, auto refresh, FA/EN × light/dark (RTL/LTR) states.
- Real-browser E2E suite with Playwright (`@playwright/test@1.66.1`) and system Chrome channel, isolated launcher (`Run-TaraLinkL1E2E.ps1`), destination server, diagnostics/screenshots.
- Real SQL Server LocalDB concurrency tests (7 scenarios) and additional security regression tests (cross-environment IDOR, Viewer purge, spoofed forwarded host, Node ETag version).
- Multi-process HA lab (`Run-TaraLinkL1HaLab.ps1`): Management API + SQL LocalDB + two Proxy Host processes with Node Agent sync, rollback, outage, node restart/LKG boot, invalid snapshot rejection.
- Bounded local load script/client (`Run-TaraLinkL1LoadTest.ps1`, `link-load-client.mjs`), soak harness (`Run-TaraLinkL1Soak.ps1`), and DNS/TLS validation script (`Validate-TaraLinkDnsTls.ps1`).
- New reports in `docs/TARA-Link/`: `PHASE_L1_1_REPORT.md`, `MVP_RELEASE_CHECKLIST.md`, `E2E_TEST_REPORT.md`, `CONCURRENCY_TEST_REPORT.md`, `HA_VALIDATION_REPORT.md`, `DNS_TLS_VALIDATION_REPORT.md`, `PERFORMANCE_TEST_REPORT.md`, `SOAK_TEST_REPORT.md`, `SECURITY_REVALIDATION_REPORT.md`.

### Changed / Fixed

- Hardened DNS TXT resolver (UDP timeout, TCP fallback on TC, rcode/status mapping, multiple/split TXT, min TTL, IDN, response ID validation) and domain verification state machine (failure status, expiry, token replay rules).
- Hardened snapshot/LKG file handling: atomic writes with retries (`AtomicFile`), shared-delete readers, LKG watcher directory creation, Node Agent ETag commit after apply, and Node snapshot ETag includes version so link-only publishes/rollbacks propagate.
- Re-applied environment variables after sandbox JSON configuration so deployment overrides take precedence.
- Fixed API ETag JSON serialization casing (`etag`) required by Console If-Match flows; fixed Link nav route objects and i18n special-token compilation issues.
- Authorized dependency upgrades: `System.Security.Cryptography.Pkcs` 9.0.21; OpenTelemetry 1.15.x package family (see `DEPENDENCY_SECURITY_ASSESSMENT.md`).
- Updated `ACCEPTANCE_CRITERIA.md`, `PRODUCT_BACKLOG.md` (`LINK-L1-HARDEN-001..012`), `DEPLOYMENT_GUIDE.md`, `OPERATIONS_RUNBOOK.md`, `TEST_PLAN.md`.

### Validation (2026-12-27)

- `dotnet build TARA.slnx -c Release` success; `dotnet test TARA.slnx -c Release --no-build`: Unit 160 passed / 0 failed / 0 skipped; Proxy 8 passed / 1 skipped; Poc 3 passed / 2 skipped.
- Console `npm.cmd run build` success; OpenAPI snapshot exported.
- E2E 3/3 passed (real Chrome); HA lab all steps passed; local load c=50/c=100 passed with 0 failures; soak harness 30 s validation passed.

### Pending / Known

- Real production DNS/TXT/TLS validation Pending; 24 h soak Pending; 500/1000 RPS and production-like load Pending (k6 not installed; local loopback results are not production sizing).
- Rate limiter is in-memory per-node (not distributed); trusted-proxy client IP handling behind IIS/VIP requires approved design.
- Test-only `Microsoft.AspNetCore.WebUtilities 2.3.0` advisory (GHSA-6527-9fp8-r4x6) remains Pending approval.
- No Production release or L2 approval has been granted; L1.1 changes are uncommitted working-tree changes.

## 2026-12-28 - Release Candidate Hardening (feature/tara-link-release-candidate from 12e4981)

- **Distributed workers**: atomic row claims/leases/fencing on outbox/webhook/notification/scheduled-report/bulk-job workers; WorkerLeases table for lifecycle automation/probes/rollup/retention; lease renewal; outbox fanout retry fix; test-send claim race fix.
- **Distributed hard quotas**: SQL Server transactional `sp_getapplock` serialization for links/domains/webhooks/monthly counters/API consumer quota/conversion anti-abuse; InMemory fallback test-only; cross-host tests + two-process lab 9/9.
- **Security**: webhook secret key-id ring/rotation/legacy fallback; RASA adapter shared SSRF policy/pinned IP/bounded response; tenant isolation fixes inactive/dashboard/usage/automation; unique filtered delivery index; 8-byte API key prefix; SHA-256 key storage rationale.
- **DB**: additive migration `20261228112531_RC_DistributedCoordination`; pending model clean; package includes idempotent SQL script; duplicate precheck documented.
- **Tests**: combined real-Chrome E2E 10/10 after L3 health locator isolation fix; unit total 217/217 (adds 8 SQL coordination + 1 .NET SDK real API test); TS SDK 4 unit + 10 real API lab checks; HA lab 15/15; local performance profiles 100-2000 RPS (2000 RPS latency saturation documented).
- **Docs/RC package**: RC review/test/security/db/HA/perf/workers/quotas/SDK/integration/known limitations/release/deployment/DR/rollback/acceptance docs; ADR-LINK-17; local package under ignored artifacts with manifest/checksums, sanitized config templates, SDK packages; no Production deploy/registry publish/Push/Merge/Tag.
- **Pending**: real RASA/RabbitMQ/Redis/external webhook/TLS; secret manager/rotation drills; multi-host Staging HA/clock-skew/graceful shutdown/DB outage; SQL Server 2022/backup/restore/DR; load profiles/24h soak; independent security/accessibility review; `LINK-OPS-001..011` + L4 ops remain Pending.

## 2026-12-28 - RC.1 Freeze & Staging Readiness (Documentation/Tooling Only; No Product/Package Change)

- Verified frozen 1.0.0-rc.1 integrity: commit 7f393f1, archive SHA-256 cafc31ba11c141e4dd3ecd7478505ed025c5f864f8cfc823901b6f247467a85b (match), 663 checksum entries 0 mismatch, manifest/secrets/template/contents checks pass; added read-only scripts/Test-TaraLinkRcPackage.ps1.
- Investigated test stability: RC1-TS-01 QR PNG scaling/decode edge case (product Open Finding for rc.2), RC1-TS-02 probe timeout test timing harness (test-only), RC1-TS-03 notification test early polling race (test-only); no RC.1 source/package modified.
- Added staging readiness deliverables: RC_FREEZE_REPORT.md, TEST_STABILITY_REPORT.md, STAGING_ARCHITECTURE.md, STAGING_INFRASTRUCTURE_REQUIREMENTS.md, STAGING_DEPLOYMENT_RUNBOOK.md, STAGING_VALIDATION_PLAN.md, PERFORMANCE_QUALIFICATION_PLAN.md, PROPOSED_SLO.md, OPERATIONAL_ACCEPTANCE_CHECKLIST.md, ENTERPRISE_INTEGRATION_PILOT_PLAN.md, OWNER_APPROVAL_CHECKLIST.md; updated backlog/test plan/known limitations/readiness links.
- No Staging/Production deployment, infrastructure change, Push, Merge, Tag, registry publish, or external-system change performed; all 24 operational items remain Pending.