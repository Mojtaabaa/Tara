# سند معماری نرم‌افزار (SAD) — TARA Link

> نسخه: L0 / 2026-12-27  
> وضعیت: طراحی و برنامه‌ریزی‌شده (هیچ بخشی از L1 تا L4 پیاده‌سازی نشده است)  
> مبنای معماری: TARA Control Plane / Data Plane، .NET 10، YARP 2.3.0، EF Core 10 + SQL Server 2022، Vue 3 + Vuetify 3، Redis/RabbitMQ موجود

## ۱. اصول معماری

1. **حفظ تفکیک Control/Data Plane:** مدیریت، SQL، Policy و انتشار در Control Plane؛ پردازش Redirect در Data Plane و از Snapshot/LKG محلی.
2. **بدون وابستگی Hot Path:** مسیر عادی Redirect نه SQL می‌زند، نه Control Plane را صدا می‌زند، نه RabbitMQ. استثنای محدود و Fail-Closed برای لینک‌های حساس/محدود (`ADR-LINK-05`) نیازمند تأیید است.
3. **یکپارچگی انتشار:** تنظیمات Link مانند ReverseProxy و Gateway در همان چرخه Validate/Plan/Publish/Rollback منتشر می‌شود؛ Snapshot و فایل‌های LKG هم‌نسخه‌اند.
4. **Additive و غیرتخریبی:** هیچ API/جدول/رفتار موجود تغییر Breaking ندارد. Feature Flag پیش‌فرض خاموش در Production.
5. **Modular Monolith:** قابلیت‌های Link به‌صورت Module داخل پروژه‌های موجود Control Plane و یک کتابخانه Data Plane اضافه می‌شوند؛ میکروسرویس جدید ساخته نمی‌شود.
6. **امنیت پیش‌فرض بسته:** هر خطای نامشخص در Snapshot/Policy/Redis حساس = Fail Closed؛ مقصد نامعتبر پذیرفته نمی‌شود؛ هیچ Secret در Snapshot/Log/Export نیست.
7. **قرارداد ثابت:** منطق خالص اعتبارسنجی URL/Slug بین دو Plane در `TARA.Common` مشترک است تا رفتار Control و Data Plane یکی باشد.

## ۲. تصمیم ساختار پروژه‌ها (به‌جای ساخت پروژه‌های پیشنهادی متعدد)

نام‌های `TARA.LinkManagement`، `TARA.LinkResolver`، `TARA.LinkRouting`، `TARA.LinkDomains`، `TARA.LinkAnalytics`، `TARA.LinkSecurity`، `TARA.LinkQRCode`، `TARA.LinkIntegrations`، `TARA.LinkBackgroundJobs`، `TARA.LinkContracts` و `TARA.LinkTests` در سند نیازمندی «پیشنهادی» هستند. تصمیم نهایی:

