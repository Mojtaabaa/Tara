# به‌روزرسانی سایت TARA — نسخه 0.3.9

**قرارداد API:** `0.3.9` (`TaraMetadata.ApiContractVersion`)  
**پیش‌نیاز:** نصب 0.3.7 یا 0.3.8 (یا معادل با P8/P9 اعمال‌شده).

## تغییرات

| حوزه | توضیح |
|------|--------|
| **کنسول — کلاسترها** | راهنمای فیلد (`TaraFieldHelp`)، اعتبارسنجی فرم، UX مقصدها (ویرایش/حذف، Drain)، پنل اعتبارسنجی/انتشار |
| **کنسول — انتشار** | رفع reactivity پنل Publish؛ validate/plan فقط بر اساس کلاسترهای ثبت‌شده در محیط |
| **کنسول — صفحه‌بندی** | `TaraPagination` با تولتیپ و ترتیب RTL؛ alias سراسری `VPagination` (شامل footer جدول‌ها) |
| **کنسول — نودها** | توضیح وضعیت «نامشخص» برای مقصدها؛ برچسب Drain/Disabled |
| **راهنما** | به‌روزرسانی `tara-user-guide.html` و `tara-technical-guide.html` (انتشار، فهرست مقصدها) |
| **API** | `POST /environments` پاسخ ۲۰۱ پایدار؛ activity/error logs (P7)، routes CRUD (P8)، analytics rollups (P9) |
| **کیفیت** | تست‌های integration انتشار (`PublishApiIntegrationTests`) و API مدیریت |

اگر از نسخه‌ای **قبل از 0.3.4** می‌آیید، migrationهای **P8** و **P9** را اعمال کنید (ر.ک. `Site-Update-v0.3.4.md`).  
برای 0.3.7+ معمولاً migration جدید لازم نیست مگر P7 هنوز اعمال نشده باشد — EF در راه‌اندازی API migrationها را اعمال می‌کند.

## اعمال

```powershell
Expand-Archive -Path .\TARA-Site-Update-v0.3.9-*.zip -DestinationPath C:\TaraSetup -Force
cd (Get-ChildItem C:\TaraSetup -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName
.\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara
```

## تأیید

```powershell
curl.exe -s http://127.0.0.1:5116/api/v1/about   # apiContractVersion: 0.3.9
dotnet test tests\TARA.UnitTests\TARA.UnitTests.csproj --filter "FullyQualifiedName~PublishApiIntegrationTests"
```