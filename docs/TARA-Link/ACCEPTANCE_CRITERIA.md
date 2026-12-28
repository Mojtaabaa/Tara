# معیارهای پذیرش (Acceptance Criteria) — TARA Link

> نسخه: L0 / 2026-12-27 — وضعیت: طراحی؛ پس از هر فاز با شواهد واقعی علامت‌گذاری می‌شود.

## L0 — Discovery & Architecture Design

| شناسه | معیار | روش اثبات | وضعیت |
| --- | --- | --- | --- |
| AC-L0-01 | ارزیابی ۳۰ قابلیت موجود با شواهد فایل/کد | `CURRENT_ARCHITECTURE_ASSESSMENT.md` | ✅ انجام‌شده در L0 |
| AC-L0-02 | Gap Analysis با اولویت و فاز | `GAP_ANALYSIS.md` | ✅ |
| AC-L0-03 | ADRهای معماری تصمیم‌های کلیدی | `ADR/ADR-LINK-01..12` | ✅ |
| AC-L0-04 | دیاگرام کامپوننت و جریان داده | `SAD.md` (Mermaid) | ✅ |
| AC-L0-05 | مدل داده و ERD | `DATA_MODEL.md` | ✅ |
| AC-L0-06 | API Contract و OpenAPI معتبر | `API_CONTRACT.md`, `openapi.yaml` (YAML Parse شد) | ✅ |
| AC-L0-07 | Threat Model و Permission Matrix | `SECURITY_THREAT_MODEL.md`, `PERMISSION_MATRIX.md` | ✅ |
| AC-L0-08 | Integration Design و Test Plan | `INTEGRATION_GUIDE.md`, `TEST_PLAN.md` | ✅ |
| AC-L0-09 | Product Backlog، WBS، Roadmap و Implementation Plan | `PRODUCT_BACKLOG.md`, `WBS.md`, `ROADMAP.md`, `IMPLEMENTATION_PLAN.md` | ✅ |
| AC-L0-10 | گزارش Baseline Build/Test واقعی | `TEST_PLAN.md` بخش ۸ | ✅ (شکست از پیش موجود مستند شد) |
| AC-L0-11 | تصمیم‌های باز مؤثر بر امنیت/معماری فهرست شده و تأیید نشده‌اند | `IMPLEMENTATION_PLAN.md` | ✅ |
| AC-L0-12 | هیچ کد L1 تا L4 بدون تأیید نوشته نشده است | `git status` / بررسی تغییرات | ✅ |

## L1 — URL Shortener MVP

| شناسه | معیار | روش اثبات |
| --- | --- | --- |
| AC-L1-01 | لینک کوتاه در پنل و API ایجاد می‌شود | تست API Create + تست UI E2E/دستی مستند |
| AC-L1-02 | مراجعه به لینک کوتاه به مقصد درست Redirect می‌شود | تست Proxy Integration Resolver |
| AC-L1-03 | تغییر مقصد بدون تغییر لینک کوتاه امکان‌پذیر است | تست Update + Publish + Resolver |
| AC-L1-04 | لینک منقضی و غیرفعال Redirect نمی‌شود | تست 410/404 |
| AC-L1-05 | Slug تکراری روی همان Domain پذیرفته نمی‌شود | تست 409 |
| AC-L1-06 | Collision در ایجاد هم‌زمان مدیریت می‌شود | تست Concurrency + Unique Index |
| AC-L1-07 | دامنه‌های Tenant دیگر قابل استفاده یا مشاهده نیست | تست Tenant Isolation |
| AC-L1-08 | کاربران فاقد Permission امکان ایجاد/ویرایش ندارند | تست RBAC + Audit 403 |
| AC-L1-09 | درخواست به مسیرهای موجود TARA با Link Resolver تداخل ندارد | Regression Suite + تست Host/Path |
| AC-L1-10 | قابلیت‌های قبلی TARA بدون Regression کار می‌کنند | CI + Smoke/Regression |
| AC-L1-11 | داشبورد و گزارش پایه بازدید قابل استفاده است | تست API Analytics + UI |
| AC-L1-12 | تست‌های امنیتی و عملکردی L1 موفق‌اند | گزارش Security/Load (پروفایل Smoke) |
| AC-L1-13 | مستندات نصب، استفاده و نسخه‌برداری آماده‌اند | به‌روزرسانی `DEPLOYMENT_GUIDE.md`, `OPERATIONS_RUNBOOK.md`, `CHANGELOG.md` |
| AC-L1-14 | Feature Flag در Production پیش‌فرض خاموش است | بررسی Config + تست |
| AC-L1-15 | دامنه‌ها تأیید مالکیت (TXT/Admin) و Default و ضدحذف دارند | تست Integration/API |
| AC-L1-16 | Query String Policy (پیش‌فرض عدم انتقال، AllowList/Fixed/UTM/Priority) درست است | تست Unit/Resolver |
| AC-L1-17 | Redirect پیش‌فرض 302 و قوانین 301/308 و HEAD/Method محدود رعایت می‌شود | تست Resolver |
| AC-L1-18 | Idempotency و Optimistic Concurrency اعمال می‌شوند | تست API |
| AC-L1-19 | Snapshot/LKG/Rollback شامل Link است | تست Snapshot/Rollback |
| AC-L1-20 | پنل فارسی/انگلیسی، RTL/LTR، Dark/Light، Responsive و Permission-Aware است | تست UI/بررسی مستند |

