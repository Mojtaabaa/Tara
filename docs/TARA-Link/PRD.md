# سند نیازمندی محصول (PRD) — TARA Link

> محصول: TARA Link — مدیریت هوشمند لینک‌ها (Smart Link Management)  
> نوع: ماژول داخل سامانه TARA (نه محصول مستقل)  
> نسخه سند: L0 / 2026-12-27  
> وضعیت: طراحی و برنامه‌ریزی — بدون کد پیاده‌سازی در این فاز

## ۱. چشم‌انداز محصول

TARA Link به سازمان‌ها امکان می‌دهد لینک‌های کوتاه سازمانی را روی دامنه‌های اختصاصی خودشان ایجاد، مدیریت، تحلیل، کنترل امنیتی و به‌صورت هوشمند مسیریابی کنند. این ماژول از Control Plane و Data Plane موجود TARA استفاده می‌کند تا:

- ایجاد و مدیریت لینک بدون نیاز به سرویس خارجی انجام شود.
- پردازش Redirect در Data Plane و بدون وابستگی به SQL/Control Plane باشد.
- سیاست‌های امنیتی، چند‌مستأجری، Audit و انتشار تنظیمات با استانداردهای TARA یکسان باشد.
- قابلیت‌های تحلیل، QR، Bulk، مسیریابی هوشمند، A/B و یکپارچه‌سازی به‌تدریج و پشت Feature Flag اضافه شوند.

## ۲. اهداف کسب‌وکار

| هدف | معیار موفقیت |
| --- | --- |
| کوتاه‌سازی امن لینک‌ها | ایجاد لینک از پنل/API و Redirect صحیح در L1 |
| حاکمیت سازمانی | Permission، Audit، Tenant Isolation و Quota قابل اثبات |
| پایداری سرویس | عدم وابستگی Redirect عادی به SQL/Control Plane؛ Fail Closed در نبود Snapshot معتبر |
| تحلیل قابل اعتماد | گزارش‌های بازدید per-link/per-tenant با حریم خصوصی و Dedup |
| بهره‌وری بازاریابی و آموزش | QR، کمپین، UTM و A/B در L2-L4 |
| یکپارچگی با اکوسیستم شرکت | API/SDK، رویداد و Webhook برای RASA، JAM، LMS، TMS، RAAVI و CDN |

## ۳. ذی‌نفعان و نقش‌ها

| نقش | نیاز اصلی |
| --- | --- |
| مدیر سامانه (Admin) | مدیریت کامل، انتشار، سیاست امنیتی، Audit |
| مدیر لینک (Link Administrator/Manager) | مدیریت دامنه، لینک، دسته، قوانین، کمپین |
| سازنده لینک (Link Creator) | ایجاد/ویرایش لینک‌های مجاز خودش/سازمانش |
| تحلیل‌گر (Link Analyst) | مشاهده و خروجی گزارش‌ها |
| بیننده (Link Viewer) | مشاهده بدون تغییر |
| اپراتور Tenant | مدیریت لینک و دامنه‌های Tenant خودش |
| مصرف‌کننده API | ایجاد/خواندن لینک از سامانه‌های دیگر با Scope محدود |
| بازدیدکننده عمومی | باز شدن لینک کوتاه و Redirect امن |

## ۴. دامنه محصول (In Scope)

### L1 — URL Shortener MVP
- مدیریت دامنه‌های کوتاه با تأیید مالکیت (DNS TXT یا تأیید مدیر)، دامنه پیش‌فرض، اختصاص به Tenant، فعال/غیرفعال، وضعیت DNS/سلامت، متادیتای HTTPS/گواهی و جلوگیری از حذف دامنه دارای لینک فعال.
- مدیریت لینک: ایجاد با Slug خودکار یا Custom، ویرایش مقصد/عنوان/توضیح، فعال/غیرفعال، Soft Delete و Restore، Duplicate، اعتبار زمانی، فیلتر/جست‌وجو/مرتب‌سازی/Pagination، عملیات گروهی فعال/غیرفعال، دسته و تگ.
- Resolver در Data Plane: تشخیص دامنه، استخراج Slug، بررسی وضعیت/اعتبار/سیاست، انتخاب مقصد، Redirect با 302 پیش‌فرض و پشتیبانی 301/303/307/308، فقط GET/HEAD، پاسخ‌های 404/410/429/503/405 با صفحات برند FA/EN.
- سیاست Query String: پیش‌فرض عدم انتقال Query ورودی؛ گزینه‌های Allowed List، حذف، پارامتر ثابت، UTM و Priority مشخص.
- پنل مدیریت: داشبورد، لیست، ایجاد (ساده/پیشرفته)، ویرایش، جزئیات، دامنه‌ها، دسته‌بندی‌ها، تنظیمات.
- REST API با احراز هویت، Permission، Tenant Isolation، Validation، Problem Details، OpenAPI، Pagination/Filter/Sort، Idempotency، Concurrency، Audit، Rate Limit و Correlation ID.
- گزارش پایه بازدید (کلیک، خطا، روند روزانه) با پردازش غیرهمزمان.