| کامپوننت منطقی | جایگاه واقعی | نوع | دلیل |
| --- | --- | --- | --- |
| TARA.LinkManagement (Domain/Application) | `src/ControlPlane/TARA.Domain/Links`, `src/ControlPlane/TARA.Application/Links` | Module داخل پروژه موجود | حفظ Modular Monolith؛ جلوگیری از پروژه‌های بی‌دلیل |
| TARA.LinkDomains / LinkSecurity / LinkQRCode / LinkAnalytics / LinkIntegrations / BackgroundJobs (سمت مدیریت) | Folder/Module داخل `TARA.Application/Links/*`، `TARA.Persistence/Links`، `TARA.Management.API/Controllers/Link*` و `TARA.Management.API/Links/*` | Module + HostedService | همان الگوی فعلی Gateway/Release/Analytics در Repository |
| TARA.LinkContracts | `src/Shared/TARA.Contracts/Links/` | Folder در پروژه موجود | DTOها و قرارداد Snapshot/Event مشترک بین دو Plane؛ بدون پروژه جدید |
| قواعد مشترک URL/Slug/Query | `src/Shared/TARA.Common/Links/` | Folder در پروژه موجود | منطق خالص بدون وابستگی به EF/ASP.NET؛ قابل استفاده در هر دو Plane و تست |
| TARA.LinkResolver / TARA.LinkRouting (Data Plane) | **`src/DataPlane/TARA.LinkResolver/`** | **یک پروژه Class Library جدید** | Data Plane نباید به Control Plane یا EF وابسته شود؛ موتور Resolver/Rule/Snapshot/LKG و Middleware باید مستقل تست شود؛ پروژه جدید سرویس/Process جدید نیست |
| TARA.LinkAnalytics (emit در Data Plane) | داخل `TARA.LinkResolver` (Bounded Channel + Dispatcher) با قرارداد در `TARA.Contracts/Links` | Module | emit نباید در مسیر پاسخ Redirect بلاک کند |
| Observability | `src/Observability/TARA.Telemetry` (افزودن Meter/Instrument) | توسعه پروژه موجود | استفاده از OpenTelemetry و Prometheus موجود |
| تست‌ها | `tests/TARA.UnitTests/Links/*`، `tests/TARA.Proxy.IntegrationTests/Links/*`، اسکریپت‌های `scripts/Link-*` و در صورت نیاز `tests/TARA.Link.E2E` در L1/L2 | توسعه پروژه‌های موجود | جلوگیری از پروژه‌های تست موازی؛ ابزارهای E2E/Load جداگانه در L2 |

**نتیجه:** در L1 فقط یک پروژه جدید (`TARA.LinkResolver`) به Solution اضافه می‌شود؛ بقیه به‌صورت Module در پروژه‌های موجود.

## ۳. دیاگرام کامپوننت پیشنهادی

```mermaid
flowchart LR
  subgraph Client["کاربر / سرویس‌ها"]
    U[مرورگر / بازدیدکننده]
    ADM[کنسول مدیریت Vue 3]
    API[مصرف‌کننده API / RASA / JAM / LMS ...]
  end

  subgraph Edge["لایه ورودی"]
    IIS[IIS / VIP / TLS termination<br/>دامنه‌های کوتاه و کنسول]
  end

  subgraph CP["Control Plane — TARA.Management.API"]
    AUTH[Auth: JWT / OIDC / mTLS / API Consumer]
    CTRL[Link Controllers + Application Services<br/>Links / Domains / Categories / Tags / Policies]
    ENG[Domain Services<br/>Slug, URL Policy, Routing Compiler, QR, Experiments]
    SNAP[Snapshot Publish/Rollback<br/>YARP + Gateway + Link]
    JOBS[Hosted Jobs<br/>Analytics Consumer/Rollup, Import/Export, Webhook Delivery, Health Aggregation]
    INT[Integrations<br/>Outbox Dispatcher, RabbitMQ, Webhooks]
    DB[(SQL Server 2022<br/>config / gateway / links / audit / integrations)]
  end

  subgraph DP["Data Plane — TARA.Proxy.Host"]
    PIPE[ASP.NET Core Pipeline<br/>Limits, Correlation, Guards, Security Headers]
    LINKRES[TARA.LinkResolver<br/>Snapshot Provider + Resolver Middleware]
    GW[TARA.Gateway<br/>Auth, Tenant, RateLimit, Concurrency]
    YARP[YARP Reverse Proxy<br/>Routes / Clusters / Balancing / Health]
    HEALTH[TARA.Health<br/>Active/Passive + Circuit/Outlier]
    EMIT[Link Event Sink<br/>Bounded Channel + Drop Metrics]
    LKG[(Local LKG<br/>snapshot.json + gateway.json + links.json)]
  end

  subgraph Cache["وضعیت مشترک اختیاری/مصوب"]
    REDIS[(Redis<br/>Rate Limit / Cache / حساس‌ها)]
    RMQ[(RabbitMQ<br/>Events)]
  end

  U -->|HTTPS GET/HEAD domain/slug| IIS
  ADM -->|HTTPS /api/v1| IIS
  API -->|HTTPS /api/v1| IIS
  IIS -->|Management API| AUTH
  IIS -->|Proxy Host| PIPE
  AUTH --> CTRL
  CTRL --> ENG
  CTRL --> DB
  SNAP --> DB
  SNAP -->|نوشتن اتمیک LKG / Polling| LKG
  JOBS --> DB
  INT --> RMQ
  JOBS --> RMQ
  PIPE --> LINKRES
  LINKRES -->|link domain| EMIT
  LINKRES -->|not link domain| GW
  GW --> YARP
  YARP --> HEALTH
  YARP -->|forward| Backends[سرویس‌های مقصد]
  LINKRES -->|HTTP Redirect به مقصد| U
  EMIT -.->|async| RMQ
  LINKRES -.->|فقط لینک حساس/محدود| REDIS
  GW -.->|Rate Limit/Cache| REDIS
  LKG --- LINKRES
  LKG --- YARP
  LKG --- GW
```