## L2 — Advanced Link Management

| شناسه | معیار | روش اثبات |
| --- | --- | --- |
| AC-L2-01 | QR Code معتبر و قابل اسکن است | تست Decode (ZXing) |
| AC-L2-02 | تغییر مقصد QR را نامعتبر نمی‌کند (QR حاوی Short URL است) | تست Integration + Decode |
| AC-L2-03 | سقف مصرف در درخواست‌های همزمان نقض نمی‌شود | تست Concurrency Redis Lua |
| AC-L2-04 | لینک رمزدار بدون رمز معتبر Redirect نمی‌شود | تست Resolver/UI |
| AC-L2-05 | Redis و RabbitMQ طبق سیاست خرابی رفتار می‌کنند | تست Failover/Fail-Closed |
| AC-L2-06 | قطع Analytics، Redirect عادی را متوقف نمی‌کند | تست Chaos + متریک Drop |
| AC-L2-07 | گزارش‌های آماری با داده آزمون تطبیق دارند | تست Integration مقایسه‌ای |
| AC-L2-08 | Import/Export گروهی بدون آسیب به داده Tenant دیگر | تست Isolation + Formula Injection |
| AC-L2-09 | تست Load و Security L2 موفق‌اند | گزارش k6 + Security Suite |
| AC-L2-10 | QR (اندازه/رنگ/حاشیه/ECC/لوگو/شفاف/Template/Download گروهی) کامل است | تست API/UI/Decode |
| AC-L2-11 | کنترل‌های L2 (سقف کلیک، بازه زمانی، IP Allow/Deny، کشور/دستگاه/مرورگر) اعمال می‌شوند | تست Resolver |
| AC-L2-12 | Analytics کامل (تمام ابعاد، P95/P99، Dedup، Retention، حریم خصوصی) موجود است | تست API + بازرسی داده |
| AC-L2-13 | Cache Hit/Miss، Invalidation، Negative Cache و Stampede Protection پیاده‌سازی شده‌اند | تست Proxy/Load |
| AC-L2-14 | Bulk/Import/Export با Preview/Validation/Progress و Background Job کار می‌کنند | تست API/Job |
| AC-L2-15 | داشبورد و گزارش‌ها با فیلتر و خروجی CSV/Excel و مقایسه بازه‌ها کار می‌کنند | تست UI/API |
| AC-L2-16 | Soak ۲۴ ساعته بدون رشد نامحدود موفق است | گزارش Soak |
| AC-L2-17 | همه تست‌های Regression TARA موفق‌اند | CI |

## L3 — Smart Link Routing

| شناسه | معیار | روش اثبات |
| --- | --- | --- |
| AC-L3-01 | قوانین بر اساس شرایط تعریف‌شده مقصد صحیح را انتخاب می‌کنند | تست Rule Engine + Simulator |
| AC-L3-02 | Priority و ترتیب اجرای قوانین قطعی است | تست Determinism/Tie-break |
| AC-L3-03 | توزیع وزنی در آزمون آماری معتبر است | تست آماری مستند |
| AC-L3-04 | مقصد ناسالم (با Health Policy فعال) از چرخه خارج می‌شود | تست Health/Failover |
| AC-L3-05 | مقصد بازیابی‌شده کنترل‌شده بازمی‌گردد | تست Recovery/Cooldown |
| AC-L3-06 | هیچ Rule یا Health Check باعث SSRF یا نقض Tenant Isolation نمی‌شود | تست Security |
| AC-L3-07 | تغییر Rule بدون توقف سرویس عادی امکان‌پذیر است | تست Publish/Rollback |
| AC-L3-08 | Rollback به نسخه قبلی تنظیمات موفق است | تست Integration |
| AC-L3-09 | قطع Control Plane طبق HA/Snapshot مدیریت می‌شود | تست Chaos |
| AC-L3-10 | A/B با Variant، تخصیص پایدار، Rollback و Conversion مستقل از کلیک کار می‌کند | تست Integration |
| AC-L3-11 | صفحات مدیریتی L3 (Smart Links, Destinations, Rules, Simulator, Experiments, Health, Routing Analytics, History) کامل‌اند | تست UI/API |
| AC-L3-12 | Destination Health فقط با Policy مجاز و Fail-Closed در همه ناسالم‌ها (یا Fallback) عمل می‌کند | تست Resolver |
| AC-L3-13 | الگوریتم‌های انتخاب (Priority, Weighted Random/WRR, Stable/Consistent Hash, Percentage, Time-based, Manual) پیاده‌سازی و تست شده‌اند | تست Unit/Statistical |
| AC-L3-14 | Regression کامل TARA موفق است | CI |

## L4 — Enterprise Link Platform

