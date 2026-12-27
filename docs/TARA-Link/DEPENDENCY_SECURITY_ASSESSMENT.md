# ارزیابی امنیتی وابستگی‌ها (Dependency Security Assessment) — TARA Link L1

> تاریخ بررسی: 2026-12-27  
> ابزار: `dotnet list TARA.slnx package --vulnerable --include-transitive` و بررسی Advisoryهای GitHub  
> وضعیت: **ارزیابی انجام شد؛ هیچ نسخه‌ای بدون تأیید ارتقا داده نشد.** (طبق دستور، تغییر نسخه‌های اصلی Framework/بسته‌ها نیازمند تأیید است.)

## خلاصه مدیریتی

| بسته | نسخه فعلی | نوع وابستگی | شدت | Advisory | نسخه اصلاحی پیشنهادی | اقدام L1 |
| --- | --- | --- | --- | --- | --- | --- |
| System.Security.Cryptography.Pkcs | 9.0.4 | Transitive (از `Microsoft.Data.SqlClient` 6.1.1 ← `Microsoft.EntityFrameworkCore.SqlServer` 10.0.0) | High (CVSS 7.5) و Moderate (CVSS 5.9) | GHSA-846f-f764-76mx / CVE-2026-84008 و GHSA-2fmv-rv2c-59x7 / CVE-2026-70162 | 9.0.21 (خط 9) یا 10.0.13 (خط 10) | ثبت ارزیابی؛ درخواست تأیید ارتقای مستقیم/Pin یا ارتقای SqlClient در بسته مستقل |
| OpenTelemetry.Api | 1.11.2 | Transitive (از مجموعه OpenTelemetry 1.11.x در `TARA.Telemetry`) | Moderate (CVSS 5.3) | GHSA-g94r-2vxg-569j / CVE-2026-40894 | 1.15.3 | ثبت ارزیابی؛ درخواست تأیید ارتقای هماهنگ مجموعه OpenTelemetry |
| OpenTelemetry.Exporter.OpenTelemetryProtocol | 1.11.2 | Direct (`TARA.Telemetry.csproj`) | Moderate (CVSS 6.5) | GHSA-4625-4j76-fww9 / CVE-2026-42191 | 1.15.3 | ثبت ارزیابی؛ درخواست تأیید ارتقای هماهنگ مجموعه OpenTelemetry |
| Microsoft.AspNetCore.WebUtilities | 2.3.0 | Transitive در پروژه تست (`TARA.UnitTests`) | Moderate | GHSA-6527-9fp8-r4x6 | طبق Advisory (نسخه بالاتر خط 2.x/سازگار) | یافته اضافی؛ ارزیابی جداگانه پیشنهاد می‌شود |

## ۱. System.Security.Cryptography.Pkcs 9.0.4

### زنجیره وابستگی
`TARA.Persistence` / `TARA.Management.API` / `TARA.UnitTests` → `Microsoft.EntityFrameworkCore.SqlServer 10.0.0` → `Microsoft.Data.SqlClient 6.1.1` → `System.Security.Cryptography.Pkcs 9.0.4` (و `System.Security.Cryptography.ProtectedData 9.0.4`). این بسته در `Directory.Packages.props` به‌صورت مستقیم اعلام نشده و از طریق SqlClient می‌آید.

### Advisoryها
1. **GHSA-846f-f764-76mx / CVE-2026-84008 — High (CVSS 7.5)**  
   - شرح: `SignedCms.CheckSignature` می‌تواند داده X.509 تحت کنترل مهاجم را مکرراً Parse کند و منجر به مصرف CPU درجه دوم (Quadratic) و DoS بدون احراز هویت شود.  
   - نسخه‌های آسیب‌پذیر: `>= 9.0.0, <= 9.0.20` (و 8.0.0–8.0.1، 10.0.0–10.0.12، 11 preview/rc).  
   - نسخه اصلاحی: `9.0.21` یا `10.0.13`.
2. **GHSA-2fmv-rv2c-59x7 / CVE-2026-70162 — Moderate (CVSS 5.9)**  
   - شرح: روی Windows، `EnvelopedCms.Decode` می‌تواند با پردازش CMS/PKCS#7 مهاجم کار درجه دوم انجام دهد و منجر به CPU exhaustion پیش از احراز هویت شود.  
   - نسخه‌های آسیب‌پذیر و اصلاحی همانند بالا (`9.0.21` / `10.0.13`).