## ۴. جریان درخواست Redirect (L1)

1. درخواست `GET/HEAD https://go.example.com/aB7x9Km?...` به IIS/VIP و سپس Proxy.Host می‌رسد.
2. Pipeline موجود اجرا می‌شود: RequestLimits → CorrelationId → EnvironmentGuard → ApiVersionRouting → ResponseCache → Analytics → ShadowMirroring → Health.
3. `LinkResolverMiddleware` قبل از `MapReverseProxy` (و نه روی مسیرهای داخلی `/health`, `/metrics`, `/ops`, `/api`) اجرا می‌شود:
   - اگر `Tara:Link:ResolverEnabled=false` → عبور به Pipeline موجود (رفتار قبلی).
   - اگر Host در Snapshot لینک‌ها ثبت نشده باشد → عبور کامل به YARP (عدم تداخل با TARA فعلی).
   - اگر Host ثبت‌شده باشد و Method غیر از GET/HEAD باشد → 405 با `Allow: GET, HEAD`.
   - اگر Path چند Segment، خالی یا Prefix رزروشده باشد → 404 برند (یا عبور برای مسیرهای داخلی خود Proxy).
4. Resolver از Snapshot محلی (فایل `links.json` + حافظه) رکورد `(Host, SlugNormalized)` را می‌خواند؛ بدون SQL/Control Plane/شبکه.
5. بررسی سیاست: Enabled، Soft-Delete، ValidFrom/ValidUntil، دامنه فعال/تأییدشده، سیاست‌های دسترسی، Rate Limit (در حافظه؛ Redis اختیاری)، Query Policy.
6. انتخاب Destination (L1: Primary؛ L3: Rule/Weight/Health/Fallback).
7. صدور پاسخ:
   - `302 Found` پیش‌فرض با `Location` امن؛ `Cache-Control: no-store`.
   - `301/308` فقط برای لینک‌های Static/Permanent با سیاست صریح و غیرقابل ویرایش.
   - `303 See Other` برای POST تأیید لینک حساس (L2) و Redirect به مقصد.
   - خطا: 404/410/429/503/400 طبق `BUSINESS_RULES.md`.
8. ثبت رویداد به `ILinkEventSink` حافظه‌ای محدود (غیرمسدودکننده) و سپس پاسخ. اگر Buffer پر باشد Drop + متریک؛ Redirect متوقف نمی‌شود.

