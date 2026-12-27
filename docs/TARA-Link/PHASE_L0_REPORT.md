# گزارش پایان فاز L0 — TARA Link

```text
Phase ID: L0
Phase Name: Discovery & Architecture Design
Implementation Status: Completed (Documentation/Design only — no L1-L4 code)
Git Branch / Commit: main / c9b8354 (+ existing local working-tree changes not made by L0)
```

## Implemented Features

- ارزیابی کامل و مستند ۳۰ قابلیت معماری موجود TARA با شواهد فایل/کد.
- Gap Analysis با ۳۰ شکاف، درجه اهمیت، فاز و راهکار.
- معماری پیشنهادی TARA Link با تطبیق دقیق روی Solution واقعی (Modular Monolith + یک کتابخانه Data Plane به نام `TARA.LinkResolver`).
- مدل داده و ERD برای Schema جدید `links` در SQL Server 2022.
- قرارداد API با Environment Scope مطابق Convention موجود + OpenAPI معتبر MVP (`openapi.yaml`) + نگاشت مسیرهای پیشنهادی سند.
- Threat Model (T-01..T-30)، Permission Matrix، Integration Design، Test Plan و Acceptance Criteria برای L1-L4.
- Product Backlog با شناسه‌های ثابت `LINK-L0-*` تا `LINK-L4-*`، WBS، Roadmap و Implementation Plan.
- ۱۲ ADR (`ADR-LINK-01..12`) و مستندات Deployment/Operations/Troubleshooting/Changelog.
- ثبت Baseline واقعی Build/Test.

## Reused Existing Components

- تفکیک Control Plane / Data Plane و دو Host موجود (`TARA.Management.API`, `TARA.Proxy.Host`).
- YARP و Pipeline/Health/Balancing/Gateway موجود (بدون تغییر برنامه‌ریزی‌شده).
- EF Core 10 + SQL Server 2022 و Migrationهای موجود.
- JWT/OIDC/mTLS، RBAC موجود (با توسعه Additive به Permission Claim)، Audit/Activity Logging.
- جدول `gateway.Tenants`، Outbox و RabbitMQ Publisher، Redis Rate Limiter الگو.
- Snapshot/Publish/Rollback/LKG، Approval Production، Maintenance Window و GitOps Export.
- Telemetry/OpenTelemetry/Correlation ID/Health endpoints.
- Vue 3 + Vuetify 3 (قالب Materialize)، i18n FA/EN، RTL/LTR، Dark/Light، کامپوننت‌های `Tara*`.
- اسکریپت‌های Deployment سرویس‌ها و بسته سایت IIS.

## New Components (Design only — not implemented yet)

- پروژه Class Library `src/DataPlane/TARA.LinkResolver/` (Resolver، Policy Provider، Redirect، Event Sink) — L1.
- ماژول `Links` در `TARA.Domain` / `TARA.Application` / `TARA.Persistence` / `TARA.Management.API` — L1+.
- قراردادهای `TARA.Contracts/Links` و قواعد `TARA.Common/Links` — L1.
- Schema `links` و جداول L1-L4 — L1+.
- `LinkSnapshotCompiler` + `LinkLkgWriter` (`links.json`) — L1.
- صفحات و منوی Link در Console — L1+.
- متریک‌های `TARA.Link` و `/health/details` — L1.

## Modified Files