| شناسه | معیار | روش اثبات |
| --- | --- | --- |
| AC-L4-01 | Tenantها به اطلاعات یکدیگر دسترسی ندارند | تست Tenant Isolation جامع |
| AC-L4-02 | Quota در شرایط همزمانی درست عمل می‌کند | تست Concurrency |
| AC-L4-03 | API Consumer فقط به قابلیت مجاز دسترسی دارد | تست Scope/Revoke/Expiry/Rotation |
| AC-L4-04 | Eventها مطابق قرارداد صادر می‌شوند | تست Contract/Outbox |
| AC-L4-05 | Webhook دارای Signature و Retry معتبر است | تست Integration/Security |
| AC-L4-06 | حداقل یک Integration واقعی با سامانه قابل دسترس شرکت آزموده می‌شود | گزارش E2E + شواهد |
| AC-L4-07 | Analytics و گزارش‌های سازمانی با داده آزمون تطبیق دارند | تست Integration |
| AC-L4-08 | ماژول با HA و Deployment فعلی سازگار است | تست Deployment/Rollback/Chaos |
| AC-L4-09 | Tenant Policyها (Default Domain/Expiry، ServiceEnabled، Quota، Blocklist، Retention) اعمال می‌شوند | تست API/Resolver |
| AC-L4-10 | Campaign/UTM و گزارش/Export/Scheduled Report کار می‌کنند | تست API/UI |
| AC-L4-11 | API Consumer Management کامل (Rotation, Expiry, IP, Revoke, Usage, Audit) است | تست Security/Integration |
| AC-L4-12 | RASA/JAM/LMS/TMS/RAAVI/CDN قرارداد/نمونه/Mock دارند؛ موارد بدون E2E واقعی Pending علامت خورده‌اند | مستند و تست Contract |
| AC-L4-13 | لینک کوتاه باعث دور زدن Authentication/Authorization مقصد نمی‌شود | تست امنیتی/طراحی |
| AC-L4-14 | تست‌های Regression، Load، Security و DR موفق‌اند | گزارش‌های واقعی |

## تعریف Done سراسری

- کد + Build موفق + تست‌های مرتبط اجراشده و موفق (یا گزارش واقعی شکست).
- Permission و Tenant Isolation در Backend اعمال و تست شده.
- Audit/Monitoring/Metrics مرتبط موجود است.
- مستندات فاز به‌روز و تفکیک Implemented/Planned شفاف است.
- Migration و Rollback بررسی و مستند شده.
- UI فارسی/انگلیسی، RTL/LTR، Dark/Light و Responsive بررسی شده.
- Feature Flag پیش‌فرض خاموش و Regression TARA موفق.
- هیچ Secret در کد/Config/Log/Test Fixture نیست.

## وضعیت واقعی پیاده‌سازی L1 (2026-12-27)

| شناسه | وضعیت | شاهد |
| --- | --- | --- |
| AC-L1-01 | انجام‌شده (API تست‌شده؛ UI Build) | LinkApiIntegrationTests + صفحات links |
| AC-L1-02 | انجام‌شده | LinkResolverProxyTests + Publish Snapshot |
| AC-L1-03 | انجام‌شده | تست Update + Publish/Rollback |
| AC-L1-04 | انجام‌شده | تست Resolver 410 برای Disabled/Expired |
| AC-L1-05 | انجام‌شده | تست Conflict برای Slug تکراری (Case-Insensitive) |
| AC-L1-06 | جزئی | Lock+Unique+Retry پیاده شد؛ تست هم‌زمانی چنددرخواستی اختصاصی Pending |
| AC-L1-07 | انجام‌شده | تست Tenant Isolation لینک/دامنه |
| AC-L1-08 | انجام‌شده | تست Viewer 403 + Permission Policy |
| AC-L1-09 | انجام‌شده | Resolver Unknown Host/Reserved + Regression موجود |
| AC-L1-10 | انجام‌شده | همه تست‌های موجود TARA موفق |
| AC-L1-11 | انجام‌شده (API + UI Build) | Analytics Ingestion/Summary/Link Analytics + Dashboard |
| AC-L1-12 | جزئی | Security tests موفق؛ Load/Stress Pending |
| AC-L1-13 | جزئی | PHASE_L1_REPORT/DEPLOYMENT_GUIDE/OPERATIONS_RUNBOOK به‌روز؛ Runbook عملیاتی دامنه جزئی |
| AC-L1-14 | انجام‌شده | پیش‌فرض Production خاموش؛ تست Feature Flag خاموش |
| AC-L1-15 | انجام‌شده | Domain Default/Verify/Delete Guard/TLS metadata |
| AC-L1-16 | انجام‌شده | Unit + Resolver Query Policy tests |
| AC-L1-17 | انجام‌شده | Redirect/HEAD/Method tests |
| AC-L1-18 | انجام‌شده | Idempotency/ETag tests |
| AC-L1-19 | انجام‌شده | Publish/Rollback `links.json` test |
| AC-L1-20 | جزئی | Build موفق؛ E2E مرورگر و بررسی دستی Pending |

جزئیات و Known Issues در `PHASE_L1_REPORT.md`.

## L1.1 Acceptance Criteria Revalidation (2026-12-27)

Status legend: **Pass** = evidence executed and passed; **Partial** = subset done, remaining production/large-scale validation Pending; **Pending** = not executed in this environment.

