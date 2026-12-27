# برنامه اجرایی (Implementation Plan) — TARA Link

> نسخه: L0 / 2026-12-27  
> این برنامه بر اساس چرخه Analyze → Design → Plan → Implement → Build → Test → Security Review → Code Review → Regression → Documentation → Report → Release Readiness برای هر بسته کوچک تنظیم شده است.

## ۱. اصول اجرا

- در هر نوبت فقط **یک Work Item** از Backlog با Dependencyهای Completed اجرا می‌شود.
- پیش از کد: مطالعه کد مرتبط، شناسایی کامپوننت‌های قابل استفاده مجدد، فهرست فایل‌های قابل تغییر، Acceptance Criteria و اثر بر قابلیت‌های موجود.
- پس از کد: Build، تست‌های مرتبط، Regression لازم، رفع خطا، به‌روزرسانی مستندات، گزارش واقعی.
- هیچ آیتمی بدون تست/شواهد Completed نمی‌شود؛ تست اجرانشده موفق اعلام نمی‌شود.
- تغییرات امنیتی/API/Schema/معماری/پکیج جدید نیازمند تأیید و در صورت لزوم ADR است.

## ۲. ترتیب اجرای L1 (پیشنهادی)

| گام | Work Item | خروجی | Gate کوچک |
| --- | --- | --- | --- |
| 1 | LINK-L1-001 | Flagها، اسکلت Module، پروژه `TARA.LinkResolver`، ثبت DI | Flag خاموش Regression سبز |
| 2 | LINK-L1-002 | Schema `links` و Migration Additive | Migration روی SQL واقعی موفق |
| 3 | LINK-L1-003 | قواعد مشترک Slug/URL/Query + Unit Tests | همه تست‌های قواعد سبز |
| 4 | LINK-L1-004 | API دامنه‌ها | CRUD + Unique + Delete Guard + Tenant |
| 5 | LINK-L1-005 | تأیید TXT/Admin و متادیتای گواهی | Pending→Verified + Audit |
| 6 | LINK-L1-014 (بخش Permission پایه) | Permission Catalog/Policy/Tenant Context/Redaction | تست‌های RBAC/Tenant سبز |
| 7 | LINK-L1-006 | CRUD لینک + Idempotency/Concurrency/Slug | تست‌های TC-01..06, 18..20 |
| 8 | LINK-L1-007 | Lifecycle/Bulk | تست TC-08, 09, 11 |
| 9 | LINK-L1-008 | Category/Tag | CRUD + Filter |
| 10 | LINK-L1-009 | Query Policy Backend | تست TC-21, 24, 25 |
| 11 | LINK-L1-010 | `LinkSnapshotCompiler` + `LinkLkgWriter` + Publish/Rollback | Snapshot/Rollback Integration |
| 12 | LINK-L1-011 | `TARA.LinkResolver` Provider/Middleware | Host/Slug/Reserved/Restart/Checksum |
| 13 | LINK-L1-012 | Redirect/Status/Error Pages | همه کدهای وضعیت + CSP/برند |
| 14 | LINK-L1-013 | Event Sink + Ingestion + Analytics پایه | Buffer/Drop/Dedup/Privacy |
| 15 | LINK-L1-015, 016 | Frontend اسکلت و صفحات | FA/EN/RTL/Dark/Responsive |
| 16 | LINK-L1-017 | Metrics/Health Details | متریک + Readiness |
| 17 | LINK-L1-018 | Deployment/Config/Runbook docs | Dry-run نصب/ارتقا |
| 18 | LINK-L1-019 | تست‌های کامل L1 + رفع Baseline OpenAPI | CI سبز |
| 19 | LINK-L1-020 | Regression/Performance Smoke/Security Review/گزارش | Gate L1 |

## ۳. ترتیب اجرای L2

1. تأیید D-01، D-04، D-05، D-06، D-10 و ADRهای 05/06/10 پیش از کد.
2. LINK-L2-003 (رمزدار) و LINK-L2-004 (مصرف اتمیک) با Redis و Fail-Closed + تست‌های امنیتی.
3. LINK-L2-005 (کنترل‌های دسترسی) و LINK-L2-013 (Blocklist/Quarantine/Abuse).
4. LINK-L2-006/007/008 (Analytics Pipeline/Engine/Dashboard/Export) و LINK-L2-009/010 (Bulk/Import/Export).
5. LINK-L2-001/002 (QR) و LINK-L2-014 (UI).
6. LINK-L2-011/012 (Cache/Load/Stress/Soak) و LINK-L2-015/016 (تست/پذیرش).

## ۴. ترتیب اجرای L3

1. LINK-L3-001/002 (Destinations/Rules) → LINK-L3-003 (Compiler/Evaluator/Algorithms) → LINK-L3-004 (Simulator).
2. LINK-L3-006/007 (Health/Failover) و LINK-L3-008 (Snapshot/Rollback).
3. LINK-L3-005 (A/B/Conversion) و LINK-L3-009 (Reports).
4. LINK-L3-010 (UI)، LINK-L3-011 (Observability)، LINK-L3-012/013/014 (Security/Tests/Acceptance).

## ۵. ترتیب اجرای L4