```mermaid
sequenceDiagram
  autonumber
  participant C as Client
  participant P as Proxy Pipeline
  participant R as LinkResolver (memory/LKG)
  participant S as Event Sink (bounded)
  participant B as Background Dispatcher
  participant M as Management API Consumer
  participant DB as SQL links
  C->>P: GET https://go.example.com/aB7x9Km
  P->>R: Resolve(Host, Slug, headers)
  R->>R: Snapshot lookup + Policy/Expiry/Usage check
  alt معتبر
    R-->>C: 302 Location: https://dest/...
    R--)S: TryEnqueue(click event)
  else ناموجود/غیرفعال/منقضی
    R-->>C: 404 / 410 (برند)
    R--)S: TryEnqueue(failure event)
  else Rate limit
    R-->>C: 429 + Retry-After
  else Snapshot/حساس unavailable
    R-->>C: 503
  end
  S--)B: Batch
  B--)M: Async publish/ingest
  M->>DB: Dedup + Raw/Rollup
```

## ۵. انتشار Snapshot و LKG

### ۵.۱ افزودن بخش Link به انتشار موجود

- `LinkSnapshotCompiler` در `TARA.Application/Links` (یا `TARA.Persistence/Links`) داده‌های تأییدشده Link را از SQL می‌خواند و یک سند Canonical JSON می‌سازد:
  - `schemaVersion` (مثلاً 1)
  - `version` (هم‌نسخه با ConfigurationVersion یا نسخه مستقل صعودی)
  - `generatedUtc`
  - `domains`: Host نرمال‌شده → تنظیمات دامنه (فعال، تأییدشده، سیاست پیش‌فرض، وضعیت)
  - `links`: برای هر `(domain, slug)`: Id کوتاه، وضعیت، نوع Redirect، ValidFrom/Until، Destination/Policy خلاصه، Query Policy، حداقل سیاست‌های امنیتی (بدون Hash رمز)
  - `routing` (L3): Ruleها/Experimentها/Destination Health خلاصه
  - `settings`: طول Slug، Reserved Slugs، سیاست‌های Rate Limit عمومی
- `LinkLkgWriter` فایل `links.json` را در همان مسیر `LkgPaths.GetLkgDirectory()` به‌صورت اتمیک می‌نویسد: نوشتن `links.json.tmp` سپس `File.Move(..., overwrite: true)`. فایل شامل `version`, `sha256` (روی canonical resolver payload), `schemaVersion`, `resolver` است.
- `SnapshotPublishService` هنگام Publish و Rollback بعد از نوشتن Snapshot و Gateway، `links.json` را هم می‌نویسد. خروجی Snapshot همچنان بدون Secret است.
- `LkgReadiness`/`ProxyReadinessHealthCheck` در ادامه باید بررسی کند که اگر `ResolverEnabled` است، `links.json` معتبر (Hash/Schema) بارگذاری شده باشد؛ در غیر این صورت readiness=503 (Fail Closed).

### ۵.۲ مصرف در Data Plane

- `LinkResolverPolicyProvider` (در `TARA.LinkResolver`) با `FileSystemWatcher` روی `links.json` و بارگذاری اولیه:
  - JSON را می‌خواند، `schemaVersion` پشتیبانی‌شده را بررسی می‌کند، SHA-256 محتوا را با فیلد `sha256` مقایسه می‌کند.
  - در صورت خطا/Checksum نامعتبر، نسخه معتبر قبلی در حافظه حفظ می‌شود و هشدار لاگ می‌شود.
  - ساختار Immutable (Dictionaryهای از پیش ساخته‌شده) برای Lookup سریع O(1) و بدون Allocation اضافه در مسیر داغ.
- نگاشت Host با `StringComparer.OrdinalIgnoreCase`؛ Slug نرمال‌شده با `StringComparer.Ordinal` (Lowercase).
- نسخه `links.json` با نسخه Configuration Snapshot هم‌گام است تا Rollback سه فایل را هم‌زمان برگرداند.

### ۵.۳ محدودیت سازگاری نسخه

- Nodeهای قدیمی که بخش Link را نمی‌شناسند، فایل `links.json` را نادیده می‌گیرند؛ بنابراین Publish زمانی که `ResolverEnabled` فعال است باید فقط روی Nodeهای سازگار (Heartbeat capability) مجاز باشد، یا Resolver در Nodeهای قدیمی خاموش بماند. در L1 حداقل شرط: همه Nodeهای فعال همان نسخه Binary را داشته باشند (طبق رویه Rolling Upgrade موجود) و Publish ID در Audit ثبت شود.

