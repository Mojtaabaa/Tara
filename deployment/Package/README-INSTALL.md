# TARA — پکیج نصب اولیه سایت

این آرشیو یک **نصب آفلاین** MVP تک‌نود است (Proxy + Management API + فایل‌های استاتیک کنسول + `sandbox`).

**مسیر پیش‌فرض نصب روی سرور:** `C:\inetpub\Tara`

## پیش‌نیاز روی سرور

1. **Windows Server 2022** یا Windows 10/11 (x64)
2. **[ASP.NET Core Runtime 10.0 — Hosting Bundle](https://dotnet.microsoft.com/download/dotnet/10.0)** (برای سرویس‌های Kestrel و IIS)
3. **SQL Server 2022** یا LocalDB (برای Management API)
4. **IIS** با Static Content (برای کنسول، در صورت استفاده از `-ConfigureIis`)
5. **[IIS URL Rewrite Module 2.x](https://www.iis.net/downloads/microsoft/url-rewrite)** — قوانین `/api` در `web.config`
6. **[IIS Application Request Routing (ARR)](https://www.iis.net/downloads/microsoft/application-request-routing)** — بدون ARR و فعال‌سازی proxy، `/api` از IIS معمولاً **502** می‌دهد؛ پس از نصب: `deployment\WindowsService\Enable-TaraIisArrProxy.ps1`
7. PowerShell **5.1+** با اجرا به‌صورت **Administrator**

## نصب تمیز از اول (پیشنهادی بعد از نصب خراب)

از پوشهٔ استخراج‌شدهٔ پکیج **v0.3.0+** (PowerShell Administrator):

```powershell
.\Run-TaraCleanInstall.ps1 -InstallRoot "C:\inetpub\Tara" -IncludeManagementApi -ConfigureIis
```

پشتیبان `sandbox` در `C:\inetpub\Tara\backup\` ذخیره می‌شود. جزئیات: `docs\tara-technical-guide.html#install-clean`.

## حذف سرویس‌های ویندوز (و اختیاری: فایل‌ها / IIS)

فقط **حذف سرویس‌ها** — `sandbox` و باینری‌ها می‌مانند (برای نصب دوباره با `-Force`):

```powershell
# از پوشهٔ استخراج‌شدهٔ پکیج یا از C:\inetpub\Tara (پس از نصب کامل):
.\Run-TaraUninstallSite.ps1 -InstallRoot "C:\inetpub\Tara"
```

حذف سرویس + IIS + باینری + کنسول (با پشتیبان خودکار `sandbox` در `backup\`):

```powershell
.\Run-TaraUninstallSite.ps1 -InstallRoot "C:\inetpub\Tara" -RemoveIis -Force -RemoveBinaries -RemoveConsole
```

حذف کامل شامل `sandbox` (پیش‌فرض: پشتیبان قبل از حذف):

```powershell
.\Run-TaraUninstallSite.ps1 -InstallRoot "C:\inetpub\Tara" -RemoveIis -Force -RemoveBinaries -RemoveConsole -RemoveSandbox
```

تک‌تک: `deployment\WindowsService\Uninstall-TaraProxyService.ps1` و `Uninstall-TaraManagementApiService.ps1`.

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
        <rule name="TARA.Console SPA login route" stopProcessing="true">
          <match url="^login/?$" />
          <action type="Rewrite" url="/index.html" />
        </rule>
        <rule name="TARA.Console SPA" stopProcessing="true">
          <match url=".*" />
          <conditions logicalGrouping="MatchAll">
            <add input="{REQUEST_FILENAME}" matchType="IsFile" negate="true" />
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

**خطای IIS 403 روی `/login/`:** اگر پوشهٔ فیزیکی `login\` زیر ریشهٔ کنسول باشد، IIS آن را دایرکتوری می‌بیند و
با شرط قدیمی `IsDirectory` دیگر به `index.html` rewrite نمی‌شود (Directory Browsing خاموش → 403). راه‌حل: قانون
`SPA login route` بالا + حذف پوشهٔ اضافی `login\` (تصاویر در `branding\login\` هستند)، یا به‌روزرسانی بستهٔ سایت.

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

### پس از نصب — ورود و bootstrap در Production

| موضوع | توضیح |
| --- | --- |
| **Migration** | با اولین استارت سرویس `TARA.Management.API` در محیط `Production`، migrationهای EF معمولاً **خودکار** اعمال می‌شوند. اجرای دستی `dotnet ef database update` فقط وقتی لازم است که API هنوز بالا نیامده یا DBA migration را جدا می‌خواهد. |
| **دادهٔ اولیه** | در Production **seed خودکار** (environment نمونه) اجرا نمی‌شود. از کنسول: Environment بسازید → نود پراکسی ثبت کنید → Cluster/Route → Publish. |
| **ورود کنسول (پایلوت)** | در پکیج v0.3: `admin@tara.local` / `Admin123!` در `appsettings.Production.json` — جزئیات `docs\tara-user-guide.html#pilot-handoff` و فنی `#auth-credentials`. |
| **همگام نود** | `ApiKey` + `NodeId` در API (`Tara:DevAuth:Nodes`) و پراکسی (`Tara:Node`) یکسان؛ `Tara:Pilot:SeedDefaults` نود `proxy-dev-1` را می‌سازد — `docs\tara-technical-guide.html#node-apikey`. |
| **Publish در تولید** | اگر برای Environment مقدار `IsProduction` برقرار است، انتشار ممکن است بدون **تأیید (approval)** مسدود شود (`428`) — از کنسول یا API تأیید بگیرید. |
| **تست سبک روی سرور** | `http://127.0.0.1:5080/health/live` و `http://127.0.0.1:5116/health/live` باید 200 برگردانند. برای بار: از ماشینی که به پراکسی دسترسی دارد `scripts\Run-P6K6CapacitySmoke.ps1 -ProxyBase http://HOST:5080` (نیاز به k6). |
| **اثبات نصب (تیم فنی)** | قبل از تحویل پکیج: `scripts\Collect-PilotSignOffEvidence.ps1 -RunFullGate` روی همان commit/build. |

راهنمای گام‌به‌گام فارسی: `docs\tara-technical-guide.html#install-guide` · اپراتور: `docs\tara-user-guide.html`.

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

## عیب‌یابی نصب

| خطا | علت | کار |
| --- | --- | --- |
| `IdentityNotMappedException` روی `Grant-TaraServiceDirectoryAccess` | ACL قبل از ثبت سرویس `NT SERVICE\...` | پکیج **v0.2.1+**؛ سپس `Install-TaraSite.ps1 ... -Force` |
| `Test-Path` / `Access is denied` روی `sandbox` بعد از نصب پراکسی | نسخهٔ قدیمی ACL فقط حساب سرویس را نگه می‌داشت | **Administrator:** `deployment\WindowsService\Repair-TaraInstallAcls.ps1 -InstallRoot C:\inetpub\Tara` سپس ادامهٔ نصب با پکیج **v0.2.2+** |
| health روی 5080 بعد از نصب | سرویس هنوز بالا نیامده، binding، یا خطای startup | Event Viewer → Application؛ `Get-Service TARA.Proxy`؛ `sandbox\TARA.Proxy.Host\appsettings.Production.json` (پورت 5080)؛ فایروال |
| نصب نیمه‌کاره / سرویس از قبل وجود دارد | اجرای دوباره بدون `-Force` | `Install-TaraSite.ps1 ... -Force` — اسکریپت ACL قدیمی را تعمیر می‌کند (v0.2.3+) |

Install scripts print English guidance blocks tagged `[TARA-*]` on failure (see `TaraWindowsService.Common.ps1`).

## manifest

`tara.package.manifest.json` — نسخه، `defaultInstallRoot`، metadata؛ `SHA256SUMS.json` برای تأیید یکپارچگی.