| Criterion | L1.1 Status | Evidence |
| --- | --- | --- |
| AC-L1-01 Create link via API (`CreateLink`) | Pass | `LinkApiIntegrationTests`; E2E create auto/custom slug; full suite 160 unit passed |
| AC-L1-02 Redirect via real YARP/Resolver | Pass | `LinkResolverProxyTests` + real E2E redirect `go.example.test/training` -> destination; HA lab |
| AC-L1-03 Edit link + republish + new destination | Pass | E2E edit `?course=42` -> publish -> `?course=43`; HA v2 update |
| AC-L1-04 Disabled/expired behavior (410/404) | Pass | `Resolver_handles_missing_disabled_expired_and_wrong_method`; E2E disable/publish/410 + enable; expiry unit/API tests |
| AC-L1-05 Custom slug/domain conflict (409/400) | Pass | `Domain_and_link_lifecycle...`; `LinkRulesTests`; E2E duplicate conflict; concurrency tests |
| AC-L1-06 Concurrent slug/collision handling | Pass | `LinkConcurrencyTests` 7/7 on real SQL LocalDB; unique indexes |
| AC-L1-07 Tenant isolation | Pass | `Tenant_isolation_limits_tenant_operator...`; concurrency domain ownership test; new cross-environment 404 test |
| AC-L1-08 Permission-based access + audit (403) | Pass | Viewer create -> 403; new Viewer purge -> 403; audit tests; permission-aware UI/E2E |
| AC-L1-09 Regression TARA suite + unknown host/reserved paths | Pass | Full `dotnet test TARA.slnx` pass (3 skipped existing placeholders); resolver unknown-host/reserved tests; new forwarded-host spoof test |
| AC-L1-10 Non-breaking TARA regression | Pass | Baseline API contract tests + full unit/proxy/poc pass; OpenAPI snapshot re-exported |
| AC-L1-11 Analytics ingestion/summary + UI | Pass | `Analytics_ingestion_is_authenticated_idempotent_and_reported`; E2E redirect + clicksToday visibility; analytics page screenshot |
| AC-L1-12 Security/Load validation for L1 | Partial | Security revalidation pass (`SECURITY_REVALIDATION_REPORT.md`); local load c=50/100 pass; **high-scale 500/1000 RPS and 24 h soak Pending** |
| AC-L1-13 Deployment/operations/rollback docs + config | Pass | Updated `DEPLOYMENT_GUIDE.md`, `OPERATIONS_RUNBOOK.md`, `MVP_RELEASE_CHECKLIST.md`, `PHASE_L1_1_REPORT.md`; rollback plan documented |
| AC-L1-14 Feature flags default off in Production | Pass | `LinkFeatureDisabledTests`; Production config defaults false; E2E UI disabled simulation |
| AC-L1-15 Domain default/verification/TLS metadata | Partial | Default domain/verification/TLS metadata fields + 9 DNS resolver tests + 2 DNS verification API tests pass; **real production DNS/TXT/TLS validation Pending** (`DNS_TLS_VALIDATION_REPORT.md`) |
| AC-L1-16 Query string policy validation | Pass | `LinkRulesTests.Query_policy_*`; query policy in resolver integration/E2E |
| AC-L1-17 Redirect statuses/HEAD/method behavior | Pass | Resolver tests GET/HEAD/405/404/410/Cache-Control; query policy; `LinkRulesTests` |
| AC-L1-18 Idempotency + optimistic concurrency | Pass | Idempotency tests + 20-parallel replay/conflict + ETag 412/428 + real SQL races |
| AC-L1-19 Snapshot/LKG/Rollback | Pass | `LinkSnapshotTests`; API publish/rollback test; HA lab v1/v2/rollback/v3/v4 + invalid snapshot rejection; Node ETag regression |
| AC-L1-20 UI E2E/RTL/LTR/Dark/Light/Responsive/Permission-aware | Pass (axe Pending) | Real Playwright E2E 3/3 pass; 13 screenshots FA/EN × light/dark, mobile check, Viewer nav, feature flag disabled; automated WCAG/axe audit not executed |

### L1.1 Hardening Acceptance Items

