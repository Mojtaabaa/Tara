# تحلیل شکاف (Gap Analysis)

> مبنا: `CURRENT_ARCHITECTURE_ASSESSMENT.md` — تاریخ 2026-12-27  
> درجه اهمیت: **Critical** (بدون آن فاز پذیرفته نمی‌شود)، **High** (لازم برای الزام فاز)، **Medium** (کیفیت/عملیات)، **Low** (بهبود).

| شناسه | شکاف | وضعیت فعلی TARA | اثر بر TARA Link | درجه | فاز | راهکار پیشنهادی |
| --- | --- | --- | --- | --- | --- | --- |
| GAP-01 | موجودیت‌های دامنه Link | وجود ندارد | هیچ لینک/دامنه/دسته/تگ قابل ذخیره نیست | Critical | L1 | Schema `links` + مهاجرت EF Core Additive در `TARA.Persistence` |
| GAP-02 | Resolver عمومی در Data Plane | وجود ندارد | کوتاه‌سازی و Redirect کار نمی‌کند | Critical | L1 | کتابخانه `TARA.LinkResolver` + Middleware قبل از YARP با مالکیت Host/Slug |
| GAP-03 | توزیع تنظیمات Link به Nodeها | Snapshot فقط ReverseProxy و Gateway دارد | لینک ایجادشده در Node دیده نمی‌شود و Rollback یکپارچه نیست | Critical | L1 | `LinkSnapshotCompiler` + `links.json` با Version/Sha256 در LKG و Watcher اتمیک |
| GAP-04 | دامنه اختصاصی، DNS Verification و گواهی | فقط mTLS نود؛ مدیریت دامنه/گواهی عمومی وجود ندارد | تأیید مالکیت دامنه و HTTPS طبق نیاز سازمانی ممکن نیست | Critical | L1 | جدول‌های Domain/Verification + سرویس DNS TXT/تأیید مدیر + متادیتای گواهی و Runbook عملیات IIS |
| GAP-05 | Permission ریزدانه | فقط Roleهای Admin/Viewer/TenantOperator/Node | `links.*` قابل کنترل دقیق نیست؛ Viewer نباید بتواند تغییر دهد | High | L1 | Permission Catalog ثابت + Claim در JWT + Policyهای Link با Fallback نقش‌های موجود |
| GAP-06 | Tenant Policy و Quota | فقط Tenant و ExternalKey؛ بدون سیاست/سهمیه | سقف لینک، دامنه پیش‌فرض، نرخ ساخت و جداسازی کامل ممکن نیست | High | L1 (پایه) / L4 (کامل) | `TenantId` در موجودیت‌ها + `LinkTenantPolicies` + شمارنده/Quota اتمیک |
| GAP-07 | جداسازی Tenant در Query/Cache/Event/Job | فقط Scope کنترلر و Middleware مسیر Gateway | خطر نشت بین Tenantها در Link | Critical | L1 | Query Filter صریح بر اساس Environment/Tenant، تست‌های منفی، Cache Key شامل Domain/Slug/Tenant |
| GAP-08 | Audit Redaction برای رمز/Secret | ActivityLog بدنه Write را تا ۶۰۰۰ کاراکتر ذخیره می‌کند | افشای رمز لینک/Secret Webhook در Audit | Critical | L1/L2 | افزودن Redaction فیلدهای حساس قبل از ذخیره (پوشش مسیرهای Link و Webhook) + تست |
| GAP-09 | Idempotency | پیاده‌سازی عمومی وجود ندارد (فقط ETag در NodeSync) | ایجاد تکراری با Retry کلاینت/Bulk | High | L1 | جدول `LinkIdempotencyKeys` و هدر `Idempotency-Key` روی Create/Bulk |
| GAP-10 | Optimistic Concurrency | RowVersion در چند جدول Gateway/Release هست ولی در APIهای Link باید اعمال شود | Lost Update در ویرایش هم‌زمان | High | L1 | `RowVersion` + `If-Match`/`ETag` و 412/428 |
| GAP-11 | Analytics رویدادمحور Link | Collector حافظه‌ای Proxy + Rollup یکسان برای همه Environmentها | آمار per-link/per-tenant/کشور/دستگاه دقیق نیست | High | L1 (پایه) / L2 (کامل) | Kanal bounded در Proxy + Ingestion Async + Consumer/Rollup در Control Plane |
| GAP-12 | Privacy داده Analytics | IP کامل در Analytics فعلی ذخیره نمی‌شود ولی مدل رویداد وجود ندارد | ذخیره IP/Query حساس نقض حریم خصوصی است | High | L1/L2 | Visitor Key با Salt روزانه، عدم ذخیره IP کامل، حذف Query/Token از رویداد |
| GAP-13 | Cache توزیع‌شده و Invalidation | `TaraResponseCacheMiddleware` حافظه‌ای و بدون Invalidation/محدودیت حجم | بار SQL/تأخیر انتشار و Cache Poisoning | High | L2 | Cache درون‌حافظه با Snapshot + Redis اختیاری، کلید Domain/Slug/Tenant، Stampede Protection، Negative Cache کوتاه |
| GAP-14 | Redis برای مصرف اتمیک لینک‌های حساس | فقط Rate Limit؛ بدون شمارنده مشترک | نقض Single-Use/Limited در چند Node | Critical | L2 | شمارنده اتمیک Redis (Lua) با Fail-Closed و مصالحه با DB (`ADR-LINK-05`) |
| GAP-15 | RabbitMQ Consumer / DLQ / Dedup پایدار | فقط Publisher و Outbox با Fallback لاگی | رویدادهای کلیک گم یا تکراری می‌شوند | High | L2 | Consumer با Inbox/Dedup، Retry/Backoff، DLQ، متریک Drop |
| GAP-16 | QR Code | وجود ندارد | نیاز L2 | High | L2 | `QRCoder` (تأیید بسته) + خروجی PNG/SVG + تست Decode با ZXing.Net |
| GAP-17 | Bulk/Import/Export | فقط Export/Import تنظیمات (JSON) | نیاز L2 برای CSV/Excel و Job | High | L2 | Background Job + Preview/Validation + محدودیت حجم + Sanitize Formula Injection (نیازمند ClosedXML/تأیید) |
| GAP-18 | Smart Destination/Rule/Experiment | مفاهیم Route/Cluster/Canary موجود ولی برای Redirect مناسب نیست | نیاز L3 | High | L3 | مدل `LinkDestinations`، `LinkRoutingRules`، `LinkExperiments` و کامپایل به Snapshot |
| GAP-19 | Health مقصدهای Redirect | Health فعلی مخصوص YARP Destination است | انتخاب مقصد ناسالم و SSRF | High | L3 | توسعه الگوی `TARA.Health` با Probe امن (کنترل DNS/IP) و انتشار وضعیت در Snapshot |
| GAP-20 | Webhook و Event Envelope | Outbox ساده با Payload آزاد؛ بدون امضا/تحویل/Replay | نیاز L4 | Medium | L4 | Envelope استاندارد، Subscription/Delivery، HMAC + Timestamp + Nonce، Retry/Backoff/DLQ |
| GAP-21 | API Consumer با Scope | Gateway API Keyها Scope/Expiry/IP ندارند | نیاز L4 | High | L4 | توسعه Additive مدل کلید یا جدول `LinkApiConsumers` با Scope و Revoke و Audit |
| GAP-22 | Campaign و UTM | وجود ندارد | نیاز L4 | Medium | L4 | `LinkCampaigns` + UTM Generator + گزارش‌ها |
| GAP-23 | Integration با RASA/JAM/LMS/TMS/RAAVI/CDN | فقط Outbox Status و MIRA؛ RASA Integration واقعی وجود ندارد | نیاز L4 | Medium | L4 | قرارداد REST/SDK + Mock + اتصال واقعی حداقل با یک سامانه در دسترس و تست E2E |
| GAP-24 | Frontend ماژول Link | صفحات فعلی فقط Clusters/Routes/Gateway/Analytics/... هستند | نیاز L1 تا L4 | High | L1+ | صفحات جدید Vue/Vuetify + منوی Permission/Flag Aware + i18n/RTL/Dark |
| GAP-25 | Health `/health/details` | فقط live/ready | پایش جزئیات داخلی | Medium | L1 | Endpoint با احراز هویت و اطلاعات غیرحساس (نسخه Snapshot، وضعیت Link، صف) |
| GAP-26 | متریک‌های Link و PRTG | متریک‌های Health و ASP.NET پیش‌فرض | پایش Link و SLO | Medium | L1-L3 | Meter `TARA.Link` با نام‌های استاندارد و مستند PRTG |
| GAP-27 | OpenAPI Drift | تست Baseline به‌دلیل نسخه `0.3.9.1` vs `0.3.8` ناموفق است | CI قرمز از قبل | Medium | L1 (پیش‌نیاز سبز شدن CI) | Export مجدد Snapshot یا همگام‌سازی نسخه طبق فرآیند موجود (نیازمند تأیید) |
| GAP-28 | Deployment دامنه/گواهی | اسکریپت نصب Site/Service دارد ولی Binding دامنه Link/Certificate ندارد | راه‌اندازی دامنه کوتاه دستی و خطاپذیر | Medium | L1 | مستند Runbook + توسعه اسکریپت نصب/به‌روزرسانی برای Binding و بررسی گواهی |
| GAP-29 | E2E/UI/Load/Security/Soak Suites | فقط Unit/Integration محدود | اثبات معیارهای L1-L4 | High | L1-L2 | افزودن Playwright/Vitest یا ابزار مصوب UI، k6 برای Load/Soak، تست‌های امنیتی خودکار |
| GAP-30 | Cache/Rate Limit چندلایه برای Resolver | Rate Limit Gateway روی Route/Cluster است نه دامنه/Slug | Bot Abuse و Enumeration | High | L1/L2 | Rate Limit عمومی برای Redirect (In-Memory سبک + Redis اختیاری) با 429 و Retry-After |

