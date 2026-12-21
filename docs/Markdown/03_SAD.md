# سند معماری نرم‌افزار (SAD)

> TARA | نسخه 0.1 | پیشنهادی برای تصویب | 2026-12-21

## تصمیم معماری
Data Plane مستقل و سبک است؛ ASP.NET Core 10، Kestrel و YARP. Control Plane یک Modular Monolith با Management API، EF Core 10، SQL Server 2022 و Vue.js است. Redis/RabbitMQ اختیاری از P3 و خارج از hot path. مسیر مدیریتی فقط از شبکه مدیریت، mTLS یا هویت سرویس محدود؛ Data Plane بدون EF Core و بدون فراخوانی LLM.
## نمای منطقی
![معماری تارا](../Contracts/architecture.png)

راهنمای فارسی عملیاتی (ساختار اجزا، ارتباطات، پیامد خرابی هر جزء):
`src/TARA.Console/public/guide/tara-architecture.html` و بخش «ساختار تارا» در `tara-technical-guide.html`.
## کامپوننت و مسئولیت
| کامپوننت | مالکیت | فاز |
| --- | --- | --- |
| TARA.Proxy.Host | Kestrel، YARP و pipeline | 1 |
| TARA.Routing / Balancing | تطبیق route و انتخاب مقصد؛ custom policy محدود | 1 |
| TARA.Health | probe و passive state، hysteresis | 1 |
| TARA.Runtime.Configuration | immutable snapshot و IProxyConfigProvider | 1 |
| TARA.Management.API | API، publish، RBAC و node API | 1 |
| TARA.Application / Domain | use cases و invariants | 1 |
| TARA.Persistence | EF Core، SQL و audit | 1 |
| TARA.Console | Vue 3، RTL/LTR و dashboard | 1 |
| TARA.Telemetry | OTel و metrics با cardinality محدود | 1 |
| TARA.Installer | نصب و ارتقای Windows Service | 1 |
| TARA.Cluster / CLI | heartbeat و reconcile، HA | 2 |
| TARA.Integration / Agent / Events | RASA، MIRA، Redis، RabbitMQ و discovery | 3 |
| TARA.TrafficControl | quota و concurrency | 3 |
| TARA.Deployment / Analytics / Cache | rollout و reporting و cache | 4 |
| TARA.Intelligence | EWMA، anomaly، پیشنهاد و MCP | 5 |
## جریان درخواست
Client → VIP/L4 اختیاری P2 → TARA Proxy → route match → کنترل امنیت و محدودیت → affinity → فیلتر سلامت و drain → load balance → transform و forward → Backend IIS → پاسخ. Telemetry غیرمسدودکننده، بدون ثبت payload. WebSocket و فایل بزرگ streaming. سیاست HealthAndUnknown یا fallback پیش‌فرض را بدون تست استفاده نکنید؛ strict availability custom باید همه unhealthy و Unknown اولیه را حذف کند.
## جریان انتشار تنظیمات
Admin draft را تغییر می‌دهد؛ API با optimistic concurrency و validation قواعد Route/Cluster/SSRF، snapshot immutable و audit را در transaction ذخیره می‌کند. Node با polling 5s همراه jitter (قابل تنظیم) و ETag/If-None-Match نسخه را می‌گیرد؛ اعتبار نسخه، checksum و schema compatibility را بررسی می‌کند. فایل موقت را به‌صورت atomic جایگزین و IChangeToken را signal می‌کند. اگر apply شکست خورد نسخه قبلی در حافظه و disk حفظ شود؛ ACK Failed شامل code غیرحساس. نسخه جدید در Nodeها eventually consistent است؛ پنل partial apply را نمایش دهد. انتشار چندمرحله‌ای P2، rollback به‌صورت publish نسخه صعودی. نبود snapshot معتبر در startup: readiness 503 و عدم دریافت ترافیک؛ قطع DB یا پنل پس از startup: LKG.
## ارتباط سرویس‌ها و ماتریس شبکه
| مبدأ → مقصد | TCP / protocol | هدف و فاز |
| --- | --- | --- |
| Internet → VIP/TARA | 443 HTTPS | ورود؛ P1/P2 |
| TARA → LMS/TMS/APP API | 80 یا 443 HTTP(S) | ترافیک و readiness؛ P1 |
| Application API → CDN | 80 یا 443 | فقط دسترسی داخلی؛ P1 |
| Admin → Console/API | 443 HTTPS | مدیریت؛ P1 |
| Node → Management API | 443 HTTPS / mTLS | config/heartbeat؛ P1/P2 |
| Management API → SQL | 1433 | تنظیمات و Audit؛ P1 |
| PRTG → TARA | 443 HTTPS | health داخلی؛ P1 |
| TARA → OTel collector | 4317/4318 | اختیاری telemetry؛ P1 |
| Control Plane → RabbitMQ | 5672 فعلی / 5671 TLS | events؛ P3 |
| Rate limiter → Redis | 6379 فعلی / TLS Listener | counter؛ P3 |
| Integration → RASA | 80 یا 443 REST | اعلان asynchronous؛ P3 |
| Integration → MIRA | 443 HTTPS | عملیات مجاز؛ P3 |
| GitHub Actions → API | 443 HTTPS | CI/CD؛ P4 |
| AI/MCP → API | 443 HTTPS | محدود و audit؛ P5 |
RASA: Destination.Unhealthy/Recovered، Cluster.Degraded/Unavailable، Node.Offline، افزایش latency/5xx، انقضای گواهی و تغییر version. Outbox در transaction مدیریتی، retry با backoff، idempotency key = eventId و dedup/cooldown؛ خرابی پیام‌رسان نباید request را بلوکه کند.
MIRA: فقط action مصوب و allowlist؛ human approval، محدودیت تعداد و timeout، دریافت نتیجه، re-probe؛ هیچ SQL/PowerShell دلخواه. VITA و ARAS تا توافق مستند integration ندارند. CDN local FS باید replication/shared storage یا content routing داشته باشد؛ دسترسی مستقیم public ممنوع.
## امنیت و مدل تهدید
مرزهای اعتماد: public edge، backend private، admin network، SQL و integrations. TLS معتبر و mTLS (Node)، RBAC و policy per route، CSRF برای cookie-based console، validation URL و DNS/IP allowlist، header sanitation، secret store/Windows certificate store، encryption at rest و access audit؛ عدم log token/cookie/body. محدودیت header/body، concurrency، timeout؛ DDoS حجمی در upstream و WAF خارجی در P4. Rotation گواهی بدون افشای private key.
## استقرار، resiliency و عملیات
P1: Windows Service تحت حساب اختصاصی کم‌اختیار؛ مدیریت پشت IIS جدا؛ Backendها IIS10. P2: دو یا بیشتر Node مستقل با VIP/L4 دارای افزونگی؛ آزمون N-1 و session affinity/keys. Graceful shutdown: توقف readiness و درخواست جدید، انتظار drain deadline، قطع محدود اتصال‌های بلند و reconnect. یک Node به تنهایی HA نیست. SQL backup و restore آزمایش شود؛ کنترل fail-open/closed در capability Redis صریح (پیش‌فرض fail-closed برای security quota).
## تصمیم‌های معماری (ADR)
ADR-01 YARP به جای ساخت proxy از صفر؛ 02 Control/Data separation؛ 03 SQL تنها Control Plane؛ 04 LKG و immutable snapshot؛ 05 strict fail-closed health؛ 06 Windows Service و VIP خارجی؛ 07 async integrations؛ 08 عدم retry خودکار POST؛ 09 telemetry aggregated؛ 10 AI فقط Control Plane. تغییر هر تصمیم نیازمند ADR جدید و تست رگرسیون.
## منابع
https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/yarp/config-providers?view=aspnetcore-10.0
https://learn.microsoft.com/en-us/dotnet/api/yarp.reverseproxy.health.healthcheckconstants.availabledestinations?view=yarp-2.2
https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/yarp/middleware?view=aspnetcore-10.0