# ارزیابی معماری فعلی TARA (Current Architecture Assessment)

> دامنه بررسی: `TARA.slnx`، `src/ControlPlane`، `src/DataPlane`، `src/Shared`، `src/Observability`، `src/TARA.Console`، `tests/`، `sandbox/`، `deployment/`، `.github/workflows/ci.yml`، `docs/`  
> تاریخ بررسی: 2026-12-27 — مبنا: `main` / `c9b8354`  
> روش: مطالعه کد منبع و مستندات؛ هیچ کد یا پیکربندی در این فاز تغییر داده نشد.

## خلاصه اجرایی

TARA یک Reverse Proxy سازمانی روی .NET 10 + YARP با دو Process اصلی است:

1. **Control Plane** (`TARA.Management.API`) — Modular Monolith شامل `TARA.Domain`، `TARA.Application`، `TARA.Persistence` (EF Core 10 + SQL Server)، احراز هویت JWT/OIDC/mTLS، RBAC مبتنی بر Role، Audit/Activity Log، Outbox، Snapshot/Publish/Rollback و Background Serviceها.
2. **Data Plane** (`TARA.Proxy.Host`) — Kestrel + YARP با Snapshot/LKG محلی، Health Check، Load Balancing، Gateway (JWT/API Key/Rate Limit/Tenant)، Resilience و Telemetry؛ بدون EF Core/SQL در مسیر درخواست.
3. **Console** (`src/TARA.Console`) — Vue 3 + Vuetify 3 بر پایه قالب Materialize Vue Admin (نه Materialize CSS)، با i18n فارسی/انگلیسی، RTL/LTR، Dark/Light و کامپوننت‌های `Tara*`.
4. **Observability** (`TARA.Telemetry`) — Serilog، OpenTelemetry Metrics/Tracing، Prometheus `/metrics`، Correlation ID و Health Publisher.

این پایه برای TARA Link بسیار مناسب است؛ بخش عمده زیرساخت مدیریت، انتشار Snapshot، LKG، Audit، Outbox و Health قابل استفاده مجدد است. شکاف اصلی در «دامنه Link»، «Resolver در Data Plane»، «دامنه/گواهی عمومی»، «Permission ریزدانه»، «Analytics رویدادمحور» و «قابلیت‌های L2 تا L4» است.

## جدول ارزیابی ۳۰ قابلیت

وضعیت‌ها: **Implemented** (پیاده‌سازی‌شده و قابل استفاده)، **Partial** (بخشی موجود است)، **Missing** (وجود ندارد)، **Reusable** (الگو/کامپوننت قابل استفاده مجدد)، **Needs Extension** (نیازمند توسعه کنترل‌شده).