| ID | Requirement | Status | Evidence |
| --- | --- | --- | --- |
| AC-L1.1-01 | Frontend Restore/Purge/Duplicate/show-deleted/confirmations/permission-aware/loading/notices/4 states | Pass | E2E MVP flow + Viewer/flag tests; screenshots |
| AC-L1.1-02 | Real browser E2E with screenshots, console/network diagnostics, RTL/responsive | Pass | `E2E_TEST_REPORT.md`, `artifacts/TARA-Link-E2E/` |
| AC-L1.1-03 | Real SQL concurrency tests (no single-process-only claim) | Pass | `CONCURRENCY_TEST_REPORT.md` 7/7 |
| AC-L1.1-04 | Real multi-process HA lab (publish/outage/rollback/node failure/invalid snapshot) | Pass | `HA_VALIDATION_REPORT.md`, `artifact/TARA-Link-HA/ha-summary.json` |
| AC-L1.1-05 | DNS resolver hardening + parser tests | Pass | `DnsTxtResolverTests` 9 pass; API DNS tests pass |
| AC-L1.1-06 | Real DNS/TXT/TLS production validation | **Pending** | `DNS_TLS_VALIDATION_REPORT.md`; script `Validate-TaraLinkDnsTls.ps1` ready; no production endpoint in env |
| AC-L1.1-07 | Authorized dependency upgrades + scan | Pass with residual | Runtime scan clean; test-only WebUtilities 2.3.0 Pending approval |
| AC-L1.1-08 | Load/performance validation | Partial | Local bounded load c=50/100 pass; high-scale k6/Pending (`PERFORMANCE_TEST_REPORT.md`) |
| AC-L1.1-09 | 24 h soak | **Pending** | Harness + 30 s validation only (`SOAK_TEST_REPORT.md`) |
| AC-L1.1-10 | Security revalidation | Pass with residual risks | `SECURITY_REVALIDATION_REPORT.md`; rate-limit/trusted-proxy and DNS limitations documented |
| AC-L1.1-11 | Docs/checklist/backlog/acceptance updates | Pass | This file + linked reports/guides |
| AC-L1.1-12 | Release readiness report awaiting approval | Pass (report only) | `PHASE_L1_1_REPORT.md`, `MVP_RELEASE_CHECKLIST.md`; no Production approval granted |

**Overall:** L1 functional acceptance is green for QA/Pilot; production release remains **Pending** on AC-L1-12 (high-scale/soak), AC-L1-15/AC-L1.1-06 (real DNS/TLS), security residual approvals, and explicit release approval.

## L1.2 Acceptance Criteria & Production Release Gate Revalidation (2026-12-27)

Status legend: **Pass** = evidence executed and passed; **Partial** = local/subset done, staging/Production evidence Pending; **Pending** = not executed in available environment.

### Production Release Gate Checklist

| Gate | L1.2 Status | Evidence / Remaining Condition |
| --- | --- | --- |
| Backend Build | Pass | `dotnet build TARA.slnx -c Release --no-restore` success; final tests build succeeded |
| Frontend Build | Pass | `npm.cmd run build` success (PWA build; L1.1 and revalidated) |
| Unit Tests | Pass | 162 passed / 0 failed / 0 skipped (includes new OpenAPI contract + DNS + concurrency + security) |
| Integration Tests | Pass | Proxy 21 passed / 1 skipped (existing live-Kestrel placeholder); PoC 3 passed / 2 skipped (existing placeholders) |
| E2E Tests | Pass | Real Chrome Playwright 3/3 passed; latest run `102,893.817 ms` (~1.7 min), 13 screenshots, 0 unexpected console/page/network/5xx errors |
| SQL Concurrency Tests | Pass | 7/7 real SQL LocalDB concurrency tests still included in 162 unit tests |
| Tenant Isolation | Pass | Existing tenant isolation + new cross-environment IDOR 404 tests pass |
| Security Review | Pass with residual risks | `SECURITY_REVALIDATION_REPORT.md` + trusted-proxy tests + LKG/rollback review; rate-limit global/trusted-proxy policy decisions needed; no independent pen-test |
| Dependency Audit | Pass | `dotnet list ... --vulnerable --include-transitive`: all projects clean; WebUtilities 2.3.0 removed from test project (CVE-2026-118750 remediation) |
| Trusted Proxy Tests | Pass | 8/8 `TaraForwardedHeadersTests` (default strip, trusted IP, CIDR, untrusted peer, invalid/wildcard fail-closed, multi-hop chain, spoofed leftmost, disabled header types) |
| DNS/TLS Validation (real) | **Pending** | No staging domain/TXT/TLS endpoint/access provided; script + runbook + staging plan ready (`DNS_TLS_VALIDATION_REPORT.md`, `STAGING_DEPLOYMENT_PLAN.md`) |
| Constant Arrival Rate Load | Partial | Local open-loop constant-rate profiles executed (100/500/1000/2000 RPS, analytics on/off, 2-node, YARP baseline/with-link, mixed, publish during load, 5000 local saturation); **official staging fixed-rate profiles (100/500/1000/2000/5000 RPS on real TLS/HA/YARP) Pending** |
| P95/P99 Analysis | Partial | Local P50/P95/P99 recorded and analyzed; 2000 RPS shows queueing saturation (P95 ~2.66 s) and 5000 RPS local fails; staging bottleneck analysis Pending |
| Soak Test 24 h | **Pending** | Enhanced harness validated 15 s only (4 samples, 0 failed); 24 h stable-environment run not executed (`SOAK_TEST_REPORT.md`) |
| Multi-Node HA | Pass (lab) / Partial staging | Real 2-proxy + Management API + SQL LocalDB HA lab passes all steps; multi-host/VIP/IIS staging HA validation Pending |
| Backup | **Pending** | SQL/LKG/secret backup procedures documented; actual staging backup+restore drill evidence Pending |
| Migration Validation | **Pending** | Migration implementation validated by SQL LocalDB concurrency/integration tests; actual staging SQL Server 2022 migration apply/rollback validation Pending |
| Rollback | Pass (lab/API) / Pending staging | Publish/rollback API + HA lab rollback + feature-flag runtime rollback tested; staging disaster-recovery/backup rollback drill Pending |
| OpenAPI Validation | Pass | 30 Link operations across 21 paths have typed success/error schemas/status codes; ETag response headers + Idempotency-Key/If-Match params; `ManagementOpenApiDocumentTests` validates contract + snapshot equality; snapshot re-exported |
| Deployment Documentation | Pass | `STAGING_DEPLOYMENT_PLAN.md`, `TRUSTED_PROXY_GUIDE.md`, updated `DEPLOYMENT_GUIDE.md`/`OPERATIONS_RUNBOOK.md`; staging execution Pending owner inputs |

