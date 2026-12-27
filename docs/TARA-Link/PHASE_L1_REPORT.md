# گزارش پایان فاز L1 — TARA Link

> تاریخ گزارش: 2026-12-27  
> وضعیت: **پیاده‌سازی کد و تست‌های خودکار انجام شد؛ برخی اعتبارسنجی‌های عملیاتی (E2E مرورگر، Load/Soak، DNS واقعی و Node Agent از راه دور) هنوز Pending هستند.**

```text
Phase ID: L1
Phase Name: URL Shortener MVP
Implementation Status: Implemented (Automated tests green; operational validation items pending)
Git Branch / Commit: main / c9b8354 (+ L1 working-tree changes; not committed)
```

## قابلیت‌های پیاده‌سازی‌شده

- **D-08:** اصلاح Baseline تست `OpenApi_info_version_matches_api_metadata` با به‌روزرسانی `docs/Contracts/openapi.yaml` به نسخه مرجع `0.3.9.1` (بدون تغییر Assertion) و به‌روزرسانی Snapshot تولیدشده `docs/API/management-openapi.v1.json`.
- **GAP-08 Redaction:** `SensitiveDataRedactor` متمرکز و Fail-Closed در `TARA.Common/Security`؛ اعمال در `ActivityLoggingMiddleware`، `AuditLoggingMiddleware`، `ExceptionLoggingMiddleware`، `ActivityLogWriter` و `ErrorLogWriter`؛ پوشش JSON تودرتو، Bearer، Connection String، Query حساس، Header و Exception؛ عدم ثبت بدنه خام در صورت خطای Parse/Redaction.
- **Dependency Security Assessment:** بررسی Advisoryهای `System.Security.Cryptography.Pkcs` و `OpenTelemetry` (و یافته اضافی تست) در `DEPENDENCY_SECURITY_ASSESSMENT.md`؛ هیچ ارتقای بدون تأیید انجام نشد.
- **Feature Flag:** `Tara:Link:Enabled` (Management) و `Tara:Link:ResolverEnabled` (Proxy) با پیش‌فرض `false` در Production؛ Development Management در Sandbox روشن، Proxy Resolver خاموش توسط پیش‌فرض.
- **Schema/EF:** Migration افزایشی `20261227124409_P10_LinkManagement` با Schema `links` و جداول `EnvironmentSettings`, `Domains`, `DomainVerifications`, `Links`, `Destinations`, `Categories`, `Tags`, `TagMappings`, `TenantPolicies`, `ClickEvents`, `IdempotencyKeys`؛ Unique Indexها، Filtered Unique Host سراسری، RowVersion.
- **Domain Management:** CRUD، Default Environment/Tenant، اختصاص Tenant، Dependent Delete Guard، تأیید DNS TXT (با Resolver UDP/53 قابل تنظیم و انتزاع `IDnsTxtResolver`) و AdminApproval با Evidence، DNS/Health/Certificate Metadata، یکتایی سراسری Host برای جلوگیری از تعارض بین Environmentها.
- **Link Management:** CRUD، Slug خودکار CSPRNG (Alphabet ۳۲تایی، طول ۸..۱۶) و Custom Slug، Case-Insensitive + Reserved + Tombstone، Collision/هم‌زمانی با Lock + Unique Constraint، Update با If-Match/412/428، Idempotency-Key با Replay/Conflict، Lifecycle (Enable/Disable/Soft Delete/Restore/Duplicate/Purge)، Bulk Enable/Disable، Category/Tag، جست‌وجو/فیلتر/مرتب‌سازی/Pagination سمت سرور.
- **Query Policy:** Default عدم انتقال Query؛ AllowList/All؛ Fixed Params؛ UTM (با Override)؛ Priority `Fixed > UTM(override) > Allowed Incoming > Destination`؛ URL Validation (فقط HTTP/HTTPS، ممنوعیت UserInfo/Scheme خطرناک/کنترل کاراکتر/IPهای خصوصی و Metadata، ضد Loop).
- **Snapshot/LKG:** `LinkSnapshotCompiler` + `LinkSnapshotSerializer` (Version/Schema/SHA-256) + نوشتن اتمیک `links.json` در Publish/Rollback؛ ذخیره Document در Payload نسخه Configuration؛ انتقال `linksSnapshot` در Node Sync و نوشتن آن توسط Node Agent؛ اعتبارسنجی تعارض Host با Routeهای YARP در Publish Planner؛ حفظ LKG قبلی در Snapshot نامعتبر.
- **Data Plane (`TARA.LinkResolver`):** پروژه Class Library جدید (بدون EF/SQL/Control Plane)؛ Provider با FileSystemWatcher/Checksum؛ Middleware قبل از YARP با مالکیت Host، Reserved Paths، فقط GET/HEAD، تشخیص Domain غیرفعال/تأییدنشده، انقضا/غیرفعالی، Redirect (302 پیش‌فرض و 301/303/307/308)، `Cache-Control: no-store`، هدرهای امنیتی و صفحات خطای برند FA/EN با CSP؛ Rate Limit درون‌حافظه‌ای؛ Checkum نامعتبر = نسخه قبلی یا Fail-Closed؛ Readiness Health Check.
- **Observability:** Meter `TARA.Link` و Instrumentهای پایه؛ `AddMeter` در OpenTelemetry؛ `/health/details` در Management API (با احراز هویت) و Proxy؛ Correlation ID موجود حفظ شد.
- **Analytics پایه:** Bounded Channel + Drop Policy + متریک Drop در Data Plane؛ Dispatcher دسته‌ای غیرهمزمان به Ingestion Endpoint محافظت‌شده با Header Key و مقایسه Constant-Time؛ Dedup با EventId؛ ثبت رویداد بدون IP/UA/Query حساس (VisitorKey = HMAC روزانه)؛ API خلاصه/لینک؛ Retention HostedService؛ TotalClicks/LastAccessedUtc.
- **RBAC/Permission:** Permission Catalog `links.*` + Claim `tara:perm` در JWT + Policyهای اختصاصی + AuthorizationHandler با Fallback Role؛ نگاشت Admin/Viewer/TenantOperator و نقش‌های Link؛ Tenant Scope در ScopeResolver و همه Queryها؛ Redaction Audit؛ `LinkApiRateLimitFilter` برای APIهای Link.
- **REST API:** تمام Endpointهای L1 زیر `/api/v1/environments/{environmentId}/...` با Feature Gate، Permission، Validation، Problem Details، ETag، Idempotency، Rate Limit و Audit؛ Endpoint Capabilities برای UI؛ Ingestion داخلی.
- **Frontend:** منوی گروهی Permission/Flag-Aware؛ صفحات داشبورد، لیست (ستون‌های الزامی، فیلتر/جست‌وجو/صفحه‌بندی/عملیات گروهی/کپی)، ایجاد/ویرایش با فرم ساده+پیشرفته، جزئیات + آمار، دامنه‌ها، دسته‌بندی، برچسب‌ها، گزارش بازدید، تنظیمات؛ کلیدهای FA/EN؛ RTL/LTR، Dark/Light و Responsive با کامپوننت‌های موجود Vuetify/Tara؛ بدون UI Framework جدید.
- **Sandbox/Config:** افزودن بخش `Tara:Link` در Appsettings توسعه Management/Proxy بدون Secret واقعی.