## اولویت‌بندی شکاف‌ها

1. **پیش‌نیاز L1:** GAP-01, 02, 03, 04, 05, 06 (پایه), 07, 08, 09, 10, 11 (پایه), 12, 24, 25, 26, 27, 28, 29 (پایه), 30 (پایه).
2. **پیش‌نیاز L2:** GAP-13, 14, 15, 16, 17, 12 (کامل), 29 (کامل).
3. **پیش‌نیاز L3:** GAP-18, 19.
4. **پیش‌نیاز L4:** GAP-20, 21, 22, 23, 06 (کامل).

## تناقض‌های نیازمند تصمیم

| شناسه | تناقض | گزینه پیشنهادی | مالک تصمیم |
| --- | --- | --- | --- |
| D-01 | AGENTS.md می‌گوید SQL/Redis/RabbitMQ در Hot Path ممنوع است (به‌جز Quota توزیع‌شده مصوب P3)؛ اما L2 مصرف اتمیک Single-Use/Limited در چند Node و رمز لینک می‌خواهد | استفاده Redis با Fail-Closed فقط برای لینک‌های حساس/محدود + تأیید صریح به‌عنوان استثنای مصوب (`ADR-LINK-05`) | Architect / Security |
| D-02 | سند L0 مسیر API را `/api/v1/links` پیشنهاد داده؛ کد موجود همه APIها را زیر `/api/v1/environments/{environmentId}/...` دارد | استفاده از Environment Scope مطابق Convention موجود (`/api/v1/environments/{environmentId}/links`) | Architect / API Owner |
| D-03 | «عدم استفاده مجدد فوری از Slug حذف‌شده» با Unique Constraint و Soft Delete | نگه‌داشتن ردیف Tombstone تا Purge صریح پس از Retention؛ عدم آزادسازی خودکار | Product / Architect |
| D-04 | بسته‌های جدید برای QR و Excel | درخواست تأیید `QRCoder`، `ZXing.Net` (فقط تست)، `ClosedXML` در L2 | Architect |
| D-05 | رمز لینک در Snapshot ذخیره نشود (قاعده موجود) اما Resolver باید آن را بررسی کند | ذخیره Hash در SQL و Mirror امن در Redis؛ در Snapshot فقط Flag سیاست (`ADR-LINK-05`) | Security / Architect |
| D-06 | Analytics از طریق RabbitMQ یا Pull؟ | L1: Buffer محدود + Ingestion API داخلی؛ L2: RabbitMQ Producer/Consumer با Fallback و Drop Metric | Architect |
| D-07 | Certificate lifecycle دامنه‌ها | مدیریت گواهی با IIS/Windows Certificate Store و ابزار موجود؛ TARA فقط متادیتا/انقضا نمایش می‌دهد؛ ACME در دامنه این پروژه نیست | DevOps / Security |
| D-08 | تست Baseline ناموفق OpenAPI | رفع هم‌زمان در اولین بسته L1 یا بسته مستقل با تأیید (بدون تغییر رفتاری) | Tech Lead |
| D-09 | نقش‌های جدید Link در برابر نقش‌های موجود | Permission Claim + نگاشت نقش‌های موجود؛ افزودن نقش‌های Link به‌صورت اختیاری در Seed/Config | Product / Security |