| # | قابلیت | وضعیت | شواهد واقعی در Repository | نتیجه برای TARA Link |
| --- | --- | --- | --- | --- |
| 1 | ساختار Solution و Projectها | Implemented | `TARA.slnx` شامل `src/DataPlane` (6 پروژه)، `src/ControlPlane` (4 پروژه)، `src/Observability`، `src/Shared` (3 پروژه)، `poc/` و `tests/` (3 پروژه)؛ `Directory.Build.props` با `net10.0`، `Nullable` و `RestorePackagesWithLockFile` | افزودن یک کتابخانه Data Plane برای Resolver و توسعه ماژولار پروژه‌های موجود؛ بدون میکروسرویس جدید |
| 2 | معماری Domain و Application | Partial / Reusable | `TARA.Domain`: `EnvironmentAggregate`، `DestinationAddressRules`، `RoutingIdentifiers`؛ `TARA.Application`: `ClusterService`، `RouteService`، `SnapshotPublishPlanner`، `ConfigurationPortabilityService` | الگوی Validation/Service قابل تقلید است؛ موجودیت‌های Link باید در `TARA.Domain/Links` و سرویس‌ها در `TARA.Application/Links` اضافه شوند |
| 3 | تفکیک Control/Data Plane | Implemented | دو Host مستقل: `TARA.Management.API/Program.cs` و `TARA.Proxy.Host/Program.cs`؛ پروژه‌های Data Plane به Persistence ارجاع ندارند | حفظ کامل؛ Data Plane فقط Snapshot/LKG و کتابخانه مشترک قراردادها را می‌بیند |
| 4 | Reverse Proxy Pipeline | Implemented / Reusable | `Program.cs` پروکسی: RequestLimits → CorrelationId → EnvironmentGuard → ApiVersionRouting → ResponseCache → Analytics → ShadowMirroring → Health/Metrics → `MapReverseProxy().UseTaraGateway().UseTaraProxyResilience()` | Resolver به‌صورت Middleware/Endpoint قبل از YARP و فقط برای Hostهای ثبت‌شده LinkDomain اضافه می‌شود؛ مسیرهای موجود دست‌نخورده می‌مانند |
| 5 | مکانیزم Routing | Implemented | `RouteRecord` (Hosts/Patch/Path/Order/Transforms) + `YarpRouteCompiler` + `TaraProxyConfigProvider`؛ پشتیبانی Host/Path | Link Routing معنای متفاوتی دارد (انتخاب Destination برای Redirect)؛ نباید با Route/Cluster موجود قاطی شود |
| 6 | Database و مدل داده | Implemented برای TARA / Missing برای Link | EF Core 10؛ `TaraDbContext` با Schemaهای `config`، `gateway`، `integrations`، `ops`، `audit`، `deployment`، `intelligence`، `operations`؛ Migrationهای P1 تا P9 | افزودن Schema `links` با Migration جدید Additive؛ بدون تغییر جداول موجود مگر در صورت ضرورت |
| 7 | Authentication | Implemented | JWT Bearer (`TaraAuthExtensions`)، OIDC اختیاری، DevAuthUserStore، Node mTLS (`NodeMtlsValidator`), Gateway API Key/JWT در Data Plane | مدیریت لینک از همان JWT/OIDC استفاده می‌کند؛ API Consumer L4 باید Scope/Expiry/Revoke اضافه کند |
| 8 | Authorization | Partial | Policyهای `TaraViewer`، `TaraAdmin`، `TaraTenantGateway`، `TaraNode`؛ کنترل در Controller با `[Authorize(Policy=...)]` | نیازمند Permission ریزدانه برای `links.*` و Policyهای جدید؛ نباید فقط به Roleهای فعلی محدود شود |
| 9 | RBAC | Partial | نقش‌ها: `Admin`، `Viewer`، `TenantOperator`، `Node` (`TaraRoles.cs`)؛ بدون جدول Permission/Claim؛ منوی Console بر اساس Role فیلتر می‌شود | افزودن Permission Claim و نگاشت نقش → Permission به‌صورت Additive؛ `PERMISSION_MATRIX.md` |
| 10 | Tenant Management | Partial / Reusable | `gateway.Tenants` با `(EnvironmentId, ExternalKey)` یکتا؛ Tenant از Claim `tara_tenant` و API Key؛ `GatewayControllerScope` و `TaraTenantIsolationMiddleware` (قواعد مسیر از Config)؛ بدون Quota/Policy/TenantId روی داده‌های موجود | `TenantId` در موجودیت‌های Link و `links.TenantPolicies`؛ جداسازی در Query، Unique، Cache، Event و Job |
| 11 | Redis Integration | Partial | `StackExchange.Redis` فقط در `RedisGatewayRateLimiter` (اختیاری، Lua-free INCR + FailClosedOnRedisError)؛ بدون Cache توزیع‌شده یا شمارنده مشترک | الگوی Fail-Closed قابل استفاده برای مصرف اتمیک/لینک حساس؛ Cache لینک در L2 |
| 12 | RabbitMQ Integration | Partial | `RabbitMQ.Client` در `TARA.Management.API/Integrations`؛ `RabbitMqPublisher`، `RabbitMqIntegrationBroker`، `OutboxDispatcherHostedService` با Fallback لاگی؛ بدون Consumer/DLQ | تولید رویداد کلیک از Data Plane و Consumer در Control Plane در L2؛ Outbox موجود توسعه می‌یابد |
| 13 | Background Services | Implemented / Reusable | `OutboxDispatcherHostedService`، `AnalyticsRollupHostedService`، `CanaryReleaseWatchdogHostedService`، `SlaAlertHostedService`، `NodeAgentHostedService`، `IntelligenceBundlePollingHostedService` | الگوی `BackgroundService` + Scope + Cancellation برای Import Jobs، Health Probe، Retention و Webhook Delivery |
| 14 | Event Management و Outbox | Partial | جدول `integrations.Outbox`؛ `OutboxWriter`؛ Dispatch با Dedup حافظه‌ای؛ رویدادهای `Configuration.Published/Activated` | نیازمند Envelope استاندارد، Inbox/Dedup پایدار، Event Catalog جدید `tara.link.*` و Outbox برای تغییر وضعیت/کلیک |
| 15 | Audit Logging | Implemented / Needs Extension | `AuditLoggingMiddleware` برای همه Writeهای احرازشده؛ `ActivityLoggingMiddleware` با Before/After؛ APIهای `/console/logs/errors` و `/activities`؛ تست RBAC وجود Audit را بررسی می‌کند | استفاده مستقیم برای Link؛ **نکته امنیتی:** ActivityLogging بدنه درخواست تا ۶۰۰۰ کاراکتر را ذخیره می‌کند؛ برای رمز/Secret لینک و Webhook باید Redaction اضافه شود |
| 16 | Observability | Implemented / Partial | Serilog، `CorrelationIdMiddleware`، OpenTelemetry Metrics/Tracing، Prometheus `/metrics` (در Management API با Viewer، در Proxy عمومی)، `TaraAnalyticsCollector` در حافظه | افزودن Meter `TARA.Link` و متریک‌های Link؛ بدون Label پرکاردینالیتی |
| 17 | OpenTelemetry | Partial / Implemented | `AddTaraTelemetry` با ASP.NET Core/HttpClient/Runtime Instrumentation، OTLP اختیاری، Prometheus Exporter؛ `TaraMeters.Health` | افزودن Instrumentهای Link و Export OTLP/Prometheus طبق همان الگو |
| 18 | Health Checks | Implemented / Partial | Management API: `/health/live`, `/health/ready`؛ Proxy: `/health/live`, `/health/ready` با `ProxyReadinessHealthCheck` و `LkgReadinessHealthCheck`؛ Drain endpoints | نیازمند بررسی `links.json` در readiness و افزودن `/health/details` داخلی با احراز هویت (فعلاً وجود ندارد) |
| 19 | API Versioning | Partial | پیشوند ثابت `/api/v1` در `ApiRoutes.ManagementApiBase`؛ `TaraApiVersionRoutingMiddleware` فقط هدر `X-Api-Version` را برای مسیرهای Config بررسی می‌کند؛ Export OpenAPI در CI | مسیرهای Link با همان پیشوند و Environment Scope؛ کنترل نسخه Additive |
| 20 | Exception Handling | Implemented / Partial | `ExceptionLoggingMiddleware` خطاهای 5xx را در `ops.ErrorLogs` ذخیره و `PublicErrorsController` آن را برمی‌گرداند؛ بعضی Controllerها `Problem()` و بعضی Anonymous JSON برمی‌گردانند | یکسان‌سازی Problem Details در APIهای جدید؛ خطاهای عمومی Resolver با صفحه برند و بدون افشای داخلی |
| 21 | Frontend Components | Implemented / Reusable | Vue 3 + Vuetify 3؛ `components/tara/*` (`TaraPageCard`, `TaraPagination`, `TaraDialog`, `TaraEmptyState`, دکمه‌ها)، `TaraPublishPanel`, `TaraVersionCompare`, Charts و Data Tableهای Vuetify | استفاده مجدد؛ افزودن Pages و Components ماژول Link |
| 22 | Localization | Implemented / Reusable | `vue-i18n` با `src/locales/fa.json` و `en.json`؛ `useTaraLocaleFormat`؛ تاریخ شمسی/میلادی در UI | افزودن کلیدهای `link.*` به هر دو فایل؛ بدون Mock نهایی |
| 23 | RTL / LTR | Implemented / Reusable | `@layouts/styles/_rtl.scss`، تنظیم Direction در Layout/Theme؛ فونت Vazirmatn | نمایش URL/Slug با `dir="ltr"` در محیط فارسی |
| 24 | Dark Mode / Light Mode | Implemented / Reusable | `ThemeSwitcher`، `plugins/vuetify/theme.ts`، SCSS Dark/Light | صفحات جدید از همان Theme استفاده کنند |
| 25 | تست‌های خودکار | Partial / Reusable | xUnit؛ تست‌های Unit (۸۸ تست)، Management API با `WebApplicationFactory` و EF InMemory، Proxy Integration (۳ تست با ۱ Skip)، PoC Integration (۵ تست با ۲ Skip)؛ تست‌های RBAC/Routing/Snapshot/Gateway موجودند | افزودن تست‌های Link در همین پروژه‌ها؛ نیازمند E2E/UI/Load/Security/Soak جدید در L1-L2 |
| 26 | CI/CD | Partial / Implemented | `.github/workflows/ci.yml`: restore locked، build، test، بررسی Snapshot OpenAPI، vulnerability scan، build Console؛ بدون Deploy، E2E، SBOM، Secret Scan | حفظ CI؛ افزودن بررسی OpenAPI مربوط به Link و تست‌های جدید؛ Deploy Production خارج از CI و دستی |
| 27 | Installation و Deployment | Implemented / Reusable | `deployment/WindowsService/*` (Install/Update/Uninstall سرویس‌های Proxy و Management API)، `deployment/Package/*` (بسته Install/Update سایت IIS)، Sandbox config، PowerShell؛ بدون پشتیبانی اختصاصی دامنه کوتاه | توسعه اسکریپت نصب برای Binding دامنه‌های کوتاه در IIS/گواهی و تنظیمات Feature Flag |
| 28 | مدیریت دامنه و Certificate | Missing | فقط Node mTLS و Thumbprint گواهی کلاینت (`NodeMtlsCertificateRules`, `ProxyNodeRecord.ClientCertificateThumbprint`)؛ بدون DNS Verification، بدون مدیریت Certificate عمومی، بدون ACME/ذخیره گواهی | Gap بزرگ؛ L1 فقط TXT/تأیید مدیر + متادیتای گواهی را پوشش می‌دهد؛ صدور/تمدید گواهی با ابزار موجود IIS/عملیات انجام می‌شود |
| 29 | Configuration Publishing و Snapshot | Implemented / Reusable | CRUD Draft (Routes/Clusters)؛ `SnapshotPublishPlanner`، `SnapshotPublishService`، `YarpSnapshotCompiler`، `GatewaySnapshotCompiler` + `GatewayLkgWriter`، `LkgSnapshotWriter`، Outbox، Approval برای Production، Maintenance Window، Canary Merge، GitOps Export | افزودن `LinkSnapshotCompiler` + `LinkLkgWriter` (فایل `links.json` با Hash و Version) در همان مسیر Publish/Rollback؛ بدون تغییر YARP |
| 30 | High Availability و Configuration Rollback | Partial / Implemented | Node Heartbeat/ACK، `TaraNodeClientCertThumbprint`، `ProxyNodeSyncService`، Drain/Graceful Shutdown، Rolling Upgrade Script، VIP Runbook، `PublishController.Rollback` (`ActivatePublishedVersionAsync`)؛ Redis/RabbitMQ اختیاری؛ بدون Cache Invalidation چند‌Node | Snapshot/LKG و Rollback برای Link هم‌راستا می‌شود؛ مصرف اتمیک لینک حساس نیازمند Redis مشترک و سیاست Fail-Closed؛ LKG نسخه قبلی حفظ می‌شود |

