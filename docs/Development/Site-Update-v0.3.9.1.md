# به‌روزرسانی سایت TARA — نسخه 0.3.9.1

**قرارداد API:** `0.3.9.1`  
**پیش‌نیاز:** 0.3.9 یا معادل.

## تغییرات

| حوزه | توضیح |
|------|--------|
| **کنسول UX** | Empty state و action bar برای Releases/Intelligence؛ جستجوی debounce؛ تاریخ محلی؛ جداول موبایل با scroll افقی |
| **دسترسی** | منوی تنظیمات فقط Admin؛ بهبود Health/Errors/Activities |
| **UI** | `TaraEmptyState`، `useTaraLocaleFormat`، breadcrumb پیکربندی |

Migration جدید **نیاز نیست**. همان `Apply-OrderedUpdate.ps1` از پکیج 0.3.9.

## تأیید

```powershell
curl.exe -s http://127.0.0.1:5116/api/v1/about   # apiContractVersion: 0.3.9.1
```