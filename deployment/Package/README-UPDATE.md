# TARA — پکیج به‌روزرسانی سایت

پکیج **site-update** باینری‌های publish‌شده، اسکریپت‌ها، کنسول و راهنما را جایگزین می‌کند.

**مقادیر موجود `sandbox\` روی سرور دست‌نخورده می‌مانند** (تنظیمات، SQL، JWT، `sandbox\files\` کاربران)؛ فقط کلیدهای جدیدی که در نسخهٔ جدید اضافه شده‌اند از قالب `config-defaults\sandbox` به فایل‌های `appsettings*.json` اضافه می‌شوند.

## شروع سریع (پیشنهادی)

فایل ZIP را در مسیری مثل `C:\TaraSetup` استخراج کنید، **PowerShell را با Run as administrator باز کنید** و وارد پوشهٔ استخراج‌شده شوید:

```powershell
Expand-Archive -Path .\TARA-Site-Update-v0.3.9.1-*.zip -DestinationPath C:\TaraSetup -Force
cd C:\TaraSetup\TARA-Site-Update-v0.3.9.1-*

# ۱) پیش‌نمایش (هیچ فایلی تغییر نمی‌کند)
.\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara -Preview

# ۲) اجرای واقعی
.\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara
```

`Apply-OrderedUpdate.ps1` به‌طور خودکار سرویس‌های نصب‌شده را تشخیص می‌دهد (Proxy، Management API در صورت وجود، کنسول و docs)، ابتدا پکیج را با `SHA256SUMS.json` بررسی می‌کند، از فایل‌های فعلی در `<InstallRoot>\backup\pre-update-<version>-<timestamp>\` پشتیبان می‌گیرد، سپس:

1. اسکریپت‌های `deployment\WindowsService` را به‌روزرسانی می‌کند.
2. کلیدهای جدید قالب‌های `config-defaults\sandbox` را به‌صورت بازگشتی به `sandbox\TARA.Proxy.Host\appsettings*.json` و `sandbox\TARA.Management.API\appsettings*.json` اضافه می‌کند؛ مقادیر موجود، secretها و آرایه‌ها هرگز بازنویسی نمی‌شوند.
3. سرویس‌های نصب‌شده را با باینری‌های جدید جایگزین و restart می‌کند.
4. فایل‌های استاتیک `TARA.Console` و `docs` را به‌روزرسانی می‌کند و در صورت وجود IIS، App Pool را recycle می‌کند.
5. سلامت `/health/live` سرویس‌های به‌روزرسانی‌شده را بررسی می‌کند.
6. در صورت هر خطا، فایل‌ها، تنظیمات تغییرکرده و سرویس‌ها را به وضعیت قبل برمی‌گرداند (rollback) و پشتیبان را برای بررسی نگه می‌دارد.

## ادغام تنظیمات جدید در به‌روزرسانی

- فایل‌های `appsettings.json` و `appsettings.Production.json` هر دو میزبان در زمان build به پوشهٔ `config-defaults\sandbox` بسته اضافه می‌شوند.
- هنگام به‌روزرسانی، هر کلیدی که در فایل سرور وجود ندارد از قالب اضافه می‌شود؛ کلیدهایی که از قبل وجود دارند (حتی اگر مقدارشان خالی یا متفاوت باشد) دست‌نخورده می‌مانند.
- برای هر فایل تغییریافته نسخهٔ قبلی در `backup\pre-update-<version>-<timestamp>\config` ذخیره می‌شود و در rollback بازگردانده می‌شود.
- فایل‌های تنظیمات نامعتبر (JSON خراب) باعث توقف امن به‌روزرسانی قبل از تغییر سرویس‌ها می‌شوند.
- قالب‌های Production نسخهٔ جدید بخش `Tara:Link` را با مقادیر امن پیش‌فرض (خاموش) شامل می‌شوند؛ اگر روی سرور `Tara:Link:Enabled` یا `ResolverEnabled` را قبلاً تنظیم کرده باشید، مقدار شما حفظ می‌شود.

> سرویس Management API فقط اگر روی سرور نصب باشد به‌روزرسانی می‌شود. اگر `-IncludeManagementApi` بدهید و سرویس نصب نباشد، هشدار داده می‌شود و از آن عبور می‌کند. برای نصب آن از پکیج site-install استفاده کنید.

## پارامترهای مهم

| پارامتر | کاربرد |
| --- | --- |
| `-InstallRoot <path>` | ریشهٔ نصب؛ پیش‌فرض `C:\inetpub\Tara` |
| `-Preview` | نمایش محدودهٔ به‌روزرسانی بدون تغییر فایل/سرویس (نیاز به Administrator ندارد) |
| `-SkipProxy` / `-SkipManagementApi` / `-SkipConsole` / `-SkipDocs` | کنار گذاشتن یک جزء |
| `-IncludeManagementApi` | درخواست صریح به‌روزرسانی API (در صورت نصب بودن) |
| `-IisSiteName <name>` | نام سایت IIS برای recycle (پیش‌فرض `TARA.Console`) |
| `-SkipIisRecycle` | انجام ندادن recycle روی IIS |
| `-RollingProxyUpgrade` | ارتقای تدریجی Proxy (drain → update → ready)؛ آدرس سلامت با `-ProxyHealthBaseUrl` قابل تنظیم است |
| `-NoBackup` | ساخت پشتیبان قبل از آپدیت انجام نشود (rollback خودکار ممکن نیست) |
| `-NoRollbackOnFailure` | در صورت خطا rollback انجام نشود و پشتیبان بماند |
| `-SkipHealthCheck` / `-HealthCheckTimeoutSeconds <sec>` | کنترل بررسی سلامت پس از آپدیت |
| `-SkipPackageChecksum` | رد کردن بررسی SHA-256 (توصیه نمی‌شود) |

مثال‌ها:

```powershell
# فقط کنسول و docs (سرویس‌ها دست نمی‌خورند):
.\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara -SkipProxy -SkipManagementApi

