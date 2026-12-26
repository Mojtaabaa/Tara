# راهنماهای کاربری TARA (اپراتور کنسول)

نسخهٔ هم‌تراز با کنسول **v0.3.8** — ۲۶ دسامبر ۲۰۲۶.

**مدل موجودیت‌ها (محیط، کلاستر، مسیر، نود):** در راهنمای HTML بخش `#entity-model` · تصاویر: [`/guide/images/README-IMAGES.md`](/guide/images/README-IMAGES.md)

این پوشه برای **چاپ، PDF و اشتراک داخلی** است. نسخهٔ تعاملی داخل محصول:

- کنسول → **راهنمای کاربری** → `/guide/tara-user-guide.html`

## خلاصهٔ قابلیت‌های Admin (موج ۱–۳ + UX v0.3.8)

| موضوع | کجا در کنسول |
|--------|----------------|
| نوار محیط (انتخاب / ویرایش / حذف) | بالای صفحات عملیاتی |
| راهنمای صفحه (پنل جمع‌شونده) | زیر نوار محیط در بسیاری از صفحات |
| چک‌لیست Go-Live بعد از نصب | خانه |
| بنر راه‌اندازی analytics | خانه، تحلیل و SLA |
| مقایسه نسخه و Rollback | پیکربندی → نسخه‌ها |
| خروجی GitOps | پیکربندی (نسخهٔ فعال لازم است) |
| Validate فقط روی دادهٔ محیط | پیکربندی / کلاسترها — مسیر seed در پایگاه |
| سیاست کاناری (فرم + فهرست) | انتشار و کاناری |
| فیلتر و جستجوی فعالیت‌ها | فعالیت‌ها |
| خطاها با breadcrumb | خطاها |
| الگوهای نگهداری | نگهداری |
| SLA سراسری / هر محیط + وب‌هوک | منوی کاربر → تنظیمات |

## فهرست

| سند | مخاطب | توضیح |
|-----|--------|--------|
| [scenario-customer-viannacloud.md](scenario-customer-viannacloud.md) | Admin / اپراتور پیکربندی | سناریوی کامل `customer.viannacloud.ir` و چند سرور |
| [viewer-console-guide.md](viewer-console-guide.md) | Viewer | فقط مشاهده و گزارش — بدون Publish |

## ساخت PDF (اختیاری)

از ریشهٔ repository:

```powershell
cd C:\Projects\Tara\docs\UserGuide
pandoc scenario-customer-viannacloud.md -o scenario-customer-viannacloud.pdf --css=../Markdown/rtl.css -V lang=fa
pandoc viewer-console-guide.md -o viewer-console-guide.pdf --css=../Markdown/rtl.css -V lang=fa
```

اگر `pandoc` نصب نیست، فایل‌های Markdown را در Word یا VS Code با پیش‌نمایش RTL باز کنید.