### L1.1 Pending Items Updated

| Item | L1.1 | L1.2 Update |
| --- | --- | --- |
| AC-L1.1-06 real DNS/TXT/TLS | Pending | Still **Pending** (staging info needed); script/runbook/staging plan completed |
| AC-L1.1-07 dependency scan | Pass with residual | **Resolved / scan clean** (WebUtilities 2.3.0 removed from test project; all projects clean) |
| AC-L1.1-08 load/performance | Partial local smoke | **Partial**: fixed-rate local profiles executed incl. analytics/2-node/YARP/publish; staging/high-scale Pending |
| AC-L1.1-09 24 h soak | Pending | **Pending**; enhanced monitoring harness validated 15 s only |
| AC-L1.1-10 security revalidation | Pass with residual | **Pass with residual**; trusted proxy implemented/tested; LKG checksum/versioned snapshot fixed; rate limiter policy documented; global limiter decision needed |

### L1.2 New Acceptance Items

| ID | Requirement | Status | Evidence |
| --- | --- | --- | --- |
| AC-L1.2-01 | Review/triage existing version, docs, artifacts, git groups | Pass | `GIT_PRE_COMMIT_REVIEW.md`, `PHASE_L1_2_REPORT.md` |
| AC-L1.2-02 | Remediate test-only WebUtilities advisory without suppression | Pass | FrameworkReference in test project; all-project scan clean; `DEPENDENCY_SECURITY_ASSESSMENT.md` |
| AC-L1.2-03 | Trusted Proxy config (IPs, networks, forward limit, headers, spoof prevention) in shared infra | Pass | `TaraForwardedHeadersPolicy` + 8 tests + `TRUSTED_PROXY_GUIDE.md` |
| AC-L1.2-04 | Rate limiter policy documented (per-node, active-active, restart, client IP, edge) | Pass | `TRUSTED_PROXY_GUIDE.md` section 6; no distributed limiter implemented (L2) |
| AC-L1.2-05 | Complete L1 OpenAPI request/response/status/error/ETag/pagination/idempotency contract | Pass | `LinkControllers.cs` attributes + DTOs + transformer + contract tests + snapshot |
| AC-L1.2-06 | Snapshot/rollback security review; checksum/LKG/atomic fixes | Pass | Canonical LKG checksum validation, immutable `snapshot.vN.json`, safe manifest path, 5 loader tests, HA lab LKG load verified; PublishSequence proposed only (no schema change) |
| AC-L1.2-07 | Staging deployment plan (prereqs, services, ports, firewall, DNS, IIS, certs, accounts, config, migration, flags, monitoring, backup, rollback) | Pass (plan) | `STAGING_DEPLOYMENT_PLAN.md`; execution Pending owner inputs |
| AC-L1.2-08 | Real DNS/TXT/TLS validation on staging | **Pending** | Requires domain/DNS/TLS/server access; script ready |
| AC-L1.2-09 | Constant arrival rate performance tests with metrics and P95/P99 analysis | Partial | Local results + analysis in `PERFORMANCE_TEST_REPORT.md`; staging profiles/Pending |
| AC-L1.2-10 | Soak 24 h execution in stable environment | **Pending** | Enhanced `Run-TaraLinkL1Soak.ps1`; 15 s validation only |
| AC-L1.2-11 | Git pre-commit review and commit plan (no commit/push) | Pass | `GIT_PRE_COMMIT_REVIEW.md`; no commit/push/merge/tag performed |
| AC-L1.2-12 | L2 decision design review (D-01/D-04/D-05/D-06/D-10 + single-use consistency) | Pass (proposals) | `L2_DECISION_REVIEW.md`; no L2 code |
| AC-L1.2-13 | Production release checklist updated with actual evidence/Pending | Pass | `MVP_RELEASE_CHECKLIST.md` + this table |

**Overall:** Development Ready remains Approved; QA/Pilot conditionally approved with staging gates; **Production Ready remains Not Approved** pending staging execution, real DNS/TLS, official fixed-rate load analysis, 24 h soak, backup/migration/rollback drill evidence, and release/security approvals.

## L2 Acceptance Criteria & Evidence (2026-12-28)