## کامپوننت‌های موجود قابل استفاده مجدد

Control/Data Plane، YARP Pipeline، JWT/OIDC/mTLS، Role/Policy، Audit/Activity Middleware، Outbox، Snapshot/LNG/Writers، RabbitMQ Publisher (برای L2)، Redis Pattern (برای L2)، Telemetry/Correlation، Vue/Vuetify/i18n/RTL/Theme.

## کامپوننت‌های جدید

- `src/DataPlane/TARA.LinkResolver/` (Provider، Middleware، Event Sink/Dispatcher، Rate Limiter، Metrics، Health، Extensions).
- `src/Shared/TARA.Common/Links/` (Slug/URL/Query Rules)، `src/Shared/TARA.Common/Security/SensitiveDataRedactor.cs`، `src/Shared/TARA.Common/Snapshots/LinkLkgPaths.cs`.
- `src/Shared/TARA.Contracts/Links/` (DTOها، Snapshot Contracts، Eventها)، `src/Shared/TARA.Contracts/Security/TaraPermissions.cs`.
- `src/ControlPlane/TARA.Persistence/Links/` (Services، DNS Resolver، Snapshot Compiler)، `Entities/LinkRecords.cs`، Migration `P10_LinkManagement`.
- `src/ControlPlane/TARA.Management.API/Links/` (Controllers، Feature Gate، Rate Limit Filter، Retention Service) و `Security/LinkControllerScope.cs`، `Security/LinkPermissionAuthorizationHandler.cs`.
- `src/TARA.Console/src/pages/links/*`، `components/links/LinkForm.vue`، `stores/linkCapabilities.ts`.

## فایل‌های تغییر‌یافته (عمده)

