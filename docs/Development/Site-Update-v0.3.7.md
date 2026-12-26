# به‌روزرسانی سایت TARA — نسخه 0.3.7

**قرارداد API:** `0.3.7` (`TaraMetadata.ApiContractVersion`)  
**نوع پکیج:** `site-update` — **`sandbox\` روی سرور بازنویسی نمی‌شود.**

---

## ۱. این نسخه چه می‌آورد؟

| حوزه | تغییر برای اپراتور |
|------|---------------------|
| **تنظیمات کنسول** | SLA سراسری + **override برای محیط انتخاب‌شده**؛ وب‌هوک SLA اختیاری |
| **خانه** | KPI با SLA **مؤثر** همان محیط؛ چک‌لیست Go-Live؛ وب‌هوک (مرورگر Admin) |
| **پیکربندی** | مقایسه نسخه، Rollback، بنر راهنمای **GitOps** |
| **راهنما** | `tara-user-guide.html` و دانلودهای Markdown (موج ۱–۳ Admin مشتری) |
| **API** | `ConsoleSiteSettings`: `environmentDashboardSla`, `slaAlert` |
| **پایداری** | Publish با DB In-Memory در تست/smoke (بدون تراکنش ناسازگار) |

**Migration SQL جدید برای 0.3.7 لازم نیست** (اگر از 0.3.4+ هستید و P8/P9 قبلاً اعمال شده).  
تنظیمات SLA/console در `sandbox\files\console-settings.json` ذخیره می‌شود.

---

## ۲. پیش‌نیاز روی سرور پایلوت/تولید

- نصب قبلی با `Install-TaraSite.ps1` و `InstallRoot` شناخته‌شده (مثلاً `C:\inetpub\Tara`)
- سرویس‌های `TARA.Management.API` و `TARA.Proxy` (یا فقط API+کنسول اگر پراکسی جدا است)
- Runtime: **Microsoft.AspNetCore.App 10.x** (`dotnet --list-runtimes`)
- PowerShell 5.1+ **Run as administrator**
- IIS برای کنسول (app pool recycle پس از آپدیت UI)

---

## ۳. پشتیبان‌گیری (اجباری)

```powershell
$Root = 'C:\inetpub\Tara'   # مسیر واقعی خودتان
$Backup = "C:\TaraBackup\pre-v0.3.7-$(Get-Date -Format yyyyMMdd-HHmm)"

New-Item -ItemType Directory -Path $Backup -Force
# کل sandbox (appsettings، LKG، files، console-settings)
robocopy "$Root\sandbox" "$Backup\sandbox" /MIR /R:1 /W:2
# اختیاری: manifest نصب فعلی
Copy-Item "$Root\tara.package.manifest.json" "$Backup\" -ErrorAction SilentlyContinue
```

اگر SQL Server جدا دارید: backup دیتابیس `TARA_DB` طبق runbook سازمان.

---

## ۴. انتقال پکیج به سرور

از ماشین بیلد فایل ZIP را کپی کنید، مثلاً:

`TARA-Site-Update-v0.3.7-<timestamp>.zip`

روی سرور (مثلاً `C:\TaraSetup`):

```powershell
$Zip = 'C:\TaraSetup\TARA-Site-Update-v0.3.7-20261224-164333.zip'   # نام واقعی
Expand-Archive -Path $Zip -DestinationPath C:\TaraSetup -Force
$Pkg = Get-ChildItem C:\TaraSetup -Directory | Where-Object { $_.Name -like 'TARA-Site-Update-v0.3.7-*' } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
cd $Pkg.FullName
dir Update-TaraSite.ps1, tara.package.manifest.json, Apply-OrderedUpdate.ps1
```

---

## ۵. اعمال به‌روزرسانی (پیشنهادی — ترتیبی)

```powershell
.\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara
```

این اسکریپت:

1. **مرحله ۱:** Management API + `docs\` (کنسول هنوز قدیمی)
2. **مرحله ۲:** فایل‌های استاتیک کنسول + **recycle** app pool IIS

`sandbox\` لمس نمی‌شود.

---

## ۶. تأیید پس از آپدیت

### سرویس و health

```powershell
$Root = 'C:\inetpub\Tara'
Get-Service TARA.Management.API, TARA.Proxy -ErrorAction SilentlyContinue
curl.exe -s -o NUL -w "API live: %{http_code}`n" http://127.0.0.1:5116/health/live
curl.exe -s -o NUL -w "Proxy live: %{http_code}`n" http://127.0.0.1:5080/health/live
# در پایلوت dev گاهی پورت پراکسی 5081 است — طبق sandbox شما
```

### قرارداد API

```powershell
curl.exe -s http://127.0.0.1:5116/api/v1/about
# باید apiContractVersion شامل 0.3.7 باشد (مسیر دقیق طبق /about در محصول)
```

### کنسول (مرورگر)

1. **Ctrl+F5** (hard refresh) یا پنجره ناشناس.
2. **Admin** → **تنظیمات**: بخش SLA محیط جاری + وب‌هوک؛ ذخیره.
3. **پیکربندی**: بنر GitOps و دکمه خروجی GitOps (با نسخه فعال).
4. **خانه**: چک‌لیست Go-Live؛ رنگ KPI با محیط Production.
5. **راهنمای کاربری**: زیرعنوان v0.3.7 و بخش‌های مقایسه نسخه / SLA.

### Viewer

ورود Viewer → خانه و تحلیل فقط خواندنی؛ SLA همان آستانهٔ مؤثر Admin.

---

## ۷. soak و gate (ماشین بیلد — اختیاری)

```powershell
cd C:\Projects\Tara
.\scripts\Run-P10VersionsMaintenanceSmoke.ps1
.\scripts\Run-P1PilotGate.ps1 -IncludePilotCore
```

برای امضای کامل پایلوت: `-IncludeFullPilot` پس از اعمال smoke-fixها روی همان commit.

---

## ۸. بازگشت (Rollback)

1. توقف سرویس API (و پراکسی در صورت نیاز).
2. بازگردانی `sandbox` از `$Backup\sandbox`.
3. بازگردانی باینری‌های قبلی از پکیج ZIP نسخه قبل (یا snapshot سرور).
4. راه‌اندازی مجدد سرویس‌ها.

فایل `console-settings.json` در backup را حفظ کنید اگر SLA/وب‌هوک تنظیم کرده‌اید.

---

## ۹. ساخت مجدد پکیج (توسعه)

```powershell
cd C:\Projects\Tara\deployment\Package
.\Build-TaraSiteUpdatePackage.ps1 -Version 0.3.7
```

خروجی: `C:\Projects\Tara\artifacts\TARA-Site-Update-v0.3.7-<stamp>.zip`