## ۶. مسیر داده Data Plane و قواعد عدم تداخل

- Resolver فقط روی **Hostهای ثبت‌شده به‌عنوان LinkDomain** فعال می‌شود. دامنه‌های TARA Proxy فعلی در Snapshot لینک ثبت نمی‌شوند؛ در نتیجه Pipeline YARP بدون تغییر می‌ماند.
- **اولویت مسیرهای داخلی:** `/health/*`, `/metrics`, `/ops/*`, `/_debug/*`, `/api/*`, `/.well-known/*`, `/__tara/*`, `/favicon.ico`, `/robots.txt` هرگز به‌عنوان Slug تفسیر نمی‌شوند. این فهرست هم در زمان ایجاد Slug رزرو است و هم در Resolver بررسی می‌شود.
- **تعارض Host:** اگر یک Host هم LinkDomain و هم YARP Route باشد، برای Path غیررزروشده تصمیم باید صریح باشد: در L1 Publish Validation خطا می‌دهد و اجازه ثبت Host مشترک را نمی‌دهد (جلوگیری از Ambiguity و Cache Poisoning). برای Pathهای رزروشده Policy صریح است.
- **Redirect در برابر Proxy:** Resolver هرگز درخواست را به مقصد Proxy نمی‌کند؛ فقط `Location` برمی‌گرداند و هیچ اتصال خروجی در Hot Path (به‌جز Redis حساس‌ها در L2) ندارد.

## ۷. ماژول‌های Control Plane

| ماژول | مسئولیت | جایگاه |
| --- | --- | --- |
| LinkDomainModule | CRUD دامنه، Defaultها، Verification (TXT/Admin)، رفع تعارض، شمارش لینک، محافظت حذف | `TARA.Application/Links/Domains`, `TARA.Persistence/Links` |
| LinkModule | CRUD لینک، Slug، Lifecycle، Duplicate، Bulk Enable/Disable، فیلتر/صفحه‌بندی، Restore | `TARA.Application/Links` |
| LinkTaxonomyModule | Category/Tag و Mapping | همان |
| LinkPolicyModule | Query String Policy، Access Policy (L2)، Tenant Policy (L4)، Blocklist/Quarantine | `TARA.Application/Links/Security` |
| LinkRoutingModule (L3) | Destination، Rule، Simulator، Experiment، Compiler | `TARA.Application/Links/Routing` |
| LinkAnalyticsModule | Ingestion، Dedup، Rollup، Report، Export | `TARA.Application/Links/Analytics`, `TARA.Persistence/Links`, HostedService |
| LinkIntegrationModule (L4) | Event Envelope، Webhook، API Consumer، Campaign، RASA Adapter | `TARA.Application/Links/Integrations`, `TARA.Management.API/Links` |
| LinkJobsModule | Import/Export/Bulk/Retention/Health aggregation | HostedServiceها در `TARA.Management.API/Links` |

## ۸. همگام‌سازی Cache در چند Node

- **L1:** هر Node فقط Snapshot خود را در حافظه نگه می‌دارد؛ تغییر لینک پس از Publish و بارگذاری `links.json` در Nodeها اعمال می‌شود. زمان اعمال = Poll/FileWatcher موجود (≤ چند ثانیه) و در SLO مستند می‌شود.
- **L2 (اختیاری):** Cache توزیع‌شده Redis با کلید `tara:link:{environment}:{domain}:{slug}` و TTL کوتاه؛ Invalidation با انتشار رویداد `LinkChanged` روی RabbitMQ/Outbox یا نسخه‌بندی Snapshot. در نبود Redis، Cache محلی/حافظه‌ای و Fail-Closed فقط برای حساس‌ها.
- **Cache Key** هرگز فقط Slug نیست؛ شامل Environment/Domain/Tenant و Version یا Snapshot Epoch است تا Cache Poisoning و نشت Tenant رخ ندهد.
- **Negative Cache** کوتاه (مثلاً ۵-۱۵ ثانیه) و قابل خاموش‌سازی؛ برای لینک‌های حساس/محدود غیرفعال.