### L2 — Advanced Link Management
- QR Code (PNG/SVG، اندازه، رنگ، Margin، ECC، لوگو، شفاف، Template، Bulk ZIP، تست اسکن واقعی).
- لینک‌های کنترل‌شده: رمزدار، یک‌بارمصرف، سقف مصرف، زمان‌بندی، انقضا، محدوده زمانی، IP Allow/Deny، کشور (GeoIP اختیاری)، دستگاه/مرورگر.
- Analytics کامل: کلیک، بازدیدکننده تقریبی، موفق/ناموفق/منقضی/غیرفعال/Slug نامعتبر، بعد زمان/دامنه/Tenant/دسته/کشور/مرورگر/OS/دستگاه/Referrer/UTM/Bot، P95/P99، Dedup، Retention، حریم خصوصی.
- داشبورد و گزارش با فیلتر، CSV/Excel، مقایسه بازه‌ها.
- Bulk/Import/Export با Preview، Validation، Progress، سیاست Duplicate و محافظت Formula Injection.
- Cache/Performance با Redis/حافظه، Invalidation، Negative Cache، Stampede Protection و متریک Hit/Miss.

### L3 — Smart Link Routing
- چند مقصد با Primary/Secondary/Fallback، وزن، اولویت، زمان‌بندی و وضعیت سلامت.
- قوانین Declarative با AND/OR/NOT/Group، اولویت قطعی، Simulator/Preview و بدون اجرای کد دلخواه.
- الگوریتم‌ها: Priority، Weighted Random، Weighted Round Robin، Stable/Consistent Hash، Percentage Split، Time-based، Manual، Health-based.
- A/B Experiment با Variant، تخصیص پایدار، Start/End، Rollback و Conversion Event مستقل از کلیک.
- Health Check امن با کنترل SSRF/DNS Rebinding، Active/Passive، Failover و بازیابی کنترل‌شده.

### L4 — Enterprise Link Platform
- سیاست‌ها و Quota سازمانی per Tenant (لینک، نرخ ساخت، API، Analytics، Default Domain/Expiry، وضعیت سرویس).
- Event-Driven Integration با Envelope استاندارد و Outbox/Inbox.
- Webhook با Secret، HMAC Signature، Timestamp/Replay Protection، Retry/Backoff، DLQ و Delivery History.
- Campaign و UTM Generator و گزارش کمپین.
- API Consumer با Scope، API Key/OAuth، Rotation، Expiry، Quota، IP Restriction، Revoke و Audit.
- یکپارچه‌سازی با RASA/JAM/LMS/TMS/RAAVI/CDN از طریق API/SDK/Webhook؛ حداقل یک اتصال واقعی آزموده‌شده.

## ۵. خارج از دامنه (Out of Scope)

- ساخت CRM یا Marketing Automation کامل.
- جانشینی سامانه احراز هویت سازمانی یا پیاده‌سازی مجدد RBAC/Audit/Tenant Management موجود.
- میزبانی DNS یا صدور خودکار گواهی (ACME) در L1-L4؛ این کار با ابزارهای موجود IIS/عملیات انجام می‌شود و TARA متادیتا و سلامت را نمایش می‌دهد.
- اجازه اجرای C#/JavaScript/Expression دلخواه در Rule Engine.
- تحلیل قطعی هویت کاربر یا Bot Detection قطعی؛ GeoIP/Device/Bot تقریبی هستند.
- Proxy کردن مقصد لینک از طریق YARP؛ لینک کوتاه با Redirect پاسخ می‌دهد نه Forward.
- سرویس خارجی تشخیص URL مخرب بدون تصویب حریم خصوصی/هزینه/مجوز.

## ۶. شاخص‌های موفقیت پیشنهادی

| شاخص | هدف مقدماتی |
| --- | --- |
| صحت Redirect | ۱۰۰٪ در تست‌های پذیرش L1 |
| تداخل با مسیرهای موجود TARA | صفر مورد در Regression Suite |
| سربار Resolver | مطابق NFR-02 سند مرجع (P95 ≤ 5ms، P99 ≤ 10ms در پروفایل آزمون) |
| نقض Tenant Isolation | صفر مورد در تست‌های منفی |
| دقت شمارش مصرف | صفر نقض در تست همزمانی L2 |
| در دسترس بودن Redirect در قطع SQL/Control Plane | ۱۰۰٪ با LKG معتبر |
| پوشش تست Acceptance | همه معیارهای L1-L4 دارای تست خودکار یا مستند اثبات |

## ۷. فرضیات کلیدی