# فقط کنسول از طریق Update-TaraSite:
.\Update-TaraSite.ps1 -InstallRoot C:\inetpub\Tara -ConsoleOnly

# ارتقای تدریجی Proxy:
.\Update-TaraSite.ps1 -InstallRoot C:\inetpub\Tara -RollingProxyUpgrade -SkipConsole

# سایت IIS با نام سفارشی:
.\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara -IisSiteName "MyTaraSite"
```

## مسیر `artifacts` کجاست؟

| محل | معنی |
|-----|------|
| `C:\Projects\Tara\artifacts\` | فقط روی **ماشین بیلد**؛ این پوشه داخل ZIP کپی **نمی‌شود** |
| فایل `TARA-Site-Update-v*.zip` | همین را به سرور منتقل می‌کنید |
| پس از `Expand-Archive` | یک پوشهٔ ریشه مثل `TARA-Site-Update-v0.3.9.1-20261230-120000` (از نسخهٔ **0.3.2+** بیلد) |

**پکیج‌های قدیمی‌تر (قبل از اصلاح ZIP):** ممکن است با استخراج مستقیم فایل‌ها را در ریشهٔ مقصد (مثلاً `C:\TaraSetup`) بریزند، **بدون** زیرپوشهٔ نام‌دار. در آن حالت `cd C:\TaraSetup` کافی است اگر `Update-TaraSite.ps1` آنجا دیده می‌شود.

**نسخهٔ 0.3.4+:** قبل از راه‌اندازی API، migrationهای SQL (**P8**, **P9**) را اجرا کنید — `docs/Site-Update-v0.3.4.md` داخل پکیج.

## پیش‌نیاز

- نصب اولیه با `Install-TaraSite.ps1` انجام شده باشد (`InstallRoot` معمولاً `C:\inetpub\Tara`)
- حداقل یکی از سرویس‌های `TARA.Proxy` یا `TARA.Management.API` ثبت شده باشد؛ روی میزبان فقط‌کنسول (بدون سرویس ویندوز) هم می‌توان کنسول/docs را به‌روزرسانی کرد (مثلاً با `-ConsoleOnly` یا `-SkipProxy -SkipManagementApi`)
- `Microsoft.AspNetCore.App 10.x` (`dotnet --list-runtimes`)
- PowerShell 5.1+ **Run as administrator**
- در صورت استفاده از `-RollingProxyUpgrade`، Proxy باید قبل از شروع ready باشد

## به‌روزرسانی دستی (بدون اسکریپت اصلی)

همهٔ دستورات را در **PowerShell Administrator** اجرا کنید. جایگذاری‌ها:

- `$Pkg` = پوشهٔ استخراج‌شدهٔ پکیج (حاوی `TARA.Management.API\`, `TARA.Console\`, …)
- `$Root` = ریشهٔ نصب روی سرور، معمولاً `C:\inetpub\Tara`

### الف) فقط کنسول (UI، راهنما) — سرویس‌های ویندوز را stop نکنید

```powershell
$Pkg = 'C:\TaraSetup\TARA-Site-Update-v0.3.9.1-20261230-120000'
$Root = 'C:\inetpub\Tara'