## ۹. سیاست حساس‌ها (Redis) و Fail-Closed

- در L2، برای لینک‌های Password-Protected، Single-Use و Limited-Use:
  - Snapshot فقط `RequiresPassword`, `SingleUse`, `MaxUses`, `PolicyId` را دارد؛ **هیچ Hash یا رمزی در Snapshot/Export نیست**.
  - Hash رمز در SQL (`links.LinkAccessPolicies`) ذخیره می‌شود؛ برای بررسی در Data Plane، Verifier به Redis منتقل می‌شود (`tara:link:secret:{linkId}`) یا در صورت نبود Redis، Resolver برای این لینک‌ها **503 Fail-Closed** می‌دهد.
  - مصرف Single-Use/Limited با اسکریپت اتمیک Lua در Redis (`INCR`/`DECR` + Limit check + idempotent op) انجام می‌شود؛ نتیجه به‌صورت رویداد برای Reconciliation در SQL ثبت می‌شود.
  - HEAD هرگز مصرف نمی‌کند؛ برای لینک‌های حساس صفحه تأیید (Interstitial) با POST امن (Antiforgery/Token) استفاده می‌شود.
- این طراحی استثنای صریح بر قاعده «No Redis in hot path» است و بدون تأیید `D-01` اجرا نمی‌شود.

## ۱۰. Analytics Pipeline

- **L1 (پایه):** Data Plane رویداد را در Channel با ظرفیت محدود (مثلاً 10,000) قرار می‌دهد؛ سیاست Drop = `DropWrite` (یا حذف قدیمی‌ترین با شمارنده) تا هرگز Response Redirect بلاک نشود. Dispatcher دسته‌ای (مثلاً هر 1 ثانیه یا 200 رویداد) رویداد را به Management API داخلی (Ingestion Endpoint با mTLS/JWT سرویس یا صف محلی) می‌فرستد؛ در صورت خطا Retry با Backoff محدود و Drop + متریک. ذخیره در جدول `LinkClickEvents` و به‌روزرسانی Rollup پایه.
- **L2 (کامل):** RabbitMQ به‌عنوان Transport اصلی (در صورت IsEnabled): صف/Exchange پایدار `tara.link.events`، Publisher Confirm، Consumer در Management API با Prefetch محدود، Inbox/Dedup بر اساس `EventId`، Retry/Backoff، DLQ. در نبود RabbitMQ، Fallback قابل تنظیم (Ingestion HTTP یا Drop با متریک) و هرگز Redirect متوقف نمی‌شود.
- **Dedup:** `EventId` GUID در زمان ثبت در Data Plane تولید می‌شود؛ در SQL کلید یکتای `LinkClickEvents.EventId` و جدول Inbox برای Consumer؛ پردازش Idempotent.
- **حریم خصوصی:** IP کامل ذخیره نمی‌شود؛ Visitor Key = HMAC روزانه با Salt چرخشی (قابل تنظیم)؛ Query String، Token، Credential و PII لاگ/ذخیره نمی‌شوند؛ GeoIP/Device/Bot تقریبی و با برچسب «تقریبی» در UI.

## ۱۱. RBAC، Tenant و Feature Flag

- Claimهای Permission (مثل `links.view`) به JWT اضافه می‌شوند؛ Policyهای Link با Fallback نگاشت Roleهای موجود (`Admin` همه، `Viewer` فقط خواندن، `TenantOperator` دامنه Tenant خودش) سازگار می‌مانند.
- `TenantId` در همه موجودیت‌های Link و در Query/Unique/Cache/Event/Job اعمال می‌شود؛ `Admin` می‌تواند همه Tenantها را ببیند، `TenantOperator` فقط Tenant Claim خود.
- Feature Flag در Management API با `IOptionsMonitor`/Endpoint Filter و در Data Plane با Config/Snapshot کنترل می‌شود؛ Console با Endpoint تنظیمات/قابلیت‌ها منو را نمایش می‌دهد (نه Hardcode).

