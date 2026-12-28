# نقشه راه (Roadmap) — TARA Link

> به‌روزرسانی: 2026-12-27 — MVP Development پذیرفته شد (`MVP_DEVELOPMENT_ACCEPTANCE.md`)؛ اعتبارسنجی عملیاتی در مسیر مستقل `MVP_OPERATIONAL_BACKLOG.md`؛ L2 فقط پس از Git Checkpoint مستقل و تأیید مالک آغاز می‌شود.

## نمای کلی

```mermaid
timeline
  title نقشه راه TARA Link
  section L0
    Discovery و Architecture : مستندات، ERD، API، Threat Model، Backlog
  section L1
    MVP Development : دامنه، لینک، Resolver، پنل، API، Analytics پایه، Hardening
  section Release Validation
    مسیر مستقل عملیاتی : Staging، DNS/TLS، Multi-Node، Load، Soak، Backup/Restore، Rollback، Security
  section L2
    Advanced Link Management : QR، Password، Single/Limited-Use، Scheduled، Access Policy، Analytics، Import/Export، Redis/RabbitMQ
  section L3
    Smart Routing : چند مقصد، قوانین، الگوریتم‌ها، A/B، Health/Failover
  section L4
    Enterprise : Tenant Policy/Quota، Event/Webhook، API Consumer، Campaign، Integration واقعی
```

## فازها و مسیرهای موازی

### L0 — Discovery & Architecture Design (تکمیل‌شده)
- **خروجی:** مستندات این پوشه، گزارش L0، ADRها.
- **وضعیت:** تکمیل‌شده.

### L1 + L1.1 + L1.2 — URL Shortener MVP (MVP Development Accepted)
- **ارزش:** ساخت/مدیریت/Redirect لینک کوتاه با امنیت، RBAC/Tenant، Snapshot/LKG، Analytics پایه، UI FA/EN.
- **وضعیت پذیرش:** MVP Development = Accepted؛ QA Readiness = Conditionally Accepted؛ Pilot Readiness = Conditionally Accepted؛ Production Readiness = Pending؛ Operational Validation = Pending.
- **پذیرش توسعه:** AC-L1-01..20 و Hardeningهای L1.1/L1.2 با شواهد در `PHASE_L1_2_REPORT.md`، `E2E_TEST_REPORT.md`، `CONCURRENCY_TEST_REPORT.md`، `HA_VALIDATION_REPORT.md`.
- **Feature Flag:** `Tara:Link:Enabled=false` و `Tara:Link:ResolverEnabled=false` در Production تا تأیید Release Validation.
- **Rollback:** خاموش‌کردن Flag + بازگشت Configuration منتشرشده یا Rollback Endpoint؛ هماهنگی LKG در بازگشت Binary طبق `PHASE_L1_2_REPORT.md`.
- **فاقد فاز تکمیلی اضافی:** فعالیت‌های باقی‌مانده MVP به‌عنوان مسیر مستقل Release Validation مدیریت می‌شوند.

### Operational Validation Track — MVP Release Validation (مستقل)
- **هدف:** تکمیل شواهد واقعی محیط Staging/Production-like برای رفع Production Readiness = Pending.
- **Backlog:** `LINK-OPS-001..011` در `MVP_OPERATIONAL_BACKLOG.md` (Staging، SQL Migration، DNS/TXT، TLS، Trusted Proxy، Backup/Restore، Multi-Node، HTTPS Load، Soak 24h، Rollback Drill، Final Security Review).
- **وضعیت:** همه Pending؛ هیچ‌کدام بدون شواهد واقعی Completed اعلام نمی‌شوند؛ همگی Production Release Blocker هستند.
- **موازی با L2:** این مسیر پس از Git Checkpoint MVP فعال می‌ماند و با شروع توسعه L2 حذف یا فراموش نمی‌شود؛ L2 ناتمام وارد نسخه قابل انتشار MVP نمی‌شود.

