# TARA sandbox — پیکربندی پایدار

هنگام **به‌روزرسانی** باینری‌ها، فقط فولدرهای برنامه (مثلاً `TARA.Proxy.Host/`, `TARA.Management.API/`) را جایگزین کنید و **`sandbox/` را حذف یا بازنویسی نکنید**.

## ساختار

```text
sandbox/
  TARA.Proxy.Host/          appsettings.json + appsettings.{Environment}.json
  TARA.Management.API/      appsettings.json + appsettings.{Environment}.json
```

## متغیر محیطی (اختیاری)

| متغیر | معنی |
|--------|------|
| `TARA_SANDBOX_ROOT` | مسیر کامل ریشهٔ `sandbox` (پیش‌فرض: جستجو از مسیر اجرا یا `../sandbox`) |
| `TARA_CONFIG_OVERRIDE` | یک فایل JSON اضافی (تست/موقت) |

## نصب نمونه (Windows)

```text
C:\inetpub\Tara\
  TARA.Proxy.Host\         ← باینری‌های جدید در هر آپدیت
  TARA.Management.API\
  sandbox\                 ← حفظ شود
```

جزئیات در `public/guide/tara-technical-guide.html` (کنسول) و `docs/Development/sandbox-configuration.md`.

**v0.3.4:** کلیدهای نمونه در `TARA.Management.API/appsettings.*` — `Tara:Analytics` (تاریخچه نمودار)، `Tara:Integrations:RabbitMq`، `Tara:Oidc`.