- **هیچ فایل کد/Config/Migration تغییر نکرد.**
- فایل‌های جدید مستندات (تنها تغییرات L0):
  - `docs/TARA-Link/README.md`
  - `docs/TARA-Link/PHASE_L0_REPORT.md`
  - `docs/TARA-Link/CURRENT_ARCHITECTURE_ASSESSMENT.md`
  - `docs/TARA-Link/GAP_ANALYSIS.md`
  - `docs/TARA-Link/PRD.md`
  - `docs/TARA-Link/SRS.md`
  - `docs/TARA-Link/SAD.md`
  - `docs/TARA-Link/BUSINESS_RULES.md`
  - `docs/TARA-Link/DATA_MODEL.md`
  - `docs/TARA-Link/API_CONTRACT.md`
  - `docs/TARA-Link/openapi.yaml`
  - `docs/TARA-Link/SECURITY_THREAT_MODEL.md`
  - `docs/TARA-Link/PERMISSION_MATRIX.md`
  - `docs/TARA-Link/INTEGRATION_GUIDE.md`
  - `docs/TARA-Link/TEST_PLAN.md`
  - `docs/TARA-Link/ACCEPTANCE_CRITERIA.md`
  - `docs/TARA-Link/PRODUCT_BACKLOG.md`
  - `docs/TARA-Link/WBS.md`
  - `docs/TARA-Link/ROADMAP.md`
  - `docs/TARA-Link/IMPLEMENTATION_PLAN.md`
  - `docs/TARA-Link/DEPLOYMENT_GUIDE.md`
  - `docs/TARA-Link/OPERATIONS_RUNBOOK.md`
  - `docs/TARA-Link/TROUBLESHOOTING.md`
  - `docs/TARA-Link/CHANGELOG.md`
  - `docs/TARA-Link/ADR/ADR-LINK-01..12-*.md`

## Database Migrations

- هیچ Migration جدیدی ایجاد/اعمال نشد.
- مدل پیشنهادی Schema `links` در `DATA_MODEL.md` مستند شده است.

## API Changes

- هیچ API موجودی تغییر نکرد.
- قرارداد پیشنهادی L1 در `API_CONTRACT.md` و `openapi.yaml` مستند شد.

## Frontend Changes

- هیچ تغییر Frontend اعمال نشد.
- طراحی صفحات/منو/کلیدهای i18n در SAD/SRS/Backlog مستند شد.

## Test Results (Actual)

- `dotnet restore TARA.slnx --locked-mode` → موفق (هشدارهای NU1902/NU1903 بسته‌های موجود).
- `dotnet build TARA.slnx -c Release --no-restore` → موفق؛ ۰ خطا، ۲۸ Warning.
- `dotnet test TARA.slnx -c Release --no-build --verbosity minimal` → **ناموفق** به‌دلیل ۱ تست از پیش ناموفق:
  - `TARA.UnitTests.ApiContract.ApiContractBaselineTests.OpenApi_info_version_matches_api_metadata`: Expected `0.3.9.1`, Actual `0.3.8`.
  - `TARA.UnitTests`: 87 Passed / 1 Failed / 88 Total.
  - `TARA.Proxy.IntegrationTests`: 2 Passed / 1 Skipped / 3 Total.
  - `TARA.Poc.IntegrationTests`: 3 Passed / 2 Skipped / 5 Total.
- اعتبارسنجی YAML `openapi.yaml` → موفق (`YAML_OK paths=18`).
- Console build در L0 اجرا نشد (تغییری در Console نبود).

## Security Review Results

- Threat Model کامل با ۳۰ تهدید و کنترل/تست نگاشت شد.
- یافته مهم: `ActivityLoggingMiddleware` موجود بدنه Write را تا ۶۰۰۰ کاراکتر ذخیره می‌کند؛ برای رمز لینک/Secret Webhook باید Redaction اضافه شود (`GAP-08`, T-19/T-20) و در L1 برنامه‌ریزی شده است.
- تصمیم حساس D-01 (Redis Fail-Closed) و D-05 (Verifier رمز در Redis نه Snapshot) نیازمند تأیید صریح است.
- هیچ Secret واقعی در مستندات ثبت نشد.

## Performance Assessment

- در L0 آزمون Performance اجرا نشد (کدی اضافه نشده).
- اهداف و پروفایل‌های 100/1k/5k/10k RPS و Soak 24h در `TEST_PLAN.md` تعریف شد.
- Baseline سند مرجع TARA (P95 ≤ 5ms، P99 ≤ 10ms) مبنای NFR-LINK-002 قرار گرفت.

## Regression Test Results

- Baseline موجود TARA اجرا شد (بخش Test Results)؛ تنها شکست، تست از پیش ناموفق نسخه OpenAPI است که به L0/Link ارتباطی ندارد و باید پیش از L1 یا در ابتدای آن رفع شود.
- هیچ تغییر کدی اعمال نشد، بنابراین Regression جدیدی ایجاد نشده است.

## Known Issues

