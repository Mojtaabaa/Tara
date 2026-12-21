# TARA — پکیج به‌روزرسانی سایت

پکیج **site-update** فقط باینری‌های منتشرشده، اسکریپت‌های `deployment\WindowsService`، کنسول و مستندات HTML را جایگزین می‌کند.

**`sandbox\` روی سرور دست‌نخورده می‌ماند** (تنظیمات، LKG، اتصال SQL).

## پیش‌نیاز

- نصب اولیه قبلاً با `Install-TaraSite.ps1` انجام شده باشد
- سرویس‌های `TARA.Proxy` و (در صورت نیاز) `TARA.Management.API` نصب باشند
- PowerShell 5.1+ با دسترسی Administrator

## به‌روزرسانی

```powershell
Expand-Archive -Path .\TARA-Site-Update-v0.1.1-*.zip -DestinationPath C:\TaraUpdate
cd C:\TaraUpdate\TARA-Site-Update-v0.1.1-*

# پراکسی + API + کنسول + docs (sandbox حفظ می‌شود):
.\Update-TaraSite.ps1 -InstallRoot "C:\inetpub\Tara" -IncludeManagementApi -UpdateDocs

# فقط پراکسی:
.\Update-TaraSite.ps1 -InstallRoot "C:\inetpub\Tara"
```

پس از به‌روزرسانی، اگر نسخهٔ جدید migration دارد:

```powershell
cd C:\inetpub\Tara\TARA.Management.API
dotnet ef database update --project ... 
# یا ابزار migration سازمان شما
```

## ساخت پکیج (ماشین توسعه)

```powershell
cd C:\Projects\Tara
.\deployment\Package\Build-TaraSiteUpdatePackage.ps1 -Version 0.1.1
```

خروجی: `artifacts\TARA-Site-Update-v<version>-<timestamp>\` و فایل `.zip`.

## تفاوت با نصب اولیه

| | نصب (`site-install`) | به‌روزرسانی (`site-update`) |
| --- | --- | --- |
| `sandbox` | کپی seed (اولین بار) | **حفظ** |
| اسکریپت | `Install-TaraSite.ps1` | `Update-TaraSite.ps1` |
| سرویس‌ها | create + start | stop → جایگزینی باینری → start |