### تأثیر واقعی بر TARA
- TARA در کد خود از `SignedCms`/`EnvelopedCms` یا APIهای CMS استفاده نمی‌کند؛ جست‌وجوی کد هیچ مصرف مستقیم این کلاس‌ها را نشان نمی‌دهد.
- با این حال، بسته در Runtime بارگذاری می‌شود و در سناریوهای Always Encrypted/SqlClient یا پردازش CMS از طریق SqlClient می‌تواند در دسترس باشد؛ همچنین بسته در خروجی Publish قرار می‌گیرد و اسکن CI آن را گزارش می‌کند.
- در L1 این بسته برای قابلیت‌های TARA Link استفاده نمی‌شود و ریسک عملی فعلی محدود به مسیرهای SqlClient است، اما به‌دلیل شدت High باید در بسته ارتقای مستقل برطرف شود.

### اصلاح پیشنهادی
- افزودن PackageReference مستقیم `System.Security.Cryptography.Pkcs` با نسخه `9.0.21` (Override کنترل‌شده Transitive، بدون تغییر Major) و به‌روزرسانی Lock Fileها؛ **یا** ارتقای `Microsoft.Data.SqlClient` در صورت انتشار نسخه سازگار با EF Core 10 که `Pkcs` اصلاح‌شده را بیاورد.
- نیازمند تأیید جداگانه (تغییر وابستگی و Lock File). تا زمان تأیید، این ارزیابی ثبت شده و در ریسک‌های Known Issues باقی می‌ماند.

## ۲. OpenTelemetry.Api 1.11.2 و OpenTelemetry.Exporter.OpenTelemetryProtocol 1.11.2

### زنجیره وابستگی
- `OpenTelemetry.Exporter.OpenTelemetryProtocol 1.11.2` و `OpenTelemetry.Extensions.Hosting 1.11.2`، `OpenTelemetry.Instrumentation.AspNetCore 1.11.1`، `Http 1.11.1`، `Runtime 1.11.0` و `Prometheus.AspNetCore 1.11.2-beta.1` به‌صورت مستقیم در `TARA.Telemetry.csproj` ارجاع داده شده‌اند.
- `OpenTelemetry.Api 1.11.2` و `OpenTelemetry 1.11.2` به‌صورت Transitive از همین مجموعه می‌آیند.

### Advisoryها
1. **GHSA-g94r-2vxg-569j / CVE-2026-40894 — Moderate (CVSS 5.3)**  
   - شرح: پردازش Headerهای Propagation (Baggage/B3/Jaeger) در `OpenTelemetry.Api` می‌تواند حافظه زیادی برای ورودی‌های بزرگ/مخرب تخصیص دهد (DoS).  
   - نسخه‌های آسیب‌پذیر: `OpenTelemetry.Api >= 0.5.0-beta.2, < 1.15.3`.  
   - نسخه اصلاحی: `1.15.3`.
2. **GHSA-4625-4j76-fww9 / CVE-2026-42191 — Moderate (CVSS 6.5)**  
   - شرح: در `OpenTelemetry.Exporter.OpenTelemetryProtocol` اگر `OTEL_DOTNET_EXPERIMENTAL_OTLP_RETRY=disk` فعال باشد و مسیر پوشه Retry تنظیم نشده باشد، از `Path.GetTempPath()` استفاده می‌شود و امکان Blob Injection/افشا/DoS محلی وجود دارد.  
   - نسخه‌های آسیب‌پذیر: `>= 1.8.0, <= 1.15.2`.  
   - نسخه اصلاحی: `1.15.3`.

### تأثیر واقعی بر TARA
- **OpenTelemetry.Api:** در TARA `AddTaraTelemetry` برای ASP.NET Core و HttpClient Instrumentation فعال است. Propagatorهای پیش‌فرض OpenTelemetry شامل W3C TraceContext و Baggage هستند؛ بنابراین Headerهای Propagation ورودی می‌توانند توسط `OpenTelemetry.Api` پردازش شوند. با این حال TARA در Proxy محدودیت اندازه Header کل (پیش‌فرض ۳۲KB در `TARA.Proxy.Host` production config و محدودیت Kestrel/IIS) دارد و این آسیب‌پذیری نیازمند Headerهای بسیار بزرگ/مخرب است؛ ریسک واقعی Moderate و قابل کاهش با محدودیت Header موجود است، اما باید Patch شود.
- **OTLP Exporter:** TARA در کد `AddOtlpExporter` را فقط وقتی `EnableOtlpExporter` در Config true باشد فعال می‌کند و هیچ‌جا `OTEL_DOTNET_EXPERIMENTAL_OTLP_RETRY=disk` را تنظیم نمی‌کند. بنابراین شرط بهره‌برداری (Disk Retry) در پیکربندی فعلی TARA فعال نیست و ریسک عملی پایین است؛ اما اگر در آینده Disk Retry با متغیر محیطی فعال شود، آسیب‌پذیر خواهد بود.