- SQL Server 2022 و دسترسی Migration با حساب Deployment مجاز فراهم است.
- دامنه‌های کوتاه با Binding و گواهی معتبر روی لایه ورودی (IIS/VIP) به Proxy می‌رسند.
- در Production Feature Flag ماژول پیش‌فرض خاموش است و پس از پذیرش فعال می‌شود.
- Redis/RabbitMQ در محیط‌هایی که L2 کامل فعال می‌شود موجود و قابل پیکربندی با TLS هستند.
- حداقل یک سامانه از اکوسیستم شرکت (ترجیحاً RASA) برای آزمون E2E در L4 در دسترس خواهد بود؛ در غیر این صورت L4 برای آن Integration فقط Mock/Contract را Completed اعلام می‌کند و اتصال واقعی را Pending می‌گذارد.

## ۸. محدودیت‌ها و وابستگی‌ها

- **وابستگی به تأییدها:** استثنای Redis در Hot Path (`D-01`)، بسته‌های QR/Excel (`D-04`)، رفع Baseline OpenAPI (`D-08`).
- **وابستگی زیرساختی:** دسترسی DNS برای TXT Record، دسترسی IIS/گواهی برای HTTPS، Redis/RabbitMQ برای L2.
- **وابستگی معماری:** انتشار Snapshot و Rollback موجود باید توسعه یابد ولی رفتار YARP/Clusters تغییر نکند.

## ۹. مدل انتشار و Feature Flag

- `Tara:Link:Enabled` (Management API و Console) و `Tara:Link:ResolverEnabled` (Proxy) پیش‌فرض `false` در Production.
- فعال‌سازی مرحله‌ای: Staging/پایلوت → پذیرش L1 → L2 → L3 → L4.
- هر قابلیت L2-L4 زیر Flag مستقل یا Policy قابل خاموش‌سازی است (حداقل: `Tara:Link:Analytics:Enabled`, `Tara:Link:Qr:Enabled`, `Tara:Link:Routing:Enabled`, `Tara:Link:Webhooks:Enabled`).
- در حالت خاموش، APIهای ماژول 404 (یا 503 با پیام Feature Disabled طبق تصمیم نهایی) و منوی Console مخفی می‌شود؛ هیچ رفتاری از TARA موجود تغییر نمی‌کند.

## ۱۰. استراتژی مستندسازی

مستندات حاضر «طراحی‌شده» هستند. پس از هر فاز، بخش‌های «پیاده‌سازی‌شده» با شواهد تست و فایل‌های تغییریافته به‌روزرسانی می‌شوند و «برنامه‌ریزی‌شده» بودن موارد باقی‌مانده حفظ می‌شود.

## L4 Addendum (2026-12-28) - Enterprise Integration & Automation

Local L4 scope delivered: enterprise policies/quotas, application & link ownership, API consumers (scoped keys, rotation/revocation/IP/expiry/usage), event catalog on existing outbox, signed webhooks (retry/DLQ/replay/SSRF controls), RASA notification adapter + clearly labelled test double, campaigns/UTM, goal conversion tracking, scheduled reports (CSV/XLSX), lifecycle automation, enterprise dashboard, developer docs and .NET/TypeScript SDKs. All new capabilities are behind default-off feature flags and do not add SQL/Redis/RabbitMQ/external calls to the redirect hot path. Real RASA/RabbitMQ/webhook external delivery, staging validation, DR and independent security sign-off remain Pending; Production readiness is not claimed. See `PHASE_L4_REPORT.md`, `ENTERPRISE_INTEGRATION_DESIGN.md` and `TARA_LINK_FINAL_DEVELOPMENT_REPORT.md`.

## RC Hardening Addendum (2026-12-28) - Release Candidate

Final Development Review/Hardening/RC on branch `feature/tara-link-release-candidate` (worktree `C:\Projects\Tara-link-rc`, base `12e4981`) delivered no new product scope; it hardened L1-L4. Changes: SQL Server transactional app-lock hard quotas, atomic worker row claims + concurrency-token fencing + `WorkerLeases` table/lease renewal, webhook secret key-id ring rotation, shared SSRF policy for RASA HTTP adapter, tenant-filtering fixes (inactive links/dashboard/usage/automation), filtered unique delivery index, API key prefix entropy, E2E L3 isolation fix, SDK enable/disable + real-marketing API validation, additive migration `20261228112531_RC_DistributedCoordination`, RC package and consolidated docs. Actual local verification: Unit 217/217, Proxy 33+1skip, PoC 3+2skip, combined Browser E2E 10/10, HA lab 15/15, two-process SQL lab 9/9, vulnerability scan clean. Staging Validated: No; Production Ready: No; real RASA/RabbitMQ/Redis/external webhooks/TLS/DR/load/soak/independent security remain Pending (`LINK-OPS-001..011` + L4 ops). See `FINAL_DEVELOPMENT_ACCEPTANCE.md`, `RELEASE_READINESS_REPORT.md`, `KNOWN_LIMITATIONS.md`.