- `TARA.slnx`، `Directory` / `Proxy.Host.csproj`، `TARA.Node.Agent/NodeManagementClient.cs`، `TARA.Telemetry/*`، `TARA.Persistence/DbContext/DependencyInjection/Snapshots/Stores/Nodes`، `TARA.Management.API/Program.cs`، `Security/*`، `Controllers/{EnvironmentsController, GatewayTenantsController, NodeSyncController}.cs`.
- `src/TARA.Console/src/locales/en.json`, `fa.json`, `stores/auth.ts`, `composables/useTaraNavItems.ts`, generated `components.d.ts`, `typed-router.d.ts` (auto-generated build artifacts updated for new pages).
- `docs/Contracts/openapi.yaml` (D-08)، `docs/API/management-openapi.v1.json` (بازتولید Snapshot رسمی)، `sandbox/TARA.Management.API/appsettings.Development.json`، `sandbox/TARA.Proxy.Host/appsettings.Development.json`.
- تغییرات محلی از پیش موجود (Intelligence/Console/clusters/intelligence.vue و ...) دست‌نخورده باقی ماند.
- فایل‌های تست جدید: `tests/TARA.UnitTests/Links/*`, `tests/TARA.UnitTests/Security/SensitiveData*Tests.cs`, `tests/TARA.Proxy.IntegrationTests/Links/LinkResolverProxyTests.cs`.
- Lock Fileهای جدید/به‌روز: `src/DataPlane/TARA.LinkResolver/packages.lock.json`، `TARA.Proxy.Host/packages.lock.json`، `tests/*/packages.lock.json`.

## Database Migrations

- `src/ControlPlane/TARA.Persistence/Migrations/20261227124409_P10_LinkManagement.cs` (+ Designer) و به‌روزرسانی `TaraDbContextModelSnapshot.cs`.
- Migration فقط Additive است؛ روی SQL Server 2022/LocalDB به‌واسطه تست‌های Integration موجود اعمال و موفق شد. Rollback برنامه: Feature Flag خاموش + بازگرداندن باینری؛ حذف Schema فقط در محیط آزمون یا Restore Backup.

## API Changes

- Endpointهای جدید L1 زیر `/api/v1/environments/{environmentId}/links`, `/link-domains`, `/link-categories`, `/link-tags`, `/link-settings`, `/link-analytics`, `/link-capabilities`, `/link-analytics/ingest`؛ هیچ API موجودی تغییر Breaking نداشت.
- `docs/API/management-openapi.v1.json` بازتولید شد (2333 خط اضافه، 109 خط حذف/بازآرایی به‌دلیل OpenAPI Generator) و با Snapshot CI هم‌راستا است.
- اصلاح کوچک `GatewayTenantsController.CreateAsync`: به‌جای `CreatedAtAction` که در تست 500 می‌داد، `201 Created` با بدنه Tenant برمی‌گرداند (رفع Bug موجود مرتبط با Tenant Creation).

## Frontend Changes

- صفحات و منوی جدید Link با i18n کامل FA/EN؛ استفاده از Vuetify/Vuetify DataTable/Form/VDialog و کامپوننت‌های `Tara*`؛ کلیدهای UI با `dir=ltr` برای URL/Slug/پارامترها؛ گروه منو بر اساس Permission و Flag نمایش داده می‌شود.
- `npm run build` موفق شد (خروجی dist تولید شد؛ PWA precache موفق).

## Test Results (Actual — 2026-12-27)

- `dotnet restore TARA.slnx` → موفق.
- `dotnet build TARA.slnx -c Release --no-restore` → موفق؛ ۰ خطا.
- `dotnet test TARA.slnx -c Release --no-build --verbosity minimal` → **موفق**
  - `TARA.UnitTests`: 141 Passed / 0 Failed / 0 Skipped (شامل 45 تست Link و 8 تست Redaction و رفع Baseline OpenAPI).
  - `TARA.Proxy.IntegrationTests`: 7 Passed / 0 Failed / 1 Skipped (Skip موجود Live Kestrel).
  - `TARA.Poc.IntegrationTests`: 3 Passed / 0 Failed / 2 Skipped.
- Console: `npm run build` → موفق.
- OpenAPI: `scripts/Export-ManagementOpenApi.ps1` → موفق؛ Snapshot به‌روز شد.
- سناریوهای پوشش‌داده‌شده: ایجاد/ویرایش/حذف/بازیابی/Purge، Slug تکراری و Tombstone، Idempotency، Optimistic Concurrency، Viewer 403، Tenant Isolation، Default Domain/تأیید AdminApproval، DNS TXT موفق/ناموفق (Fake Resolver)، Publish/Rollback `links.json`، Resolver GET/HEAD/Method/Expired/Disabled/404/Reserved/Unknown Host/Query Policy/صفحه فارسی، Analytics Ingestion Auth/Dedup/Summary/Link Analytics، Settings ETag/Validation، Feature Flag خاموش، Redaction Audit.

