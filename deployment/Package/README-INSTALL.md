# TARA — پکیج نصب اولیه سایت

این آرشیو یک **نصب آفلاین** MVP تک‌نود است (Proxy + Management API + فایل‌های استاتیک کنسول + `sandbox`).

**مسیر پیش‌فرض نصب روی سرور:** `C:\inetpub\Tara`

## شروع سریع (برای کاربر غیرتکنیکال)

1. فایل ZIP را در مسیری ساده مثل `C:\TaraSetup` استخراج کنید.
2. **PowerShell را با Run as administrator باز کنید** و وارد پوشهٔ استخراج‌شده شوید (پوشه‌ای که `Install-TaraSite.ps1` در آن است):
   ```powershell
   cd C:\TaraSetup\TARA-Site-Install-v0.3.9.1-*
   ```
3. اول پیش‌نمایش بگیرید (هیچ فایل یا سرویسی تغییر نمی‌کند):
   ```powershell
   .\Install-TaraSite.ps1 -InstallRoot "C:\inetpub\Tara" -IncludeManagementApi -ConfigureIis -Preview
   ```
4. اگر پیش‌نمایش خطا نداد، همان دستور را بدون `-Preview` اجرا کنید:
   ```powershell
   .\Install-TaraSite.ps1 -InstallRoot "C:\inetpub\Tara" -IncludeManagementApi -ConfigureIis
   ```

راهنمای کوتاه فارسی داخل پکیج: `START-HERE-FA.txt`.

اسکریپت نصب قبل از هر تغییری این موارد را بررسی می‌کند: نسخهٔ ASP.NET Core 10، وجود IIS و ماژول‌های URL Rewrite/ARR (در حالت `-ConfigureIis`)، اعتبار گواهی HTTPS، اتصال SQL (اگر connection string داده شود)، آزاد بودن پورت‌ها و فضای دیسک. در صورت خطا پیام راهنما با کد `[TARA-...]` چاپ می‌شود.

## پیش‌نیاز روی سرور