1. LINK-L4-001/002 (Tenant Policies/Quota) → LINK-L4-003 (Events/Outbox/Inbox) → LINK-L4-004 (Webhook).
2. LINK-L4-005 (API Consumers) و LINK-L4-006 (Campaign).
3. LINK-L4-007 (Contracts/Mock/SDK) → LINK-L4-008 (RASA) و LINK-L4-009/010 (CDN/RAAVI/JAM/LMS/TMS).
4. LINK-L4-011/012 (UI/Usage) → LINK-L4-013 (Security/Tests) → LINK-L4-014 (Ops/DR) → LINK-L4-015 (Acceptance).

## ۶. تصمیم‌های باز نیازمند تأیید پیش از فاز مربوط

| شناسه | تصمیم | فاز اثر | پیشنهاد سند | مالک |
| --- | --- | --- | --- | --- |
| D-01 | استثنای Redis Fail-Closed در Hot Path برای لینک‌های حساس/محدود | L2 | پذیرش با محدودیت به لینک‌های حساس و مستندسازی SLO/DR (`ADR-LINK-05`) | Architect / Security |
| D-02 | Environment Scope در API | L1 | `/api/v1/environments/{environmentId}/links` مطابق Convention | Architect / API Owner |
| D-03 | سیاست Slug حذف‌شده | L1 | Tombstone تا Purge صریح؛ عدم آزادسازی خودکار | Product / Architect |
| D-04 | بسته‌های `QRCoder`, `ZXing.Net`, `ClosedXML` | L2 | افزودن با Pin/Scan/لایسنس (`ADR-LINK-10`) | Architect |
| D-05 | محل Verifier رمز | L2 | Hash در SQL + Redis، نه Snapshot (`ADR-LINK-05`) | Security |
| D-06 | Transport Analytics | L1/L2 | Ingestion HTTP در L1؛ RabbitMQ در L2 با Fallback/Drop | Architect |
| D-07 | TLS/گواهی دامنه | L1 | عملیات با IIS/Windows Cert Store؛ TARA فقط متادیتا (`ADR-LINK-12`) | DevOps / Security |
| D-08 | رفع Baseline OpenAPI ناموفق | L1 | Export/همگام‌سازی نسخه در ابتدای L1 یا بسته مستقل با تأیید | Tech Lead |
| D-09 | نقش‌های جدید Link | L4 | Permission Claim + نگاشت نقش‌های موجود؛ نقش‌های جدید اختیاری | Product / Security |
| D-10 | Retention/حجم Raw Events | L2 | سیاست کوتاه‌تر Raw یا Sample پس از Benchmark | Data Owner / Architect |
| D-11 | محل Probe Worker Health (L3) | L3 | Node Agent با گزارش به Control Plane (نزدیک‌تر به شبکه Data Plane) | Architect |
| D-12 | مدل API Consumer (توسعه Gateway API Key یا جدول جدید) | L4 | جدول `links.ApiConsumers` برای عدم تغییر رفتار Gateway موجود | Architect |

## ۷. ریسک‌ها و راهکار کاهش

| ریسک | احتمال | اثر | کاهش |
| --- | --- | --- | --- |
| تداخل Resolver با مسیرهای موجود | متوسط | بالا | Host اختصاصی، Reserved paths، تعارض Host رد در Publish، Regression اجباری |
| پیچیدگی Snapshot/Rollback سه‌فایلی | متوسط | بالا | تست Integration Rollback؛ Checksum؛ Readiness Fail-Closed |
| رد شدن Redis در Hot Path | متوسط | بالا (L2) | طراحی جایگزین/محدودسازی مستند قبل از L2؛ تصمیم زودهنگام D-01 |
| حجم داده Analytics | بالا | متوسط | Retention، Sample/حذف Raw، Rollup، Partitioning در صورت اثبات |
| نبود سامانه واقعی برای E2E L4 | متوسط | متوسط | Mock/Contract + ثبت Pending؛ تعیین مالک دسترسی در ابتدای L4 |
| Packagهای QR/Excel | کم | متوسط | تأیید زودهنگام؛ جایگزین داخلی در صورت رد |
| افت Performance Proxy | کم | بالا | Baseline و Load Test قبل/بعد؛ Middleware سبک؛ بدون Allocation سنگین |
| افشای Secret در Audit | متوسط | بالا | Redaction در L1؛ تست‌های اختصاصی |
| Baseline CI ناموفق | قطعی | متوسط | رفع D-08 در ابتدای L1 |

## ۸. قواعد گزارش‌دهی

پایان هر فاز گزارش با قالب استاندارد (Phase ID, Status, Implemented, Reused, New, Modified, Migrations, API/Frontend Changes, Test Results, Security Review, Performance, Regression, Known Issues, Pending Decisions, Technical Debt, Deployment Requirements, Rollback, Acceptance Criteria, Next Phase Readiness) با مقادیر واقعی ارائه می‌شود.

## ۹. وضعیت آمادگی L1 (پس از L0)

- **آماده:** معماری، مدل داده، API Contract، ADRها، Backlog، Test Plan، Acceptance Criteria.
- **نیازمند تصمیم کاربر پیش از کد:** D-02، D-03، D-08، D-09 (و در صورت تمایل D-07)؛ D-01/D-04/D-05/D-06/D-10 می‌توانند تا ابتدای L2 باز بمانند اما بهتر است زودهنگام تعیین شوند.
- **ریسک Baseline:** یک تست از پیش ناموفق OpenAPI باید در ابتدای L1 (با تأیید) رفع شود.
- **شروع پیاده‌سازی L1 فقط پس از تأیید صریح کاربر.**