- تست `OpenApi_info_version_matches_api_metadata` از قبل ناموفق است (`0.3.9.1` vs `0.3.8`).
- هشدارهای آسیب‌پذیری بسته‌های موجود در Restore (`System.Security.Cryptography.Pkcs 9.0.4`, `OpenTelemetry 1.11.2`).
- در Repository تغییرات محلی از قبل موجود در working tree هستند (Intelligence/Console/locales) که L0 به آن‌ها دست نزد.
- Bash/PowerShell تفاوت خروجی `dotnet test` در محیط بررسی شد؛ نتیجه واقعی از خروجی کامل استخراج و ثبت شد.

## Pending Decisions

- D-01: استثنای Redis Fail-Closed در Hot Path برای لینک‌های حساس/محدود (L2).
- D-02: Environment Scope در API (`/api/v1/environments/{envId}/links`) (L1).
- D-03: Tombstone و عدم استفاده مجدد فوری Slug (L1).
- D-04: بسته‌های `QRCoder`, `ZXing.Net`, `ClosedXML` (L2).
- D-05: Verifier رمز در Redis نه Snapshot (L2).
- D-06: Transport Analytics (HTTP Ingestion در L1، RabbitMQ در L2) (L1/L2).
- D-07: TLS/گواهی با عملیات/IIS و فقط متادیتا در TARA (L1).
- D-08: رفع Baseline OpenAPI (L1).
- D-09: نقش‌های جدید Link و Permission Claim (L1/L4).
- D-10: Retention/حجم Raw Events (L2).
- D-11: محل Probe Worker Health (L3).
- D-12: مدل API Consumer (L4).

## Technical Debt

- نیازمند E2E/UI/Load/Security/Soak Suites خودکار (فعلاً فقط Unit/Integration/API محدود).
- در ActivityLogging موجود Redaction فیلدهای حساس وجود ندارد.
- Analytics موجود (Rollup) محیطی و کلی است و برای Link قابل استفاده مستقیم نیست.
- `TARA.Health` فعلی مخصوص YARP است و برای Redirect Destination باید توسعه یابد.
- OpenAPI Snapshot موجود با Metadata نسخه هم‌گام نیست.

## Deployment Requirements

- Backup قبل از Migration؛ Migration Additive `links` با حساب Deployment.
- تنظیم Flagها با پیش‌فرض `false` در Production.
- Binding دامنه‌های کوتاه و گواهی TLS در IIS/VIP؛ DNS TXT برای تأیید.
- Redis/RabbitMQ فقط برای L2+ با TLS/Persistence و تأیید تصمیم‌ها.
- Secrets فقط از Config امن/Secret Store؛ هیچ Secret در Repository.

## Rollback Procedure

- خاموش‌کردن `Tara:Link:Enabled` و `ResolverEnabled` و Restart سرویس‌ها (Rollback سریع بدون حذف داده).
- Rollback تنظیمات منتشرشده با Activate نسخه قبلی (`publish/rollback/{version}`) و بازنویسی هم‌زمان Snapshot/Gateway/Links.
- بازگرداندن باینری/Config در صورت خطای Migration و در نهایت Restore Backup.

## Acceptance Criteria Status

- AC-L0-01..12: همگی محقق شدند (مستندات، OpenAPI معتبر، Baseline واقعی، عدم تغییر کد L1-L4).
- AC-L1..L4: طراحی و برنامه‌ریزی‌شده؛ هنوز پیاده‌سازی/آزمون نشده‌اند.

## Next Phase Readiness

- **آماده برای شروع L1 پس از تأیید صریح کاربر.**
- پیش‌نیازهای تصمیم: D-02، D-03، D-08 (و در صورت تمایل D-07/D-09)؛ D-01/D-04/D-05/D-06/D-10 می‌توانند تا L2 باز بمانند اما پیشنهاد می‌شود زودهنگام تعیین شوند.
- اولین بسته پیشنهادی L1: `LINK-L1-001` (Flag/اسکلت/پروژه Resolver) سپس `LINK-L1-002` (Schema/Migration) و `LINK-L1-003` (قواعد مشترک).
- هیچ کد L1 تا L4 نوشته نشده و منتظر تأیید هستیم.