### اصلاح پیشنهادی
- ارتقای هماهنگ مجموعه OpenTelemetry به `1.15.3` (شامل `OpenTelemetry.Extensions.Hosting`, `Instrumentation.AspNetCore`, `Instrumentation.Http`, `Instrumentation.Runtime`, `Exporter.OpenTelemetryProtocol` و در صورت سازگاری `Prometheus.AspNetCore`). این یک تغییر چندبسته‌ای است و طبق دستور نیازمند تأیید جداگانه و تست Regression کامل OTel/Metrics/Tracing است.
- تا زمان تأیید: عدم تنظیم `OTEL_DOTNET_EXPERIMENTAL_OTLP_RETRY=disk` در استقرار و حفظ محدودیت Headerهای ورودی؛ مستند در Runbook.

## ۳. یافته اضافی: Microsoft.AspNetCore.WebUtilities 2.3.0 (پروژه تست)

- Advisory: `GHSA-6527-9fp8-r4x6` — Moderate؛ فقط در گراف وابستگی `TARA.UnitTests` دیده شد.
- تأثیر: فقط تست‌ها (نه Runtime Production)؛ در بسته به‌روزرسانی وابستگی‌های تست با تأیید بررسی می‌شود.

## ۴. تصمیم و وضعیت

- هیچ PackageReference یا Lock File در این مرحله تغییر داده نشد.
- رفع آسیب‌پذیری‌ها به بسته مستقل «Dependency Remediation» با تأیید مالک نیاز دارد؛ پیشنهاد می‌شود قبل از استقرار Production L1 یا بلافاصله پس از آن با تست کامل Regression انجام شود.
- CI فعلی هشدارها را گزارش می‌کند (بدون Fail)؛ طبق سیاست موجود رفتار CI تغییر داده نشد.

## L1.1 Dependency Security Revalidation (2026-12-27)

### Applied upgrades (authorized)

| Package | Previous | Current | Scope |
| --- | --- | --- | --- |
| `System.Security.Cryptography.Pkcs` | 9.0.4 (transitive via `Microsoft.Data.SqlClient` 6.1.1) | **9.0.21** (direct `PackageReference` in `TARA.Persistence.csproj`) | Runtime |
| `OpenTelemetry.Extensions.Hosting` | 1.11.2 | **1.15.3** | Runtime (`TARA.Telemetry`) |
| `OpenTelemetry.Instrumentation.AspNetCore` | 1.11.1 | **1.15.2** | Runtime |
| `OpenTelemetry.Instrumentation.Http` | 1.11.1 | **1.15.1** | Runtime |
| `OpenTelemetry.Instrumentation.Runtime` | 1.11.0 | **1.15.1** | Runtime |
| `OpenTelemetry.Exporter.OpenTelemetryProtocol` | 1.11.2 | **1.15.3** | Runtime |
| `OpenTelemetry.Exporter.Prometheus.AspNetCore` | 1.11.2-beta.1 | **1.15.3-beta.1** | Runtime |

- `Directory.Packages.props`, `TARA.Persistence.csproj`, `TARA.Telemetry.csproj` (versions centralized) and affected `packages.lock.json` files updated.
- `dotnet restore TARA.slnx --force-evaluate` succeeded.
- Full build/tests passed after upgrade (final: Unit 160/160, Proxy 8 pass + 1 skip, Poc 3 pass + 2 skip; concern earlier in L1 report about missing Pkcs/OpenTelemetry packages resolved).

### Vulnerability scan revalidation (2026-12-27)

Command: `dotnet list TARA.slnx package --vulnerable --include-transitive`

- `TARA.Management.API`, `TARA.Persistence`, `TARA.Proxy.Host`, `TARA.LinkResolver`, `TARA.Telemetry`, `TARA.Common`, `TARA.Contracts`, all other runtime projects and proxy/poc integration test projects: **no vulnerable packages reported**.
- No `System.Security.Cryptography.Pkcs` advisory warning remains (9.0.21 remediation applied).
- No OpenTelemetry advisory warning remains (1.15.x remediation applied).
- `TARA.UnitTests` still reports:
  - `Microsoft.AspNetCore.WebUtilities` **2.3.0** — Moderate — `GHSA-6527-9fp8-r4x6` (test-only transitive dependency; NuGet warning `NU1902`).

