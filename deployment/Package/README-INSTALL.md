# TARA — پکیج نصب اولیه سایت

این آرشیو یک **نصب آفلاین** MVP تک‌نود است (Proxy + Management API + فایل‌های استاتیک کنسول + `sandbox`).

## پیش‌نیاز روی سرور

1. **Windows Server 2022** یا Windows 10/11 (x64)
2. **[ASP.NET Core Runtime 10.0 — Hosting Bundle](https://dotnet.microsoft.com/download/dotnet/10.0)** (برای اجرای سرویس‌های Kestrel)
3. **SQL Server 2022** یا LocalDB (برای Management API)
4. PowerShell **5.1+** با اجرا به‌صورت **Administrator**

## نصب

```powershell
Expand-Archive -Path .\TARA-Site-Install-v0.1.0-*.zip -DestinationPath C:\TaraSetup
cd C:\TaraSetup\TARA-Site-Install-v0.1.0-*
.\Install-TaraSite.ps1
# یا مسیر نصب سفارشی + API مدیریت:
.\Install-TaraSite.ps1 -InstallRoot "D:\TARA" -IncludeManagementApi
```

پس از نصب:

- سرویس **TARA.Proxy** روی پورت **5080** (قابل تغییر در `sandbox\TARA.Proxy.Host\appsettings.Production.json`)
- در صورت `-IncludeManagementApi`: سرویس **TARA.Management.API** روی **5116**
- پیکربندی پایدار در **`sandbox\`** — روی آپدیت بعدی بازنویسی نمی‌شود

## کنسول (IIS)

1. یک وب‌سایت IIS بسازید که physical path اشاره کند به:  
   `{InstallRoot}\TARA.Console`
2. برای API در توسعه، reverse proxy یا CORS به `http://localhost:5116` تنظیم کنید؛ در production تنظیمات build کنسول را مطابق محیط به‌روز کنید.

## راهنما

| سند | مسیر داخل پکیج |
| --- | --- |
| Runbook نصب سرویس | `docs\P1-18-installer.md` |
| Sandbox و آپدیت | `docs\sandbox-configuration.md` |
| راهنمای فنی HTML | `docs\tara-technical-guide.html` |

## ارتقا

از پکیج جدید، فقط باینری‌های proxy را با:

```powershell
.\deployment\WindowsService\Update-TaraProxyService.ps1 -InstallRoot "C:\Program Files\TARA" -RepoRoot "C:\Path\To\NewPackage"
```

(`sandbox` حفظ می‌شود.)

## manifest

`tara.package.manifest.json` — نسخه و metadata؛ `SHA256SUMS.json` برای تأیید یکپارچگی فایل‌ها.