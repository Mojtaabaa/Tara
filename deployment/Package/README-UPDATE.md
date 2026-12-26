# TARA — پکیج به‌روزرسانی سایت

پکیج **site-update** باینری‌های publish‌شده، اسکریپت‌ها، کنسول و راهنما را جایگزین می‌کند.

**`sandbox\` روی سرور دست‌نخورده می‌ماند** (تنظیمات، SQL، JWT، `sandbox\files\` کاربران).

## مسیر `artifacts` کجاست؟

| محل | معنی |
|-----|------|
| `C:\Projects\Tara\artifacts\` | فقط روی **ماشین بیلد**؛ این پوشه داخل ZIP کپی **نمی‌شود** |
| فایل `TARA-Site-Update-v*.zip` | همین را به سرور منتقل می‌کنید |
| پس از `Expand-Archive` | یک پوشهٔ ریشه مثل `TARA-Site-Update-v0.3.2-20261224-093344` (از نسخهٔ **0.3.2+** بیلد) |

**پکیج‌های قدیمی‌تر (قبل از اصلاح ZIP):** ممکن است با استخراج مستقیم فایل‌ها را در ریشهٔ مقصد (مثلاً `C:\TaraSetup`) بریزند، **بدون** زیرپوشهٔ نام‌دار. در آن حالت `cd C:\TaraSetup` کافی است اگر `Update-TaraSite.ps1` آنجا دیده می‌شود.

**نسخهٔ 0.3.4+:** قبل از راه‌اندازی API، migrationهای SQL (**P8**, **P9**) را اجرا کنید — `docs/Site-Update-v0.3.4.md` داخل پکیج.

## پیش‌نیاز

- نصب اولیه با `Install-TaraSite.ps1` انجام شده باشد (`InstallRoot` معمولاً `C:\inetpub\Tara`)
- سرویس‌های `TARA.Proxy` و `TARA.Management.API` ثبت شده باشند
- `Microsoft.AspNetCore.App 10.x` (`dotnet --list-runtimes`)
- PowerShell 5.1+ **Run as administrator**

## سریع — اسکریپت ترتیبی (پیشنهادی)

```powershell
Expand-Archive -Path .\TARA-Site-Update-v0.3.2-20261224-093344.zip -DestinationPath C:\TaraSetup -Force
cd C:\TaraSetup\TARA-Site-Update-v0.3.2-20261224-093344

# تأیید محتوا
dir Update-TaraSite.ps1, tara.package.manifest.json

.\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara
```

مرحلهٔ ۱: Management API (+ `docs\`) — مرحلهٔ ۲: فقط کنسول + recycle IIS.

## به‌روزرسانی دستی (بدون اسکریپت ترتیبی)

همهٔ دستورات را در **PowerShell Administrator** اجرا کنید. جایگذاری‌ها:

- `$Pkg` = پوشهٔ استخراج‌شدهٔ پکیج (حاوی `TARA.Management.API\`, `TARA.Console\`, …)
- `$Root` = ریشهٔ نصب روی سرور، معمولاً `C:\inetpub\Tara`

### الف) فقط کنسول (UI، راهنما) — سرویس‌های ویندوز را stop نکنید

```powershell
$Pkg = 'C:\TaraSetup\TARA-Site-Update-v0.3.2-20261224-093344'
$Root = 'C:\inetpub\Tara'

robocopy "$Pkg\TARA.Console" "$Root\TARA.Console" /MIR /R:2 /W:3
robocopy "$Pkg\docs" "$Root\docs" /E /R:2 /W:3

& "$Root\deployment\WindowsService\Restart-TaraConsoleIisAppPool.ps1" -InstallRoot $Root
```

مرورگر: **Ctrl+F5**.

### ب) Management API — بعد کنسول (ترتیب پیشنهادی)

**۱. API**

```powershell
$Pkg = 'C:\TaraSetup\TARA-Site-Update-v0.3.2-20261224-093344'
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

یا به‌روزرسانی کامل (پراکسی + API + کنسول) در یک مرحله:

```powershell
.\Update-TaraSite.ps1 -InstallRoot $Root -IncludeManagementApi -UpdateDocs -RecycleIisAppPool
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
.\Build-TaraSiteUpdatePackage.ps1 -Version 0.3.3
```

خروجی در `C:\Projects\Tara\artifacts\TARA-Site-Update-v<version>-<timestamp>\` و همان نام با پسوند `.zip`.
فایل ZIP شامل **یک پوشهٔ ریشه** با همان نام است (نه مسیر `artifacts` و نه فایل‌های پراکنده بدون پوشه).

## تفاوت با نصب اولیه

| | نصب (`site-install`) | به‌روزرسانی (`site-update`) |
| --- | --- | --- |
| `sandbox` | seed / حفظ موجود | **هرگز بازنویسی نمی‌شود** |
| اسکریپت | `Install-TaraSite.ps1` | `Update-TaraSite.ps1` / `Apply-OrderedUpdate.ps1` |
| سرویس‌ها | create + start | stop → robocopy → start |

Install scripts print English guidance tagged `[TARA-*]` on failure.