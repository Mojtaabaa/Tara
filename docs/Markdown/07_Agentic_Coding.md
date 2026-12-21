# راهنمای Agentic Coding و اجرای پروژه

> TARA | نسخه 0.1 | پیشنهادی برای تصویب | 2026-12-21

## قرارداد کار با Agent
این بسته را در repository با شاخه docs/ قرار دهید؛ Markdownهای 01 تا 07، OpenAPI و Backlog مرجع نسخه 0.1 هستند. AGENTS.md در ریشه repository قرار گیرد. هر mission فقط یک ID یا زیرکار مشخص و dependencyهای completed داشته باشد. Agent نباید دامنه، تکنولوژی، schema یا semantics API را بی‌اجازه تغییر دهد.
## ساختار پیشنهادی
```text
src/DataPlane/TARA.Proxy.Host
src/DataPlane/TARA.Runtime.Configuration
src/DataPlane/TARA.Health
src/DataPlane/TARA.Balancing
src/ControlPlane/TARA.Management.API
src/ControlPlane/TARA.Application
src/ControlPlane/TARA.Domain
src/ControlPlane/TARA.Persistence
src/Shared/TARA.Contracts
src/Observability/TARA.Telemetry
src/Integrations/TARA.Integration.*
src/TARA.Console
tests/{Unit,Integration,EndToEnd,Performance,Security,Chaos}
deployment/{WindowsService,IIS,Docker}
docs/{ADR,PRD,SRS,SAD,Data,API,Test}
```
Control Plane Clean/Modular Architecture؛ Data Plane pipeline کوتاه و allocations محدود. پروژه‌های Integrations فقط از فاز مربوطه اضافه شوند؛ یک repository و دو process اصلی + Console. .NET 10 SDK پین شود و Yarp.ReverseProxy نسخه پایدار سازگار بعد PoC قفل شود؛ NuGet lock و package audit. Nullable enabled، analyzers، async cancellation و structured logging.
## ترتیب Missionها
| فاز | هفته | خروجی | نفرساعت پایه |
| --- | --- | --- | --- |
| P0 | 2 | تحلیل و اثبات امکان‌پذیری | 200 |
| P1 | 6 | هسته MVP | 1212 |
| P2 | 4 | دسترس‌پذیری بالا | 536 |
| P3 | 6 | درگاه API و یکپارچه‌سازی | 712 |
| P4 | 6 | سازمانی و انتشار | 676 |
| P5 | 8 | مسیریابی هوشمند | 524 |
اول P0-01: PoC و ADR با دو backend mock و تست benchmark. سپس P1-01 اسکلت و CI، P1-02 routing، P1-03 cluster، P1-04 balancing، P1-06 health strict، P1-11/12/13 persistence/snapshot، P1-15 API/RBAC، P1-16 Console، P1-17 telemetry، P1-18 installer، P1-20 gate.
## Prompt قابل استفاده در Cursor / Codex / OpenCode
```text
Implement work item [ID] only. Read AGENTS.md, SRS, SAD, relevant
API/data contracts and test cases. Identify prerequisites and unknowns.
Propose a minimal implementation plan and list touched files. If a
decision changes security, public API, schema or architecture, STOP and
request approval before coding. Add tests first for acceptance criteria.
Use .NET 10 and existing YARP extensibility; no new dependencies without
justification. Never query SQL/Redis/RabbitMQ in the proxy hot path.
Run dotnet restore --locked-mode, dotnet build -c Release,
dotnet test -c Release (or repo-approved commands), and UI checks if
applicable. Do not claim tests passed without evidence. Return changed
files, commits, test results, risk, assumptions, and rollback steps.
```
## Definition of Ready / Done
Ready: ID و acceptance مشخص، dependency تکمیل، ADR/security decision و mock/fixture حاضر. Done: build و تست unit/integration مربوطه، بررسی negative/boundary، API/schema همخوانی، logging بدون secrets، code review انسانی، مستندات و traceability به‌روز؛ migration reversible plan و performance regression برای hot path. هیچ دسترسی Production یا secret در prompt، fixture یا log. destructive migration، نشر/نصب واقعی یا restart فقط با تأیید مالک.
## Git و CI/CD
Branch feature/P1-xx-short-name؛ PR کوچک و لینک ID، evidence و rollback؛ Main محافظت‌شده، review فنی و امنیت برای حساس. pipeline restore/build/test، UI lint/test/build، dependency vulnerability/SBOM، secret scan، integration SQL و YARP، artifact signed/checksummed، مرحله pilot دستی و smoke. AI code review کمکی است نه جایگزین review. CI بدون deployment Production به‌صورت پیش‌فرض. نسخه پکیج و runtime ثبت؛ patch امنیتی طبق policy شرکت.
## کار با ابهامات
| شناسه | فرض یا تصمیم باز | مالک تصمیم | مهلت |
| --- | --- | --- | --- |
| A01 | استقرار مستقل Windows Service روی Windows Server 2022؛ IIS برای Backend و Console | Architect / DevOps | P0 |
| A02 | ورودی HA از VIP/L4 موجود مشتری یا Windows NLB پس از PoC؛ انتخاب قطعی نشده | Infrastructure | P2 |
| A03 | سخت‌افزار، نرخ ترافیک، الگوی payload، تعداد tenant و SLA واقعی نامعلوم | Product Owner / QA | P0 |
| A04 | IdP سازمانی، محل گواهی و گردش کلیدها تعیین نشده؛ MVP پنل با ASP.NET Core Identity یا IdP مصوب | Security | P0 |
| A05 | پورت داخلی فعلی 80؛ HTTPS/443 برای شبکه نامطمئن و مدیریت الزامی؛ Redis و RabbitMQ فعلی بدون TLS | Infrastructure | P0 |
| A06 | دامنه نقش VITA و ARAS نامعلوم؛ عدم اتصال تا تصویب قرارداد | Product Owner | P3 |
| A07 | CDN روی Local FS؛ بدون همسانی فایل، Scale-out ممنوع؛ دسترسی فقط از Application API | CDN Owner | P0 |
| A08 | MIRA فقط PowerShell محلی اجرا می‌کند؛ عملیات بر سرور دیگر نیازمند Agent مجاز مستقل | MIRA Owner | P3 |
| A09 | نوع ذخیره Telemetry، نگهداری لاگ، حریم خصوصی و سقف هزینه تعیین نشده | Security / DevOps | P1 |
| A10 | زمان‌بندی ۳۲ هفته هدف برنامه‌ریزی است؛ نفرساعت پایین به بالا، بدون تقویم واقعی و ظرفیت تضمین‌شده | Technical Manager | P0 |
| A11 | Scope MVP آزمایشی تک‌Node است؛ Production حیاتی پس از P2 و تأیید تست N-1 | Product Owner | P0 |
| A12 | مقادیر SLA/SLO و timeout نمونه هستند؛ اندازه‌گیری و کالیبراسیون در PoC | QA / Architect | P0 |