## Security Review Results

- Redaction متمرکز و Fail-Closed پیاده‌سازی و با تست خودکار اثبات شد (JSON تودرتو، Bearer، Connection String، Header، URL، Exception).
- Authorization سمت سرور با Permission Claim، Tenant Scope، Feature Gate، CORS موجود، Security Headers Resolver، CSP صفحه خطا، Validate URL/SSRF-literal، Rate Limit Redirect و API، Idempotency/Concurrency.
- Dependency Assessment ثبت شد؛ ارتقای وابستگی‌ها **انجام نشده** و در انتظار تأیید است (High: Pkcs؛ Moderate: OpenTelemetry).
- هیچ Secret واقعی در Fixture/Log/Docs ثبت نشد (کلید Ingestion تست فقط مقدار تستی است).

## Performance Assessment

- **انجام نشده:** k6 Load/Stress (100..10k RPS) و Soak 24h برای L1 اجرا نشد؛ مسیر Resolver سبک و بدون SQL/شبکه است و Proxy Integration Test دارد؛ اما عدد P95/P99 واقعی ثبت نشده است. این مورد Pending برای تکمیل L1 عملیاتی است.

## Regression Test Results

- مجموع تست‌های موجود TARA (Unit/Proxy/Poc) اجرا و همه موفق شدند (به‌جز Skipهای از پیش موجود Live Kestrel)؛ ۱ تست Baseline OpenAPI که قبلاً Fail بود اکنون موفق است.
- Console build موفق؛ تست UI خودکار/E2E انجام نشد.

## Known Issues / Pending

1. **UI E2E و بررسی دستی مرورگر** (RTL/LTR، Dark/Light، Responsive، Keyboard) انجام نشده و فقط Build موفق تأیید شده است.
2. **Load/Stress/Soak L1** اجرا نشده (Pending).
3. **Node Agent sync `links.json`** کد اضافه شد ولی تست End-to-End چند‌Node انجام نشد؛ Publish روی همان Host/LKG تست شده است.
4. **DNS TXT واقعی** در شبکه سازمان آزمون نشد؛ تست با Fake Resolver انجام شد. DNS Resolver داخلی UDP/53 نیازمند دسترسی DNS محیط است.
5. **TLS Binding/گواهی واقعی** در IIS/VIP/عملیات خارج از کد است؛ متادیتا قابل مشاهده/ویرایش است اما اتصال واقعی تست نشد.
6. **Purge/Restore/Duplicate UI** فقط API دارند (در لیست/جزئیات دکمه Restore/Purge/Duplicate اضافه نشده).
7. **Rate Limit چند‌Node/Redis** در L1 فقط درون‌حافظه‌ای است (L2).
8. وابستگی‌های آسیب‌پذیر موجود (Pkcs/OpenTelemetry) بدون تغییر باقی مانده‌اند تا تأیید ارتقا.

## Pending Decisions

- تأیید ارتقای امنیتی `System.Security.Cryptography.Pkcs` به 9.0.21 و OpenTelemetry به 1.15.3 (بسته مستقل).
- تصمیم‌های L2: D-01 (Redis حساس‌ها)، D-04 (بسته‌ها)، D-05 (Verifier)، D-06 (RabbitMQ)، D-10 (Retention Raw Events).

## Technical Debt

- Rate Limiter API/Redirect درون‌حافظه‌ای (نیازمند Redis L2).
- DNS Resolver UDP/53 حداقلی (بدون EDNS/Retry پیشرفته)؛ برای محیط عملیاتی باید پایداری آن پایش شود.
- `LinkAnalyticsService` در L1 روی جدول رویدادها Query تجمیعی می‌زند؛ Rollup جدول‌های Daily/Hourly در L2 اضافه می‌شود.
- Generic Exception Handling: اکثر Controllerهای جدید Problem Details دارند؛ برخی Controllerهای قدیمی همچنان Anonymous JSON دارند (خارج از دامنه L1).
- Event Outbox برای رویدادهای Link استفاده شد ولی Envelope/Consumer/Webhook در L4 تکمیل می‌شود (L1 فقط ثبت Outbox).
- `NodeManagementClient` نوشتن `links.json` از Snapshot پاسخ Management API انجام می‌دهد؛ نیازمند تست Lab چند‌Node.

## Deployment Requirements