## ۱۲. Observability

- Meter جدید `TARA.Link` در `TARA.Telemetry` یا `TARA.LinkResolver` با Instrumentهای:
  - `tara_link_requests_total`, `tara_link_redirects_total`, `tara_link_errors_total`
  - `tara_link_resolution_duration` (Histogram)
  - `tara_link_cache_hits_total`, `tara_link_cache_misses_total`
  - `tara_link_expired_requests_total`, `tara_link_rate_limited_total`, `tara_link_security_blocked_total`
  - `tara_link_analytics_queue_depth`, `tara_link_analytics_events_dropped_total`
  - `tara_link_destination_health`, `tara_link_webhook_failures_total`
- Labelها محدود: `result`, `status`, `redirect_type`, `domain` (تعداد کم) — بدون Slug، URL، VisitorId، TenantId پرتعداد.
- Health: `/health/live`, `/health/ready` موجود + `/health/details` جدید با مجوز داخلی (وضعیت Snapshot، نسخه Link، عمق صف، وضعیت Redis/RabbitMQ بدون جزئیات حساس).

## ۱۳. High Availability و Disaster Recovery

- چند Node Data Plane بدون State مشترک (به‌جز Redis حساس‌ها) کار می‌کنند؛ LKG محلی هر Node از Publish همگام می‌شود.
- Rollback با Activate نسخه قبلی و بازنویسی `links.json` انجام می‌شود؛ Node در صورت خطای اعمال، نسخه حافظه/دیسک قبلی را نگه می‌دارد.
- Backup/Restore SQL شامل Schema `links`؛ LKG قابل بازسازی از Snapshot منتشرشده است.
- قطع SQL/Control Plane پس از استقرار Snapshot: Redirect عادی ادامه دارد؛ امکاناتی مثل ساخت لینک جدید، Analytics Ingestion در صورت نبود Buffer محلی، و لینک‌های حساس (L2) طبق سیاست Fail-Closed عمل می‌کنند.
- Graceful Shutdown: ابتدا readiness=503 و Drain، سپس Dispatcher تلاش می‌کند Buffer را خالی کند تا Deadline؛ رویدادهای باقی‌مانده از دست می‌روند و متریک Drop ثبت می‌شود (مستند).

## ۱۴. استقرار و پیکربندی

- دو سرویس موجود: `TARA.Management.API` و `TARA.Proxy` (Windows Service)؛ Console روی IIS.
- دامنه‌های کوتاه در IIS/VIP به Proxy.Host هدایت می‌شوند (Binding/SNI و گواهی توسط عملیات).
- کلیدهای Config جدید (پیشنهادی):
  - `Tara:Link:Enabled` (false در Production)
  - `Tara:Link:ResolverEnabled` (false در Production)
  - `Tara:Link:Defaults:SlugLength=8`, `SlugMinLength=8`, `SlugMaxLength=16`, `ReservedSlugs[]`
  - `Tara:Link:Analytics:Enabled`, `QueueCapacity`, `BatchSize`, `FlushIntervalMs`, `DropPolicy`, `RetentionDaysRaw=30`
  - `Tara:Link:Usage:RedisConnectionString` (اختیاری/محدود به لینک حساس، نیازمند تأیید)
  - `Tara:Link:RateLimit:*` (InMemory/Redis، FailClosed)
  - `Tara:Link:Routing:Enabled`, `HealthProbe:*`
  - `Tara:Link:Webhooks:Enabled`, `SigningKeyRing:*` (ارجاع امن)
