# TARA — پکیج نصب اولیه سایت

این آرشیو یک **نصب آفلاین** MVP تک‌نود است (Proxy + Management API + فایل‌های استاتیک کنسول + `sandbox`).

**مسیر پیش‌فرض نصب روی سرور:** `C:\inetpub\Tara`

## پیش‌نیاز روی سرور

1. **Windows Server 2022** یا Windows 10/11 (x64)
2. **[ASP.NET Core Runtime 10.0 — Hosting Bundle](https://dotnet.microsoft.com/download/dotnet/10.0)** (برای سرویس‌های Kestrel و IIS)
3. **SQL Server 2022** یا LocalDB (برای Management API)
4. **IIS** با Static Content (برای کنسول، در صورت استفاده از `-ConfigureIis`)
5. PowerShell **5.1+** با اجرا به‌صورت **Administrator**

## نصب

```powershell
Expand-Archive -Path .\TARA-Site-Install-v0.1.0-*.zip -DestinationPath C:\TaraSetup
cd C:\TaraSetup\TARA-Site-Install-v0.1.0-*

# نصب کامل (مسیر پیش‌فرض C:\inetpub\Tara + Proxy + Management API + سایت IIS کنسول):
.\Install-TaraSite.ps1 -IncludeManagementApi -ConfigureIis

# مسیر دیگر:
.\Install-TaraSite.ps1 -InstallRoot "D:\TARA" -IncludeManagementApi

# فقط فایل‌ها و سرویس پروکسی (بدون IIS):
.\Install-TaraSite.ps1
```

پس از نصب (با تنظیمات sandbox پیش‌فرض):

| جزء | محل / پورت |
| --- | --- |
| ریشه نصب | `C:\inetpub\Tara` |
| سرویس **TARA.Proxy** | پورت **5080** — `sandbox\TARA.Proxy.Host\appsettings.Production.json` |
| سرویس **TARA.Management.API** (با `-IncludeManagementApi`) | **5116** |
| کنسول IIS (با `-ConfigureIis`) | پیش‌فرض **8080** — نام سایت `TARA.Console` |
| پیکربندی پایدار | **`sandbox\`** — روی آپدیت بعدی بازنویسی نمی‌شود |

تنها IIS (اگر بعد از نصب لازم شد):

```powershell
.\Install-TaraIisConsole.ps1 -InstallRoot "C:\inetpub\Tara"
```

## کنسول (IIS دستی)

physical path وب‌سایت را به `{InstallRoot}\TARA.Console` بدهید (مثلاً `C:\inetpub\Tara\TARA.Console`).

## راهنما

| سند | مسیر داخل پکیج |
| --- | --- |
| Runbook نصب سرویس | `docs\P1-18-installer.md` |
| Sandbox و آپدیت | `docs\sandbox-configuration.md` |
| راهنمای فنی HTML | `docs\tara-technical-guide.html` |

## ارتقا

از پکیج جدید:

```powershell
.\deployment\WindowsService\Update-TaraProxyService.ps1 -InstallRoot "C:\inetpub\Tara" -RepoRoot "C:\Path\To\NewPackage"
```

(`sandbox` حفظ می‌شود.)

## manifest

`tara.package.manifest.json` — نسخه، `defaultInstallRoot`، metadata؛ `SHA256SUMS.json` برای تأیید یکپارچگی.