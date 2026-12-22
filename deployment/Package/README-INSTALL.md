# TARA — پکیج نصب اولیه سایت

این آرشیو یک **نصب آفلاین** MVP تک‌نود است (Proxy + Management API + فایل‌های استاتیک کنسول + `sandbox`).

**مسیر پیش‌فرض نصب روی سرور:** `C:\inetpub\Tara`

## پیش‌نیاز روی سرور

1. **Windows Server 2022** یا Windows 10/11 (x64)
2. **[ASP.NET Core Runtime 10.0 — Hosting Bundle](https://dotnet.microsoft.com/download/dotnet/10.0)** (برای سرویس‌های Kestrel و IIS)
3. **SQL Server 2022** یا LocalDB (برای Management API)
4. **IIS** با Static Content (برای کنسول، در صورت استفاده از `-ConfigureIis`)
5. **[IIS URL Rewrite Module 2.x](https://www.iis.net/downloads/microsoft/url-rewrite)** — پروکسی مسیر `/api` به Management API روی پورت 5116 (کنسول با `VITE_API_BASE_URL=/api/v1`)
6. PowerShell **5.1+** با اجرا به‌صورت **Administrator**

## نصب

**مهم:** `Install-TaraSite.ps1` را از **ریشهٔ پکیج استخراج‌شده** اجرا کنید (جایی که `TARA.Proxy.Host` و `tara.package.manifest.json` کنار هم هستند)، نه از یک پوشهٔ خالی مثل `C:\inetpub\Tara` که فقط اسکریپت دارد. اگر `PackageRoot` و `InstallRoot` یکی باشند، کپی کامل انجام نمی‌شود؛ برای ارتقا از `Update-TaraProxyService.ps1` استفاده کنید.

```powershell
Expand-Archive -Path .\TARA-Site-Install-v0.1.0-*.zip -DestinationPath C:\TaraSetup
cd C:\TaraSetup\TARA-Site-Install-v0.1.0-*

# نصب کامل (HTTP روی 8080):
.\Install-TaraSite.ps1 -IncludeManagementApi -ConfigureIis

# IIS با hostname و HTTPS (SNI) — thumbprint از certmgr / Get-ChildItem Cert:\LocalMachine\My:
.\Install-TaraSite.ps1 -IncludeManagementApi -ConfigureIis `
  -IisHostName "tara.contoso.local" -IisEnableHttps -IisSslThumbprint "ABCDEF0123456789ABCDEF0123456789ABCDEF01"

# فقط HTTPS (بدون binding HTTP):
.\Install-TaraSite.ps1 -IncludeManagementApi -ConfigureIis -IisHttpsOnly `
  -IisHostName "tara.contoso.local" -IisSslThumbprint "ABCDEF0123456789ABCDEF0123456789ABCDEF01"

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

.\Install-TaraIisConsole.ps1 -InstallRoot "C:\inetpub\Tara" `
  -HostName "tara.contoso.local" -EnableHttps -SslThumbprint "ABCDEF0123456789ABCDEF0123456789ABCDEF01"
```

می‌توانید `deployment\WindowsService\tara.install.settings.psd1` را روی سرور کپی و `DefaultIisHostName` / `DefaultIisSslThumbprint` را پر کنید تا پارامترها اختیاری شوند.

## کنسول (IIS دستی)

physical path وب‌سایت را به `{InstallRoot}\TARA.Console` بدهید (مثلاً `C:\inetpub\Tara\TARA.Console`).

### پروکسی API در IIS (`web.config`)

کنسول در build پیش‌فرض به **`/api/v1`** (همان origin مرورگر) درخواست می‌فرستد. روی IIS باید درخواست‌های
`/api/*` به سرویس **`TARA.Management.API`** (معمولاً `http://127.0.0.1:5116`) forward شوند.

با `Install-TaraSite.ps1 -ConfigureIis` یا `Install-TaraIisConsole.ps1` فایل زیر در
`{InstallRoot}\TARA.Console\web.config` نوشته می‌شود (نیاز به **URL Rewrite**):

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <system.webServer>
    <rewrite>
      <rules>
        <rule name="TARA.Management.API" stopProcessing="true">
          <match url="^api/(.*)" />
          <action type="Rewrite" url="http://127.0.0.1:5116/api/{R:1}" />
        </rule>
        <rule name="TARA.Console SPA" stopProcessing="true">
          <match url=".*" />
          <conditions logicalGrouping="MatchAll">
            <add input="{REQUEST_FILENAME}" matchType="IsFile" negate="true" />
            <add input="{REQUEST_FILENAME}" matchType="IsDirectory" negate="true" />
          </conditions>
          <action type="Rewrite" url="/index.html" />
        </rule>
      </rules>
    </rewrite>
  </system.webServer>
</configuration>
```

اگر پورت API یا host را عوض کردید:

```powershell
.\Install-TaraIisConsole.ps1 -InstallRoot "C:\inetpub\Tara" `
  -ManagementApiBaseUri "http://127.0.0.1:5116"
```

**بدون URL Rewrite:** هنگام build کنسول متغیر `VITE_API_BASE_URL` را به آدرس کامل API بدهید (مثلاً
`https://tara-api.contoso.local:5116/api/v1`) — در این حالت IIS فقط فایل استاتیک سرو می‌کند.

### پس از نصب — دیتابیس

1. Connection string را در `sandbox\TARA.Management.API\appsettings.Production.json` تنظیم کنید.
2. از ماشین توسعه (با SDK) migration را روی SQL سرور اعمال کنید:

```powershell
cd C:\Projects\Tara
dotnet ef database update `
  --project src\ControlPlane\TARA.Persistence\TARA.Persistence.csproj `
  --startup-project src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj `
  --connection "Server=YOUR_SQL;Database=TARA_DB;..."
```

3. سرویس `TARA.Management.API` را restart کنید؛ در مرورگر کنسول را باز کنید و وارد شوید.

## mTLS برای نود پراکسی (اختیاری، P2)

Console از JWT روی IIS/HTTP استفاده می‌کند. **Node Agent** می‌تواند به‌جای `node-login` با **گواهی کلاینت TLS** به API وصل شود (`Tara:NodeMtls` + `Tara:Node:UseMutualTls`). نیاز به listener **HTTPS** روی Management API دارد. جزئیات: `docs\P2-node-mtls.md`.

## راهنما

| سند | مسیر داخل پکیج |
| --- | --- |
| **نصب قدم‌به‌قدم (ساده، فارسی)** | `docs\tara-technical-guide.html` — بخش «راهنمای نصب ساده» (`#install-guide`) |
| راهنمای کاربری (کنسول) | `docs\tara-user-guide.html` |
| Runbook نصب سرویس | `docs\P1-18-installer.md` |
| Sandbox و آپدیت | `docs\sandbox-configuration.md` |
| Node mTLS | `docs\P2-node-mtls.md` |
| راهنمای فنی HTML (کامل) | `docs\tara-technical-guide.html` |
| سند معماری HTML | `docs\tara-architecture.html` |

## ارتقا

پکیج **به‌روزرسانی** (بدون بازنویسی `sandbox`):

```powershell
# ساخت روی ماشین توسعه:
.\deployment\Package\Build-TaraSiteUpdatePackage.ps1 -Version 0.1.1

# روی سرور:
Expand-Archive .\TARA-Site-Update-v0.1.1-*.zip C:\TaraUpdate
cd C:\TaraUpdate\TARA-Site-Update-v0.1.1-*
.\Update-TaraSite.ps1 -InstallRoot "C:\inetpub\Tara" -IncludeManagementApi -UpdateDocs
```

جزئیات: `README-UPDATE.md` داخل پکیج به‌روزرسانی.

ارتقای دستی فقط پراکسی:

```powershell
.\deployment\WindowsService\Update-TaraProxyService.ps1 -InstallRoot "C:\inetpub\Tara" -RepoRoot "C:\Path\To\UpdatePackage"
```

(`sandbox` حفظ می‌شود.)

## manifest

`tara.package.manifest.json` — نسخه، `defaultInstallRoot`، metadata؛ `SHA256SUMS.json` برای تأیید یکپارچگی.