### Residual finding

`Microsoft.AspNetCore.WebUtilities 2.3.0` remains only in the test project and is not shipped in runtime artifacts. It was outside the originally authorized Pkcs/OpenTelemetry upgrade list. Remediation requires adding/upgrading a package dependency and therefore remains **Pending approval / risk acceptance**; do not silently add a package. Mitigation: test-only scope, keep tests on trusted CI inputs until approved.

### L1.1 conclusion

All previously identified High/Moderate runtime dependency findings in the authorized scope are remediated and verified by scan + regression suite. Residual risk is limited to the documented test-only advisory and requires approval. See `SECURITY_REVALIDATION_REPORT.md` and `PHASE_L1_1_REPORT.md`.

## L1.2 Dependency Security Update — `Microsoft.AspNetCore.WebUtilities` Advisory Remediation (2026-12-27)

### Official advisory review

- Advisory: **GHSA-6527-9fp8-r4x6 / CVE-2026-118750** — ASP.NET Core Denial of Service Vulnerability (FileBufferingReadStream allocation on unauthenticated multipart-form requests can exhaust memory; CWE-770).
- GitHub Advisory severity: Reviewed **Moderate** (CVSS 3.1 base 7.5 per advisory text; NVD may rate differently).
- Affected package range: `Microsoft.AspNetCore.WebUtilities >= 2.3.0, <= 2.3.13`.
- Patched versions: **2.3.14** (verified available: 2.3.14 and 2.3.15 published on NuGet for WebUtilities and Microsoft.AspNetCore.Http 2.3.x line).
- Advisory guidance also notes applications referencing `Microsoft.AspNetCore.Http` 2.3.x must resolve WebUtilities 2.3.14+.

### Dependency resolution findings

- `Microsoft.AspNetCore.WebUtilities 2.3.0` was **transitive** in `TARA.UnitTests` from a **direct** `Microsoft.AspNetCore.Http 2.3.0` reference in `tests/TARA.UnitTests/TARA.UnitTests.csproj` (central version in `Directory.Packages.props`). No runtime/production project referenced `Microsoft.AspNetCore.Http` 2.3.0 or WebUtilities 2.3.0.
- The test project targets `net10.0` and already uses `Microsoft.AspNetCore.Mvc.Testing`; using the obsolete ASP.NET Core 2.3 standalone packages was unnecessary on .NET 10.

### Applied remediation (test-only, minimal)

- Removed `<PackageReference Include="Microsoft.AspNetCore.Http" />` from `tests/TARA.UnitTests/TARA.UnitTests.csproj`.
- Added `<FrameworkReference Include="Microsoft.AspNetCore.App" />` to the test project so `DefaultHttpContext`, `HeaderDictionary`, etc. resolve from the .NET 10 shared framework.
- Removed the now-unused central `<PackageVersion Include="Microsoft.AspNetCore.Http" Version="2.3.0" />` from `Directory.Packages.props`.
- Refreshed `tests/TARA.UnitTests/packages.lock.json` via `dotnet restore TARA.slnx --force-evaluate`.
- **No runtime project dependency was changed** for this advisory; no new package was added; no warning was suppressed (no `NoWarn`/audit suppression). `TARA.Balancing` still references `Microsoft.AspNetCore.Http.Abstractions 2.3.0` (not affected by this advisory); cleaning that legacy runtime reference is a separate optional modernization item, intentionally not changed to avoid unnecessary runtime dependency churn.
- I3.2.15 exists; removing the obsolete package entirely is lower-risk than pinning a 2.3.x package in a .NET 10 app.

### Verification

- `dotnet restore TARA.slnx --force-evaluate`: success.
- `dotnet list TARA.slnx package --vulnerable --include-transitive`: **all projects (including `TARA.UnitTests`) report no vulnerable packages**; no `NU1902` for WebUtilities 2.3.0 remains.
- `dotnet test TARA.slnx -c Release --no-restore`: Unit 162 passed / 0 failed / 0 skipped; Proxy 21 passed / 1 skipped; PoC 3 passed / 2 skipped (final L1.2 run; see `PHASE_L1_2_REPORT.md`).
- Build/Console build/OpenAPI/E2E/HA regression passed after the change.

### Conclusion

All previously reported dependency advisories in this assessment are now **Remediated / scan clean**. Residual risks are non-dependency staging validation gates (DNS/TLS, 24 h soak, staging fixed-rate capacity, backup/restore drill).