1. **Windows Server 2022** یا Windows 10/11 (x64)
2. **[ASP.NET Core Runtime 10.0 — Hosting Bundle](https://dotnet.microsoft.com/download/dotnet/10.0)** (برای سرویس‌های Kestrel و IIS)
3. **SQL Server 2022** یا LocalDB (برای Management API؛ LocalDB فقط برای آزمایش است)
4. **IIS** با Static Content (برای کنسول، در صورت استفاده از `-ConfigureIis`)
5. **[IIS URL Rewrite Module 2.x](https://www.iis.net/downloads/microsoft/url-rewrite)** — قوانین `/api` و `/health` در `web.config`
6. **[IIS Application Request Routing (ARR)](https://www.iis.net/downloads/microsoft/application-request-routing)** — بدون ARR و فعال‌سازی proxy، `/api` از IIS معمولاً **502** می‌دهد
7. PowerShell **5.1+** با اجرا به‌صورت **Administrator**

> اگر ماژول‌های URL Rewrite یا ARR نصب نیستند، نصب IIS به‌طور پیش‌فرض متوقف می‌شود. ابتدا آن‌ها را نصب کنید؛ فقط برای نصب ناقص/آزمایشی می‌توانید `-AllowMissingIisModules` بدهید.

## پارامترهای مهم نصب

| پارامتر | کاربرد |
| --- | --- |
| `-InstallRoot <path>` | مسیر نصب؛ پیش‌فرض `C:\inetpub\Tara` |
| `-Preview` | نمایش برنامهٔ نصب بدون تغییر فایل/سرویس (نیاز به Administrator ندارد) |
| `-IncludeManagementApi` | نصب/تعمیر سرویس `TARA.Management.API` (اختیاری) |
| `-ConfigureIis` | ساخت/به‌روزرسانی سایت IIS کنسول و `web.config` |
| `-IisHostName <host>` | Host header سایت، مثل `tara.contoso.local` |
| `-IisHttpPort <port>` / `-IisHttpsPort <port>` | پورت‌های IIS؛ پیش‌فرض 8080 / 443 |
| `-IisEnableHttps` + `-IisSslThumbprint <40-hex>` | افزودن binding HTTPS با گواهی LocalMachine |
| `-IisHttpsOnly` | حذف binding HTTP و نگه‌داشتن فقط HTTPS (نیازمند `-ConfigureIis` و گواهی) |
| `-IisSiteName <name>` | نام سایت IIS؛ پیش‌فرض `TARA.Console` |
| `-IisCertificateStore <name>` | نام store گواهی؛ پیش‌فرض `My` |
| `-ManagementApiBaseUri <url>` | آدرس Management API برای reverse proxy کنسول (مثلاً API روی سرور دیگر) |
| `-ProxyPort <port>` / `-ManagementApiPort <port>` | تغییر پورت Kestrel در `sandbox` (همراه با به‌روزرسانی آدرس‌های داخلی) |
| `-SqlConnectionString <cs>` یا `-SqlConnectionStringFile <path>` | نوشتن connection string در `appsettings.Production.json` (مقدار در لاگ چاپ نمی‌شود) |
| `-JwtSigningKeyFile <path>` | جایگزینی `Tara:Jwt:SigningKey` (حداقل 32 کاراکتر؛ مقدار چاپ نمی‌شود) |
| `-NodeApiKeyFile <path>` | جایگزینی هم‌زمان `Tara:DevAuth:Nodes[].ApiKey` و `Tara:Node:ApiKey` (حداقل 16 کاراکتر) |
| `-AdminPasswordFile <path>` + `-AdminUsername <name>` | تغییر نام کاربری/رمز کاربر Admin کنسول در `Tara:DevAuth:Users` (رمز حداقل 8 کاراکتر) |
| `-SkipProxy` | نصب نکردن سرویس `TARA.Proxy` (مثلاً میزبان فقط کنسول/API) |
| `-SkipPackageChecksum` | رد کردن بررسی SHA-256 پکیج (توصیه نمی‌شود) |
| `-SkipPreflight` | رد کردن بررسی‌های پیش‌نیاز (فقط برای شرایط خاص) |
| `-SkipHealthCheck` | رد کردن انتظار برای `/health/live` سرویس‌ها |
| `-Force` | تعمیر/نصب دوباره روی سرویس‌های موجود و تعمیر ACL |
| `-HealthCheckTimeoutSeconds <sec>` | مهلت بررسی سلامت؛ پیش‌فرض 60 ثانیه |

**امنیت:** connection string و سایر secretها را در فایل‌های جداگانه با دسترسی محدود Administrator نگه دارید و آن‌ها را در مخزن/پیام‌رسان قرار ندهید. مثلاً:
```powershell
# فقط Administrator بتواند بخواند
icacls C:\TaraSecrets\sql.txt /inheritance:r /grant:r "Administrators:F" "SYSTEM:F"
.\Install-TaraSite.ps1 -IncludeManagementApi -SqlConnectionStringFile C:\TaraSecrets\sql.txt `
  -JwtSigningKeyFile C:\TaraSecrets\jwt.txt -NodeApiKeyFile C:\TaraSecrets\node.txt `
  -AdminPasswordFile C:\TaraSecrets\admin.txt -Preview
```

برای automation می‌توانید همین مقادیر را از متغیرهای محیطی بخوانید (نام فایل/پارامتر اولویت دارد و مقدارها هرگز چاپ نمی‌شوند):
`TARA_INSTALL_SQL_CONNECTION_STRING`، `TARA_INSTALL_JWT_SIGNING_KEY`، `TARA_INSTALL_NODE_API_KEY`، `TARA_INSTALL_ADMIN_PASSWORD`، `TARA_INSTALL_ADMIN_USERNAME`.
این جایگزینی‌ها روی `sandbox` مقصد اعمال می‌شوند مگر اینکه `sandbox` موجود باشد (که در آن صورت دست‌نخورده می‌ماند).

## نصب تمیز از اول (پیشنهادی بعد از نصب خراب)

اسکریپت ابتدا از `sandbox` پشتیبان می‌گیرد، سرویس‌ها را حذف می‌کند، ACLها را تعمیر می‌کند و سپس نصب کامل را انجام می‌دهد:

```powershell
.\Run-TaraCleanInstall.ps1 -InstallRoot "C:\inetpub\Tara" -IncludeManagementApi -ConfigureIis -Preview
.\Run-TaraCleanInstall.ps1 -InstallRoot "C:\inetpub\Tara" -IncludeManagementApi -ConfigureIis
```

پشتیبان `sandbox` در `C:\inetpub\Tara\backup\` ذخیره می‌شود. همین پارامترهای نصب (پورت‌ها، HTTPS، SQL، `-SkipProxy` و ...) در `Run-TaraCleanInstall.ps1` هم قابل استفاده‌اند.

## حذف سرویس‌های ویندوز (و اختیاری: فایل‌ها / IIS)

اول پیش‌نمایش:
```powershell
.\Run-TaraUninstallSite.ps1 -InstallRoot "C:\inetpub\Tara" -Preview
```

فقط **حذف سرویس‌ها** — `sandbox` و باینری‌ها می‌مانند (برای نصب دوباره با `-Force`):
```powershell
# از پوشهٔ استخراج‌شدهٔ پکیج یا از C:\inetpub\Tara (پس از نصب کامل):
.\Run-TaraUninstallSite.ps1 -InstallRoot "C:\inetpub\Tara"
```

حذف تنها یکی از سرویس‌ها: `-SkipProxy` یا `-SkipManagementApi`.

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

**مهم:** `Install-TaraSite.ps1` را از **ریشهٔ پکیج استخراج‌شده** اجرا کنید (جایی که `TARA.Proxy.Host` و `tara.package.manifest.json` کنار هم هستند)، نه از یک پوشهٔ خالی مثل `C:\inetpub\Tara` که فقط اسکریپت دارد. اگر `PackageRoot` و `InstallRoot` یکی باشند، کپی کامل انجام نمی‌شود؛ برای ارتقا از پکیج به‌روزرسانی استفاده کنید.

```powershell
Expand-Archive -Path .\TARA-Site-Install-v0.3.9.1-*.zip -DestinationPath C:\TaraSetup
cd C:\TaraSetup\TARA-Site-Install-v0.3.9.1-*

# نصب کامل (HTTP روی 8080):
.\Install-TaraSite.ps1 -IncludeManagementApi -ConfigureIis

# IIS با hostname و HTTPS (SNI) — thumbprint از certmgr / Get-ChildItem Cert:\LocalMachine\My:
.\Install-TaraSite.ps1 -IncludeManagementApi -ConfigureIis `
  -IisHostName "tara.contoso.local" -IisEnableHttps -IisSslThumbprint "ABCDEF0123456789ABCDEF0123456789ABCDEF01"

# فقط HTTPS (بدون binding HTTP):
.\Install-TaraSite.ps1 -IncludeManagementApi -ConfigureIis -IisHttpsOnly `
  -IisHostName "tara.contoso.local" -IisSslThumbprint "ABCDEF0123456789ABCDEF0123456789ABCDEF01"

# مسیر دیگر و SQL Server واقعی:
.\Install-TaraSite.ps1 -InstallRoot "D:\TARA" -IncludeManagementApi `
  -SqlConnectionStringFile "C:\TaraSecrets\sql.txt"

# فقط فایل‌ها و سرویس‌ها (بدون IIS):
.\Install-TaraSite.ps1 -IncludeManagementApi

# میزبان فقط کنسول (API روی سرور دیگر، بدون سرویس‌های محلی):
.\Install-TaraSite.ps1 -SkipProxy -ConfigureIis -ManagementApiBaseUri "https://tara-api.contoso.local:5116"

# فقط فایل‌ها و سرویس پروکسی (بدون Management API و IIS):
.\Install-TaraSite.ps1
```

> پکیج نصب فقط فایل‌های Production و تنظیمات پایهٔ `sandbox` را کپی می‌کند؛ فایل‌های `appsettings.Development.json` و وضعیت `lkg` توسعه در پکیج نیستند. اگر `sandbox` روی سرور از قبل وجود داشته باشد، مقادیر موجود آن دست‌نخورده می‌مانند و فقط کلیدهای جدید قالب بسته به `appsettings*.json` اضافه می‌شوند (با پشتیبان در `backup\config-pre-install-*`).

پس از نصب (با تنظیمات sandbox پیش‌فرض):

| جزء | محل / پورت |
| --- | --- |
| ریشه نصب | `C:\inetpub\Tara` |
| سرویس **TARA.Proxy** | پورت **5080** — `sandbox\TARA.Proxy.Host\appsettings.Production.json` |
| سرویس **TARA.Management.API** (با `-IncludeManagementApi`) | **5116** |
| کنسول IIS (با `-ConfigureIis`) | پیش‌فرض **8080** — نام سایت `TARA.Console` |
| پیکربندی پایدار | **`sandbox\`** — روی آپدیت بعدی بازنویسی نمی‌شود |

اسکریپت نصب در پایان هشدارهای امنیتی/پیکربندی را چاپ می‌کند اگر `sandbox` هنوز از LocalDB یا مقادیر نمونهٔ پایلوت استفاده کند (کدهای `[TARA-CFG-002..004]`).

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
`/api/*` و `/health/*` به سرویس **`TARA.Management.API`** (معمولاً `http://127.0.0.1:5116`) forward شوند.

با `Install-TaraSite.ps1 -ConfigureIis` یا `Install-TaraIisConsole.ps1` فایل `{InstallRoot}\TARA.Console\web.config` نوشته می‌شود (نیاز به **URL Rewrite** و **ARR**):

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <system.webServer>
    <proxy enabled="true" />
    <rewrite>
      <rules>
        <rule name="TARA.Management.Health" stopProcessing="true">
          <match url="^health/(.*)" />
          <action type="Rewrite" url="http://127.0.0.1:5116/health/{R:1}" />
        </rule>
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

1. Connection string را در `sandbox\TARA.Management.API\appsettings.Production.json` تنظیم کنید (یا هنگام نصب `-SqlConnectionStringFile` بدهید).
2. سرویس `TARA.Management.API` را اجرا/restart کنید. در محیط `Production`، migrationهای EF در اولین استارت سرویس **خودکار** اعمال می‌شوند (`ApplyMigrationsAndSeedDevelopmentAsync`).
3. اجرای دستی migration فقط وقتی لازم است که API بالا نمی‌آید یا DBA آن را جدا می‌خواهد؛ از ماشین توسعه (با SDK):

```powershell
cd C:\Projects\Tara
dotnet ef database update `
  --project src\ControlPlane\TARA.Persistence\TARA.Persistence.csproj `
  --startup-project src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj `
  --connection "Server=YOUR_SQL;Database=TARA_DB;..."
```

### پس از نصب — ورود و bootstrap در Production

| موضوع | توضیح |
| --- | --- |
| **Migration** | با اولین استارت سرویس در `Production`، migrationهای EF معمولاً خودکار اعمال می‌شوند. |
| **دادهٔ اولیه** | در Production seed خودکار محیط توسعه اجرا نمی‌شود؛ `Tara:Pilot:SeedDefaults` در `appsettings.Production.json` نمونه است. از کنسول: Environment بسازید → نود پراکسی ثبت کنید → Cluster/Route → Publish. |
| **ورود کنسول** | `Tara:DevAuth:Users` در `sandbox\TARA.Management.API\appsettings.Production.json` کاربران نمونهٔ پایلوت را دارد. **قبل از بهره‌برداری واقعی** نام کاربری/رمز، `Tara:Jwt:SigningKey`، `Tara:DevAuth:Nodes[].ApiKey` / `Tara:Node:ApiKey` را جایگزین کنید و `SeedDefaults` را `false` کنید. |
| **همگام نود** | `ApiKey` و `NodeId` در API (`Tara:DevAuth:Nodes`) و پراکسی (`Tara:Node`) باید یکسان باشند. |
| **Publish در تولید** | اگر برای Environment مقدار `IsProduction` برقرار است، انتشار ممکن است بدون **تأیید (approval)** مسدود شود (`428`) — از کنسول یا API تأیید بگیرید. |
| **تست سبک روی سرور** | `http://127.0.0.1:5080/health/live` و `http://127.0.0.1:5116/health/live` باید 200 برگردانند. برای بار: از ماشینی که به پراکسی دسترسی دارد `scripts\Run-P6K6CapacitySmoke.ps1 -ProxyBase http://HOST:5080` (نیاز به k6). |
| **اثبات نصب (تیم فنی)** | قبل از تحویل پکیج: `scripts\Collect-PilotSignOffEvidence.ps1 -RunFullGate` روی همان commit/build. |

راهنمای گام‌به‌گام فارسی: `docs\tara-technical-guide.html#install-guide` · اپراتور: `docs\tara-user-guide.html`.

## mTLS برای نود پراکسی (اختیاری، P2)

Console از JWT روی IIS/HTTP استفاده می‌کند. **Node Agent** می‌تواند به‌جای `node-login` با **گواهی کلاینت TLS** به API وصل شود (`Tara:NodeMtls` + `Tara:Node:UseMutualTls`). نیاز به listener **HTTPS** روی Management API دارد. جزئیات: `docs\P2-node-mtls.md`.

## راهنما

| سند | مسیر داخل پکیج |
| --- | --- |
| **شروع سریع (فارسی)** | `START-HERE-FA.txt` |
| **نصب قدم‌به‌قدم (فارسی)** | `README-INSTALL.md` |
| راهنمای فنی HTML | `docs\tara-technical-guide.html` |
| راهنمای کاربری (کنسول) | `docs\tara-user-guide.html` |
| Runbook نصب سرویس | `docs\P1-18-installer.md` |
| Sandbox و آپدیت | `docs\sandbox-configuration.md` |
| Node mTLS | `docs\P2-node-mtls.md` |
| سند معماری HTML | `docs\tara-architecture.html` |

## ارتقا

پکیج **به‌روزرسانی** (بدون بازنویسی `sandbox`):

```powershell
# ساخت روی ماشین توسعه (نسخه به‌صورت پیش‌فرض از TaraMetadata.cs خوانده می‌شود):
.\deployment\Package\Build-TaraSiteUpdatePackage.ps1

# روی سرور:
Expand-Archive .\TARA-Site-Update-v0.3.9.1-*.zip -DestinationPath C:\TaraSetup
cd C:\TaraSetup\TARA-Site-Update-v0.3.9.1-*
.\Apply-OrderedUpdate.ps1 -InstallRoot "C:\inetpub\Tara" -Preview
.\Apply-OrderedUpdate.ps1 -InstallRoot "C:\inetpub\Tara"
```

جزئیات پارامترها و rollback: `README-UPDATE.md` داخل پکیج به‌روزرسانی.

ارتقای دستی فقط پراکسی:

```powershell
.\deployment\WindowsService\Update-TaraProxyService.ps1 -InstallRoot "C:\inetpub\Tara" -RepoRoot "C:\Path\To\UpdatePackage"
```

(`sandbox` حفظ می‌شود؛ در صورت خطا باینری‌های قبلی برمی‌گردند.)

## ساخت پکیج نصب (ماشین توسعه)

```powershell
cd C:\Projects\Tara\deployment\Package
.\Build-TaraSiteInstallPackage.ps1
# نسخهٔ سفارشی:
.\Build-TaraSiteInstallPackage.ps1 -Version 0.3.9.1
```

خروجی در `artifacts\TARA-Site-Install-v<version>-<timestamp>\` و فایل ZIP هم‌نام. پیش‌فرض نسخه از `src\Shared\TARA.Common\TaraMetadata.cs` (`ApiContractVersion`) خوانده می‌شود. اسکریپت build از `npm.cmd` روی ویندوز استفاده می‌کند و `sandbox` پکیج را بدون `appsettings.Development.json` و `lkg` می‌سازد.

## عیب‌یابی نصب

| خطا | علت | کار |
| --- | --- | --- |
| `[TARA-PRE-001]` | ASP.NET Core 10 Runtime نصب نیست | Hosting Bundle 10 را نصب و سرور را restart کنید |
| `[TARA-PRE-IIS-003]` | URL Rewrite یا ARR نصب نیست | هر دو را نصب کنید یا برای آزمایش `-AllowMissingIisModules` بدهید |
| `[TARA-PRE-SQL-001]` | اتصال SQL برقرار نشد | connection string، دسترسی شبکه/فایروال و اجرای SQL Server را بررسی کنید |
| `[TARA-PRE-PORT-*]` | پورت اشغال است | با `-ProxyPort` / `-ManagementApiPort` / `-IisHttpPort` / `-IisHttpsPort` پورت آزاد بدهید |
| `[TARA-PKG-001]` | فایل‌های پکیج ناقص یا دستکاری‌شده‌اند | ZIP را دوباره کپی/استخراج کنید و داخل پکیج فایل تغییر ندهید |
| `IdentityNotMappedException` روی `Grant-TaraServiceDirectoryAccess` | ACL قبل از ثبت سرویس `NT SERVICE\...` | پکیج جدید + `Install-TaraSite.ps1 ... -Force` |
| `Test-Path` / `Access is denied` روی `sandbox` بعد از نصب پراکسی | نسخهٔ قدیمی ACL فقط حساب سرویس را نگه می‌داشت | **Administrator:** `deployment\WindowsService\Repair-TaraInstallAcls.ps1 -InstallRoot C:\inetpub\Tara` سپس ادامهٔ نصب با پکیج جدید |
| health روی 5080 بعد از نصب | سرویس هنوز بالا نیامده، binding، یا خطای startup | Event Viewer → Application؛ `Get-Service TARA.Proxy`؛ `sandbox\TARA.Proxy.Host\appsettings.Production.json` (پورت 5080)؛ فایروال |
| نصب نیمه‌کاره / سرویس از قبل وجود دارد | اجرای دوباره بدون `-Force` | `Install-TaraSite.ps1 ... -Force` — اسکریپت ACL قدیمی را تعمیر می‌کند |

Install scripts print English guidance blocks tagged `[TARA-*]` on failure (see `TaraWindowsService.Common.ps1`).

## manifest

`tara.package.manifest.json` — نسخه، `defaultInstallRoot`، metadata؛ `SHA256SUMS.json` برای تأیید یکپارچگی (در ابتدای نصب به‌صورت خودکار بررسی می‌شود).