### L2 — Advanced Link Management (برنامه‌ریزی‌شده؛ Not Started)
- **ارزش:** کنترل‌های امنیتی پیشرفته، QR/Excel، Single/Limited-Use، Scheduled Links، Advanced Access، Analytics کامل و Retention، Redis/RabbitMQ.
- **پیش‌نیاز شروع:** تأیید و ایجاد **MVP Git Checkpoint مستقل و قابل بازیابی** + تأیید صریح شروع L2 + شاخه توسعه مستقل (`L2_DECISION_REVIEW.md` and `L2_IMPLEMENTATION_PLAN.md`).
- **تصمیم‌های پایه:** D-01 (SQL authoritative atomic usage؛ Redis cache/rate limit/distributed controls مجاز، Fail-Closed، بدون SQL/Redis اجباری در Redirect عادی)، D-04 (QRCoder/ZXing.Net/ClosedXML پس از License/Security/Dependency/.NET 10/Maintenance Review)، D-05 (Password Hash فقط SQL؛ بدون Snapshot/Log/Analytics؛ Rate Limit؛ Revocation/Cache Invalidation)، D-06 (RabbitMQ/Outbox/Event Management موجود؛ Async/Batch/Dedup/Retry/DLQ؛ اختلال Analytics متوقف‌کننده Redirect نباشد)، D-10 (پیش‌فرض Raw Events 90 روز، Aggregated 24 ماه، قابل تنظیم؛ Cleanup/Index/Rollup/DB Growth).
- **Backlog:** `PRODUCT_BACKLOG.md` بخش L2 شامل `LINK-L2-001..019` (شامل Scheduled Links، Bot/Device/GeoIP، Retention و Redis/Distributed Rate Limiting).
- **پذیرش:** ACهای L2 + تست‌های خودکار L2 + Security Review + Load/Stress/Soak؛ شواهد Staging/Production همچنان از `LINK-OPS` مدیریت می‌شوند.
- **Rollback:** Flagهای مستقل هر قابلیت (`Qr`, `Password`, `Usage`, `Scheduled`, `AccessPolicy`, `Analytics`, `Cache`, `Redis`, `RabbitMq`, `Retention` حسب مورد) پیش‌فرض خاموش.

### L3 — Smart Link Routing
- **ارزش:** مسیریابی هوشمند مقصد برای کمپین/زبان/دستگاه/زمان/سلامت با A/B Testing.
- **پیش‌نیاز:** پذیرش L2 و تأیید معماری Probe Worker/Policy مقصد؛ خارج از محدوده MVP/L2.
- **پذیرش:** AC-L3-01..14، آزمون آماری توزیع وزن، Failover/Recovery، SSRF/Rule Security.

### L4 — Enterprise Link Platform
- **ارزش:** حاکمیت چند‌مستأجری، Quota، یکپارچگی سازمانی، Webhook، API Consumer و کمپین.
- **پیش‌نیاز:** پذیرش L3؛ دسترسی Integration یا Pending مستند.
- **پذیرش:** AC-L4-01..14؛ حداقل یک Integration واقعی آزموده‌شده یا Pending مستند.

## ترتیب پیشنهادی انتشار (Release Train)

| انتشار | محتوا | Gate |
| --- | --- | --- |
| `v0.4-link-l1` (MVP Checkpoint) | L1 + L1.1 + L1.2 با Flag خاموش پیش‌فرض | تأیید مالک + `MVP_GIT_CHECKPOINT_PLAN.md` + AC-L1 + Regression |
| MVP Release Validation | فعال‌سازی کنترل‌شده Staging/Pilot | `LINK-OPS-001..011` و شواهد واقعی؛ Production تا تکمیل همه Blockerها Pending |
| `v0.5-link-l2` (شاخه مستقل) | QR، کنترل‌های حساس/دسترسی، Scheduled، Analytics کامل/Retention، Bulk/Excel، Redis/RabbitMQ | Git Checkpoint MVP + تأیید شروع L2 + AC-L2 + Load/Soak + Security |
| `v0.6-link-l3` | Smart Routing/A-B/Health | پذیرش L2 + AC-L3 + Statistical/Security |
| `v0.7-link-l4` | Enterprise/Integrations/Webhook/Consumers | پذیرش L3 + AC-L4 + E2E واقعی |

> شماره نسخه‌ها پیشنهادی هستند و با نسخه‌بندی محصول TARA تنظیم می‌شوند.

## برنامه توسعه موازی

- **مسیر MVP Release Validation:** پس از Git Checkpoint مستقل MVP روی نسخه/شاخه MVP ادامه می‌یابد؛ وظیفه آن تکمیل `LINK-OPS-001..011` و رفع Production Pending است.
- **مسیر L2 Development:** فقط پس از تصویب Checkpoint و شروع L2 روی شاخه مستقل آغاز می‌شود؛ هیچ قابلیت ناتمام L2 وارد نسخه قابل انتشار MVP نمی‌شود؛ ادغام L2 به شاخه MVP فقط بعد از پذیرش L2 و به‌صورت انتخابی/با Flag انجام می‌شود.
- **قاعده توقف:** تا زمان ایجاد Checkpoint مستقل و قابل بازیابی MVP، هیچ کد L2 نوشته نمی‌شود.

## مدیریت وابستگی‌ها و ریسک‌های زمان‌بندی

- **مسیر بحرانی L1:** تکمیل‌شده؛ باقی‌مانده فقط اعتبارسنجی عملیاتی محیط واقعی است.
- **ریسک L2 Packages:** تأیید QRCoder/ZXing.Net/ClosedXML و لایسنس/امنیت/سازگاری .NET 10 پیش از کدنویسی.
- **ریسک Redis/SQL Usage:** مصرف سخت Single/Limited-Use باید اتمیک و SQL-authoritative باشد؛ Redis Failover نباید Reuse ایجاد کند؛ SLO نیازمند Benchmark است.
- **ریسک Performance محلی:** 2000 RPS اشباع/صف و 5000 RPS محلی Fail شده؛ بدون پروفایل و شاهد Staging تغییر Kestrel/Runtime مجاز نیست و نتیجه محلی ظرفیت Production نیست.
- **ریسک Integration واقعی L4:** دسترسی سامانه‌ها باید در ابتدای L4 مشخص شود.
- **ریسک Operational Gate:** شروع L2 نباید مسیر `LINK-OPS` را متوقف یا کم‌اهمیت کند.