| Criterion | Result | Evidence |
| --- | --- | --- |
| QR generation PNG/SVG short-URL-only + customization/logo/templates/bulk ZIP | Pass | `LinkL2QrAndBulkTests`, ZXing decode tests, QR tests |
| Password-protected links (SQL PBKDF2 hash, no leak, CSRF, rate limit, revocation, FA/EN) | Pass | `LinkL2SecurityTests`, `LinkL2ResolverProxyTests`, snapshot hash absence test |
| Single/Limited-Use atomic SQL consumption, idempotency, fail-closed, HEAD/prefetch/bot safe | Pass (LocalDB/automated) | `LinkConcurrencyTests` (20-way SQL race + same-key), Proxy L2 usage tests; real SQL 2022 staging pending LINK-OPS-002 |
| Scheduled links/advanced expiration UI/API/resolver | Pass | `secure.vue`, Link update/validity tests, existing validity resolver behavior |
| Access policies CIDR/device/browser/OS/country/bot + link rate limit | Pass | `LinkL2SecurityTests`, `LinkL2ResolverProxyTests`, GeoIP/CIDR/UA unit tests |
| Analytics advanced dimensions/daily-hourly rollups/dedup/late events/backfill/reconcile | Pass (automated) | `LinkL2AnalyticsTests`, `LinkL2InfrastructureTests`; real SQL 2022 staging pending |
| Retention 90 days raw / 24 months aggregates configurable, raw purge preserves aggregates | Pass | `LinkL2AnalyticsTests`, `LinkAnalyticsRollupService.RunRetentionAsync` |
| RabbitMQ pipeline retry/dedup/DLQ/bounded buffer/fallback/redirect independence | Pass (automated/fake broker); real broker lab pending | `LinkL2InfrastructureTests`; real RabbitMQ staging pending |
| Bulk import/export CSV/XLSX, jobs/progress/cancel/error report/download, formula/zip/password-column protections | Pass | `LinkL2QrAndBulkTests`, `LinkImportExportService` |
| Redis distributed rate limiting/cache optional, failure semantics, no normal-link dependency | Pass (automated/fake limiter + Redis outage fallback); real Redis lab pending | `LinkL2ResolverProxyTests`, `LinkL2InfrastructureTests` |
| Moderation blocklist/quarantine/abuse + quarantine excluded from publish | Pass | `LinkL2SecurityTests`, `LinkSnapshotCompiler` quarantine filter |
| L2 Frontend pages/locales/permission-aware/feature-gated | Build Pass; browser E2E pending | `npm run build`; planned L2 browser E2E before UI acceptance |
| Full regression (L1 + YARP + snapshot compatibility + OpenAPI + dependency audit) | Pass | Full test runs; `LinkSnapshotTests` canonical compatibility; vulnerability scan clean |
| Security review / L2 acceptance | Conditional for development; staging/sign-off pending | `PHASE_L2_REPORT.md`, `SECURITY_REVALIDATION_REPORT.md`, future staging evidence |

**L2 Production Release criteria remain open** until independent staging evidence for `LINK-OPS` + L2-specific RabbitMQ/Redis/GeoIP/SQL 2022 labs, L2 browser E2E, HTTPS load/soak and security sign-off are attached. No Production approval is implied by L2 development acceptance.

## L3 Acceptance Criteria & Evidence (2026-12-28)

| Criterion | Result | Evidence |
| --- | --- | --- |
| AC-L3-01 declarative safe rules + shared engine/simulator | Pass (Development) | Shared pure `LinkRoutingEngine`; `LinkRoutingEngineTests`; `LinkL3ApiTests` simulator; E2E simulator matched/unmatched; `ROUTING_RULES_CATALOG.md` |
| AC-L3-02 priority/order/deterministic tie-break | Pass | Priority then Id for rules/destinations; unit tests conflict/order; reorder API test |
| AC-L3-03 algorithm coverage (priority/weighted/WRR/stable/percentage/time/manual/health) | Pass (Development; RR/WRR/WeightedRandom per-node state documented) | `LinkRoutingEngineTests` statistical bounds, deterministic stable, manual/time; proxy stable test |
| AC-L3-04 health-based selection/failover + fallback | Pass (Development) | Unit health eligibility; proxy failover/fallback tests; E2E override/health; `FAILOVER_STRATEGY.md` |
| AC-L3-05 recovery/threshold/cooldown/degraded/stale | Pass (Development automated) | Unit staleness/requireHealthy/degraded; health service transitions/probe tests; real probe lab pending |
| AC-L3-06 SSRF/rules/tenant isolation security | Pass (Development) | `LinkL3HealthProbeTests`, `LinkL3ApiTests` permission/isolation, proxy disallowed header test; `SECURITY_THREAT_MODEL.md` |
| AC-L3-07 publish/rollback snapshot integration | Pass (Development) | Snapshot compiler + L3 validate endpoint; E2E publish→resolver; L2 publish/rollback tests pass; `SMART_ROUTING_DESIGN.md` |
| AC-L3-08 rollback/restore previous version | Pass (L1/L2 pipeline preserved + L3 snapshot fields) | Existing snapshot publish/rollback tests in unit; L3 E2E publish; actual staging LKG drill pending LINK-OPS-010 |
| AC-L3-09 Control Plane HA / multi-node snapshot consistency | Partial/Pending | Stateless shared engine + existing snapshot/LKG pipeline; multi-node real staging/LKG consistency remains Pending operational |
| AC-L3-10 A/B experiment lifecycle/rollback/stable assignment/Conversion | Pass (Development automated) | Unit experiment assignment; API lifecycle/conversions/idempotency/honest analytics; proxy split; E2E UI lifecycle; `AB_TESTING_DESIGN.md` |
| AC-L3-11 L3 frontend pages FA/EN RTL/LTR dark/light responsive permission-aware | Pass (local browser E2E) | 7 pages + rule builder component; E2E 2/2 incl. FA/EN light/dark, mobile, viewer read-only; 14 screenshots |
| AC-L3-12 health state fail-closed 503 (no silent fallback) | Pass | Proxy all-unhealthy 503 EN/FA test; unit no-destination; branded error |
| AC-L3-13 algorithm determinism/statistical distribution | Pass (automated) | Unit weighted 90/10 bounds, WRR 2:1 near-exact, stable reassignment bounds, percentage bounds |
| AC-L3-14 regression existing TARA | Pass (local) | Unit 197 pass; Proxy 33 pass/1 skip; PoC 3 pass/2 skip; L2 E2E 3/3; Console build; OpenAPI; scan clean |