robocopy "$Pkg\TARA.Console" "$Root\TARA.Console" /MIR /R:2 /W:3
robocopy "$Pkg\docs" "$Root\docs" /E /R:2 /W:3

Import-Module WebAdministration
Restart-WebAppPool -Name 'TARA.Console-AppPool'
```

مرورگر: **Ctrl+F5**.

### ب) Management API — بعد کنسول (ترتیب پیشنهادی)

**۱. API**

```powershell
$Pkg = 'C:\TaraSetup\TARA-Site-Update-v0.3.9.1-20261230-120000'
$Root = 'C:\inetpub\Tara'

Stop-Service TARA.Management.API -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 3

robocopy "$Pkg\TARA.Management.API" "$Root\TARA.Management.API" /MIR /R:2 /W:3 /XD logs
robocopy "$Pkg\deployment\WindowsService" "$Root\deployment\WindowsService" /E /R:2 /W:3
robocopy "$Pkg\docs" "$Root\docs" /E /R:2 /W:3

if (-not (Test-Path "$Root\sandbox\files")) { New-Item -ItemType Directory -Path "$Root\sandbox\files" -Force }

Start-Service TARA.Management.API
```

بررسی: `curl.exe http://127.0.0.1:5116/health/live`

**۲. کنسول** — همان دستورات بخش «فقط کنسول» بالا.

### ج) پراکسی (فقط اگر release note خواست)

```powershell
Stop-Service TARA.Proxy -Force
robocopy "$Pkg\TARA.Proxy.Host" "$Root\TARA.Proxy.Host" /MIR /R:2 /W:3 /XD logs
Start-Service TARA.Proxy
curl.exe http://127.0.0.1:5080/health/live
```

### د) یک‌جا با اسکریپت رسمی

```powershell
cd $Pkg
.\Update-TaraSite.ps1 -InstallRoot $Root -IncludeManagementApi -UpdateConsole:$false -UpdateDocs
.\Update-TaraSite.ps1 -InstallRoot $Root -ConsoleOnly -RecycleIisAppPool
```

یا به‌روزرسانی کامل (تشخیص خودکار سرویس‌های نصب‌شده) در یک مرحله:

```powershell
.\Apply-OrderedUpdate.ps1 -InstallRoot $Root -Preview
.\Apply-OrderedUpdate.ps1 -InstallRoot $Root
```

## تأیید

```powershell
Test-Path $Root\TARA.Management.API\TARA.Management.API.runtimeconfig.json
Get-Service TARA.Proxy, TARA.Management.API
curl.exe http://127.0.0.1:5080/health/live
curl.exe http://127.0.0.1:5116/health/live
```

## ساخت پکیج (ماشین توسعه)

```powershell
cd C:\Projects\Tara\deployment\Package
.\Build-TaraSiteUpdatePackage.ps1
# نسخهٔ سفارشی:
.\Build-TaraSiteUpdatePackage.ps1 -Version 0.3.9.1
```

خروجی در `C:\Projects\Tara\artifacts\TARA-Site-Update-v<version>-<timestamp>\` و همان نام با پسوند `.zip`.
پیش‌فرض نسخه از `src\Shared\TARA.Common\TaraMetadata.cs` (`ApiContractVersion`) خوانده می‌شود.
فایل ZIP شامل **یک پوشهٔ ریشه** با همان نام است (نه مسیر `artifacts` و نه فایل‌های پراکنده بدون پوشه).
پکیج update فایل‌های `appsettings*.json` را در پوشه‌های باینری کپی نمی‌کند؛ تنظیمات از `sandbox\` روی سرور خوانده می‌شود.

## تفاوت با نصب اولیه

| | نصب (`site-install`) | به‌روزرسانی (`site-update`) |
| --- | --- | --- |
| `sandbox` | seed تمیز / حفظ موجود + ادغام کلیدهای جدید در نصب تعمیری | **مقادیر موجود حفظ؛ فقط کلیدهای جدید اضافه می‌شوند** |
| اسکریپت | `Install-TaraSite.ps1` | `Apply-OrderedUpdate.ps1` / `Update-TaraSite.ps1` |
| سرویس‌ها | create + start | تشخیص خودکار → stop → replace → start → health |
| خطا | پیام راهنما `[TARA-*]` | rollback خودکار از `backup\pre-update-*` |
| مانيفست | `tara.package.manifest.json` + `SHA256SUMS.json` | همان + بررسی یکپارچگی قبل از تغییر |

Install scripts print English guidance tagged `[TARA-*]` on failure.
