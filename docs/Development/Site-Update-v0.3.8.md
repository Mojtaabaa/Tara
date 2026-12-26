# به‌روزرسانی سایت TARA — نسخه 0.3.8

**قرارداد API:** `0.3.8`  
**پیش‌نیاز:** نصب 0.3.7 (یا معادل با P8/P9).

## تغییرات

| حوزه | توضیح |
|------|--------|
| **عملیات / پایلوت** | اسکریپت‌های `Run-SoakSpotCheck.ps1`، `Record-SoakObservation.ps1`؛ باندل sign-off با `-DeployedSiteUrl` و `-RunSoakSpotCheck` |
| **هشدار SLA** | ارسال وب‌هوک از **Management API** (بازهٔ UTC، retry، امضای اختیاری `X-Tara-Signature`)؛ تست از تنظیمات کنسول از طریق API |
| **محیط** | `PATCH /environments/{id}` برای پرچم تولید؛ سوئیچ در نوار محیط کنسول |
| **پیکربندی** | دیالوگ Import با گزینهٔ Export پشتیبان قبل از Import |
| **کیفیت** | تست integration به‌روزرسانی کلاستر روی in-memory |

Migration SQL جدید **نیاز نیست**.

## اعمال

مانند 0.3.7: `Apply-OrderedUpdate.ps1 -InstallRoot <root>` پس از Expand-Archive.

## تأیید

```powershell
curl.exe -s http://127.0.0.1:5116/api/v1/about   # apiContractVersion: 0.3.8
.\scripts\Run-SoakSpotCheck.ps1 -ConsoleUrl https://tara.viannacloud.ir -ApiBase https://tara.viannacloud.ir/api/v1
```

## Soak 24h

هر **۴ ساعت**: `.\scripts\Record-SoakObservation.ps1 -ConsoleUrl https://tara.viannacloud.ir -Note "T+4h"`

پایان پنجره: `.\scripts\Collect-PilotSignOffEvidence.ps1 -GateReportPath artifacts\p1-pilot-gate-full-*.json -DeployedSiteUrl https://tara.viannacloud.ir -DeployedPackageVersion 0.3.8 -RunSoakSpotCheck`