- Migration `P10_LinkManagement` با حساب Deployment (Additive).
- Flagها: `Tara:Link:Enabled` و `Tara:Link:ResolverEnabled` در Production پیش‌فرض `false`؛ فعال‌سازی پس از پذیرش.
- برای Resolver: `Tara:Link:Analytics:IngestionUrl` و `IngestApiKey` در Proxy و `Tara:Link:Analytics:IngestApiKey` در Management API (مقدار امن، خارج از Repository).
- Binding دامنه‌ها و TLS توسط IIS/VIP/عملیات؛ DNS TXT برای تأیید مالکیت.
- `sandbox/TARA.Management.API/appsettings.Development.json` برای توسعه `Enabled=true` دارد؛ Production باید صراحتاً false/غایب بماند.

## Rollback Procedure

- خاموش‌کردن `Tara:Link:Enabled` و `Tara:Link:ResolverEnabled` و Restart سرویس‌ها.
- Rollback تنظیمات منتشرشده با `POST /api/v1/environments/{envId}/publish/rollback/{version}`؛ فایل‌های `snapshot.json`، `gateway.json` و `links.json` هم‌نسخه بازنویسی می‌شوند.
- Rollback باینری/Config و در صورت لزوم Restore Backup؛ حذف Schema در Production انجام نمی‌شود.

## Acceptance Criteria Status

| شناسه | وضعیت | شواهد/توضیح |
| --- | --- | --- |
| AC-L1-01 ایجاد لینک در پنل/API | ✅ (API تست‌شده؛ UI Build) | LinkApiIntegrationTests + UI pages |
| AC-L1-02 Redirect صحیح | ✅ | LinkResolverProxyTests + Link API snapshot |
| AC-L1-03 تغییر مقصد بدون تغییر Short URL | ✅ | تست Update + Publish/Rollback |
| AC-L1-04 عدم Redirect لینک منقضی/غیرفعال | ✅ | Resolver Integration Tests |
| AC-L1-05 رد Slug تکراری | ✅ | Lifecycle test 409 |
| AC-L1-06 مدیریت Collision هم‌زمان | ⚠️ پیاده‌سازی Lock+Unique+Retry؛ تست هم‌زمانی واقعی چند‌Request اضافه نشده | نیازمند تست Concurrency اختصاصی |
| AC-L1-07 Tenant Isolation دامنه/لینک | ✅ | Tenant isolation test |
| AC-L1-08 Permission سمت سرور | ✅ | Viewer 403 + Permission tests |
| AC-L1-09 عدم تداخل با مسیرهای TARA | ✅ | Proxy resolver test (unknown host/fallback؛ reserved) + Regression |
| AC-L1-10 عدم Regression | ✅ | همه تست‌های موجود موفق |
| AC-L1-11 داشبورد/گزارش پایه | ✅ (API + UI build) | Analytics tests + dashboard page |
| AC-L1-12 تست امنیتی و عملکردی | ⚠️ امنیت ✅؛ عملکرد Load ⏳ Pending | Security tests pass؛ k6 اجرا نشد |
| AC-L1-13 مستندات نصب/استفاده/نسخه | ⚠️ L1 report/docs به‌روز؛ Runbook نصب دامنه جزئی | نیازمند تکمیل نهایی |
| AC-L1-14 Flag پیش‌فرض خاموش | ✅ (Production absent=false؛ Sandbox Dev=true) | tests + config |
| AC-L1-15 Domain Default/Verify/Delete Guard | ✅ | API tests |
| AC-L1-16 Query String Policy | ✅ | Unit + Resolver test |
| AC-L1-17 Redirect پیش‌فرض/301..308/HEAD/Method | ✅ | Resolver tests |
| AC-L1-18 Idempotency/Concurrency | ✅ | API tests |
| AC-L1-19 Snapshot/LKG/Rollback | ✅ | Publish/Rollback test |
| AC-L1-20 UI چندزبانه/RTL/Dark/Responsive | ⚠️ Build موفق؛ E2E/بررسی دستی Pending | صفحات پیاده‌سازی شد |

## Next Phase Readiness

- **L1 از نظر کد و تست‌های خودکار آماده است؛ پیش از اعلام Completed نهایی، موارد Pending (E2E UI، Load/Soak، تست چند‌Node، DNS/TLS واقعی، تست هم‌زمانی اختصاصی) باید بسته یا با تأیید مالک به‌عنوان Pending ثبت شوند.**
- L2 نیازمند بستن D-01/D-04/D-05/D-06/D-10 و تکمیل تست‌های باقی‌مانده است.
- هیچ فاز L2 تا L4 آغاز نشده است.