**L3 Production Release remains Not Approved:** staging/real infrastructure evidence for `LINK-OPS-001..011` (SQL Server 2022 migration/backup, HTTPS load/soak, multi-node, real outbound health probes, security sign-off) is still Pending. No L4 implementation is included.

## L4 Addendum (2026-12-28) - Acceptance Criteria Status

| AC | Criterion (summary) | Evidence | Status |
| --- | --- | --- | --- |
| AC-L4-01 | Tenant/env policies and non-weakening effective merge; isolation | `LinkL4ApiTests` policy test; UI/E2E | Implemented / Automatically Tested / Locally Validated |
| AC-L4-02 | Quotas enforced with 409/429/Retry-After; concurrent creates serialized in process | API tests; documented multi-node Pending | Implemented / Automatically Tested |
| AC-L4-03 | API consumer lifecycle: one-time secret, hash, scopes, IP, expiry, rotation/revocation immediate | API tests + E2E old key 401/new key 200 | Implemented / Automatically Tested / Locally Validated |
| AC-L4-04 | Lifecycle events via outbox; idempotent fan-out; event catalog | API tests, E2E link-created event | Implemented / Automatically Tested / Locally Validated; real RabbitMQ Pending |
| AC-L4-05 | Webhooks signed/retried/DLQ/replay/SSRF controls; test delivery | API tests incl. HMAC/redaction/SSRF; E2E loopback signature verification | Implemented / Automatically Tested / Locally Validated |
| AC-L4-06 | Notification rules and honest RASA boundary; real RASA explicitly Pending | API tests; E2E history Simulated/rasa-testdouble | Implemented for adapter + test double; real RASA Pending |
| AC-L4-07 | Tenant usage/dashboard/service status isolation | API tests + E2E dashboard KPIs/quotas; viewer/tenant restrictions | Implemented / Automatically Tested / Locally Validated |
| AC-L4-08 | Observability/runbook/DR readiness | Docs/hooks/runbook additions; PRTG/DR/backup lab Pending | Partial / Pending operational validation |
| AC-L4-09 | Policy/quota management UI permission-aware | E2E policies/quotas; viewer forbidden | Implemented / Locally Validated |
| AC-L4-10 | Campaigns/UTM/conversions/analytics honest | API tests + E2E campaign/UTM/conversion flow | Implemented / Automatically Tested / Locally Validated |
| AC-L4-11 | API consumers/webhooks UI permission-aware, secret shown once, delivery history | E2E admin + viewer restrictions | Implemented / Locally Validated |
| AC-L4-12 | Integration contracts/mock/SDKs documented; external contracts not claimed | .NET SDK tests 3; TS build+tests 3; docs; real RASA/JAM/LMS/TMS/RAAVI/CDN Pending | Partial (SDK/docs/RASA port/test double); external Pending |
| AC-L4-13 | RAAVI/CDN signed AuthZ integration | Not implemented | Pending |
| AC-L4-14 | L4 regression/load/soak/security review/release readiness | Unit 208/208, proxy 33+1skip, PoC 3+2skip, L4 E2E 2/2, regression E2E, build, OpenAPI, vuln scan; staging/load/soak/independent security Pending | Local verification Done; Staging/Production Pending |

## RC Addendum (2026-12-28)

RC-15 acceptance gate evaluation recorded in `FINAL_DEVELOPMENT_ACCEPTANCE.md`: criteria 1-18 assessed with concrete evidence: code/docs match, 0 open Critical/High code findings (local), multi-node worker safety via SQL tests + two-process lab (9/9), hard quota race tests + lab (9/9), .NET tests 217/217 + proxy 33+1skip + PoC 3+2skip, combined Browser E2E 10/10, SDK real local API validation, OpenAPI unchanged/contract tests pass, no pending EF model changes, vulnerability scan clean, performance local profile assessment + documented Pending owner decision for 2000 RPS saturation/remaining profiles, architecture/hot path preserved, limitations/integration matrix documented, RC package locally built/validated, final docs aligned, evidence recorded, Git clean local commits. Staging/Production acceptance gates remain Pending/No-Go; owner decisions listed in final acceptance.