- Secrets فقط از Config امن/Windows Certificate Store/Secret Store؛ هیچ Secret در `sandbox/*.json` نهایی Production یا Repository.

## ۱۵. گزینه‌های رد‌شده

| گزینه | دلیل رد |
| --- | --- |
| میکروسرویس مستقل Link | نقض الزام یکپارچگی، افزایش پیچیدگی Deployment/Auth/Audit/Tenant |
| ذخیره لینک‌ها در Redis به‌عنوان منبع حقیقت | نیاز به Audit/Transaction/Query/Reporting و Rollback SQL |
| Query مستقیم SQL از Data Plane | نقض NFR-01 و معماری Control/Data Separation |
| استفاده از YARP Proxy برای Redirect | Redirect با Proxy متفاوت است؛ Forward به مقصد باعث SSRF/هزینه/latency و رفتار نادرست می‌شود |
| ارزیابی قوانین با Dynamic LINQ/Expression/C# | خطر امنیتی اجرای کد و پیچیدگی Audit؛ Rule Engine باید Data-driven باشد |
| ذخیره Password Hash در Snapshot/Export | نقض قاعده «No Secret in Snapshot/Export»؛ به Redis Fail-Closed منتقل شد |

## ۱۶. ارتباط با تصمیم‌های معماری

جزئیات هر تصمیم در پوشه `ADR/`:
`ADR-LINK-01` ساختار ماژولار، `02` Snapshot/LKG، `03` Resolver/Pipeline، `04` Slug/URL، `05` حساس‌ها و Redis، `06` Analytics، `07` Tenant/RBAC، `08` API/Idempotency، `09` Routing/Experiments، `10` بسته‌های QR/Excel، `11` Event/Webhook/Integration، `12` دامنه و گواهی.

## L4 Addendum (2026-12-28) - Architecture Extension

L4 adds only Control Plane modules in `src/ControlPlane/TARA.Persistence/Links` and Management API controllers/workers; Data Plane (Proxy/Gateway/LinkResolver) hot path is unchanged. Components: `LinkEnterprisePolicyService`, `LinkApiConsumerService` + `LinkApiConsumerAuthenticationMiddleware`, `LinkWebhookService` + delivery worker, `LinkNotificationService` + notification worker, `LinkCampaignService`, `LinkScheduledReportService` + report worker, `LinkEnterpriseDashboardService`/`LinkAutomationService` + automation worker. Events reuse the existing `LinkOutbox`/`LinkEventEnvelope` and `OutboxDispatcherHostedService` fan-out; no parallel event bus, identity provider, permission catalog or audit store was introduced. Shared SSRF address policy lives in `TARA.Common.Links` (`LinkOutboundSecurity.cs`). Webhook secrets use AES-GCM with configuration-provided key; API consumer secrets are SHA-256 hashed. Quota gates and hosted workers are process-local/single-instance in L4 and require distributed leasing/serialization for multi-node Production. Full design in `ENTERPRISE_INTEGRATION_DESIGN.md`; decisions in ADR-LINK-15 and ADR-LINK-16.

## RC Hardening Addendum (2026-12-28)

Added `LinkDistributedCoordination.cs` in Persistence: `LinkSqlCoordination` (SQL Server `sp_getapplock` transaction wrapper, test-only local fallback), `LinkWorkClaim` (atomic SQL claim/renew/release, concurrency-token fencing), `LinkWorkerLeaseService` (`links.WorkerLeases`). Outbox dispatcher, webhook delivery, notification, scheduled report, bulk job workers claim rows; lifecycle automation/probes/rollup/retention acquire leases. `LinkSecretProtector` v2 key-id envelope + previous key ring. RASA adapter uses shared `LinkAddressPolicy`. Additive migration `20261228112531_RC_DistributedCoordination`. Control/Data Plane separation and redirect hot path unchanged; no parallel infra/packages; architecture decisions in ADR-LINK-17. Full RC review: `FINAL_ARCHITECTURE_REVIEW.md`.