## نکات دقیق از کد که در طراحی Link اثر دارند

1. **Snapshot فعلی فقط `ReverseProxy` را در LKG نگه می‌دارد** (`LkgSnapshotLoader` فقط `ReverseProxy` را استخراج می‌کند) و Gateway سیاست‌ها را در فایل جداگانه `lkg/gateway.json` با Writer اتمیک `GatewayLkgWriter` نگه می‌دارد. برای Link همان الگوی فایل جداگانه `links.json` با Version/Sha256 داخلی پیشنهاد می‌شود.
2. **Rollback فعلی** با `ActivatePublishedVersionAsync` نسخه قدیمی را فعال می‌کند و `EnvironmentStates` را به‌روزرسانی می‌کند و سپس Snapshot و Gateway را بازتولید/بازنویسی می‌کند؛ نسخه جدیدی نمی‌سازد (اختلاف جزئی با متن SAD که «rollback نسخه جدید می‌سازد»). Link باید به همین مکانیزم متصل شود و LKG هر سه فایل (Snapshot، Gateway، Links) با هم هم‌نسخه بمانند.
3. **`TaraAnalyticsCollector` در حافظه Proxy** است و Management API آن را با HTTP Pull می‌کند؛ `AnalyticsRollupService` خلاصه را برای همه Environmentها یکسان ذخیره می‌کند. این برای Analytics لینک کافی نیست؛ Link به رویدادهای واقعی per-link نیاز دارد.
4. **`ActivityLoggingMiddleware` بدنه Write را ذخیره می‌کند** (`afterJson` تا ۶۰۰۰ کاراکتر). این می‌تواند رمز لینک یا Secret Webhook را در Audit ذخیره کند؛ باید Redaction مسیرهای حساس یا حذف فیلدهای حساس اضافه شود (بدون تغییر رفتار سایر مسیرها).
5. **احراز هویت Gateway API Key** با `GatewayApiKeys` و Salt انجام می‌شود؛ Scope/Expiry/IP Restriction/Management API ندارد. برای L4 باید توسعه Additive طراحی شود.
6. **هیچ Permission ریزدانه‌ای وجود ندارد**؛ JWT فقط Role Claim دارد. افزودن Claimهای Permission و Policyهای Link نیازمند Backward Compatibility با نقش‌های فعلی است.
7. **Feature Flag در معماری فعلی محدود است** (عمدتاً Configهای Boolean مثل `Tara:ResponseCache:Enabled`). الگوی `IOptionsMonitor`/Configuration برای `Tara:Link:Enabled` قابل استفاده است.
8. **Baseline Build/Test**: Build موفق (۰ خطا)؛ تست‌ها ۱ شکست از پیش موجود دارند (`OpenApi_info_version_matches_api_metadata`: انتظار `0.3.9.1` و مقدار فایل `0.3.8`). جزئیات در `TEST_PLAN.md`.

## نتیجه‌گیری ارزیابی

- **قابل استفاده مجدد مستقیم:** Control/Data Plane، JWT/OIDC/mTLS، Audit/Activity، Snapshot/LKG/Approval/Rollback، Outbox پایه، Health/Readiness، Telemetry/Correlation، Vue/Vuetify/i18n/RTL/Theme، Deployment سرویس‌ها.
- **نیازمند توسعه کنترل‌شده:** RBAC با Permission، Tenant Policy/Quota، Outbox Envelope/Consumer، Analytics رویدادمحور، Redis/Cache، اسکریپت‌های دامنه/گواهی، Redaction در Activity Log.
- **کاملاً جدید:** دامنه Link (Domain/Link/Destination/Category/Tag/Policy/Rule/Experiment/QR/Campaign/Webhook/Jobs)، Resolver در Data Plane، Snapshot کامپایلر Link، صفحه‌های پنل Link و تست‌های تخصصی.