## معیارهای توقف/تجدیدنظر (Stop/Go)

- هر فاز فقط با تکمیل ACهای فاز قبل و تأیید صریح آغاز می‌شود؛ L2 پس از MVP Git Checkpoint.
- هر تغییر امنیتی/معماری/پکیج جدید نیازمند ADR/تأیید پیش از کد است.
- هر Regression در قابلیت‌های حیاتی TARA = توقف فاز تا رفع و اثبات مجدد.
- Production Release فقط با شواهد واقعی `LINK-OPS-001..011` و Sign-off امنیتی/عملیاتی.

## L2 Implementation Status Update (2026-12-28)

- **MVP Git Checkpoint:** local commit `09d8c0b591481003364f90a591eccf5956f6b6e0` on `feature/tara-link-mvp`; see `MVP_CHECKPOINT_REVIEW.md`.
- **L2 Development:** implemented on separate branch `feature/tara-link-l2` per owner approval; `LINK-L2-001..019` implemented at development scope; see `PHASE_L2_REPORT.md`.
- **L2 tests:** Unit 178 passed / 0 failed; Proxy 26 passed / 1 skip; PoC 3 passed / 2 skip; OpenAPI 3 passed; vulnerability scan clean.
- **Operational validation:** `LINK-OPS-001..011` remain Pending on the MVP Release Validation Track; L2 staging labs (RabbitMQ/Redis/GeoIP/SQL 2022), HTTPS load/soak and L2 browser E2E pending.
- **Production:** still Not Approved/Pending.
- **L3/L4:** Not Started; awaiting owner approval after L2 review.

## L3 Implementation Status Update (2026-12-28)

- **L3 Development:** implemented on separate branch `feature/tara-link-l3` (base L2 review head `e02d490`) per owner approval; `LINK-L3-001..014` implemented at development scope; see `PHASE_L3_REPORT.md`.
- **L3 backend commit:** `17d8d0a`; **L3 console/E2E commit:** `4d8a86a`; **L3 docs commit:** this docs boundary contains `PHASE_L3_REPORT.md` and L3 design/updates. Local commits only; no Push/Merge/Tag.
- **L3 automated evidence:** Unit 197 passed/0 failed; Proxy 33 passed/1 existing skip; PoC 3 passed/2 existing skips; OpenAPI contract pass; vulnerability scan clean; Console build pass (237 precache entries).
- **L3 browser E2E:** L3 spec 2/2 passed real Chrome (1.7m, 14 screenshots); L2 regression 3/3 passed (2.1m).
- **Staging / Operational:** SQL Server 2022 migration, external health probe network, multi-node snapshot/health propagation, HTTPS load/24h soak, alert delivery and final security review remain Pending via `LINK-OPS-001..011`.
- **Production:** Not Approved / Pending; L3 feature flags default off.
- **L4:** Not Started; awaiting explicit owner approval after L3 review.

## L4 Addendum (2026-12-28) - Roadmap Status

Phase L4 (Enterprise Integration & Automation) local development is **Implemented / Automatically Tested / Locally Validated** on independent branch `feature/tara-link-l4` (local commits only; no push/merge/tag/Production change). Delivered: enterprise policies/quotas, applications/ownership, API consumers, outbox event fan-out + signed webhooks, RASA notification boundary with honest test double, campaigns/UTM/conversions, scheduled reports, lifecycle automation, enterprise dashboard, developer docs and .NET/TS SDKs. **Not yet achieved:** Staging Validated, Production Ready. Next gate requires owner review/approval, staging deployment/validation, real RASA/RabbitMQ/external webhook receiver labs, multi-node worker/lease/quota design, secret rotation drills, DR/backup-restore, load/soak, and independent security review (`LINK-OPS-001..011` + L4 ops items). Production feature flags remain off.

## RC Addendum (2026-12-28)

Final development review/hardening/RC completed locally on `feature/tara-link-release-candidate` (branch from L4 `12e4981`). Development status: **Development Complete (local, conditional on owner review)**; RC: **Prepared/Locally Validated**; Staging: **Not Started/Not Validated**; Production: **Not Ready**. Next required phase is owner-approved Staging preparation/validation (real SQL Server 2022/RabbitMQ/Redis/RASA/TLS/multi-host/load/soak/DR/secret rotation/independent security), not new feature development. No L5 scope defined; production flags remain off and no Push/Merge/Tag/Production action performed.