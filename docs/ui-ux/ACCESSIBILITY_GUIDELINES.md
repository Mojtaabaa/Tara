# TARA Accessibility Guidelines

هدف: رعایت WCAG 2.2 سطح AA تا حد امکان در کنسول مدیریت (فارسی RTL و انگلیسی LTR، Light/Dark).

## ۱. وضعیت پیاده‌سازی‌شده

- **Focus Visible:** قاعدهٔ سراسری `:focus-visible` با Outline ۲px و Offset ۲px در `styles.scss`.
- **Skip Link:** لینک «رفتن به محتوای اصلی» در `App.vue` و `#main-content` در Layoutها.
- **Reduced Motion:** غیرفعال/کوتاه‌سازی انیمیشن‌ها در `@media (prefers-reduced-motion: reduce)`.
- **Icon-only:** `TaraIconButton` الزام `ariaLabel` و Tooltip دارد؛ ۱۱ مورد قدیمی فاقد Label در کد Legacy/EditT Tools شناسایی و در گزارش Audit ثبت شده‌اند.
- **Live Regions:** `TaraNotifyHost` برای Error `role="alert"`/`aria-live="assertive"` و برای بقیه `role="status"`/`aria-live="polite"` دارد؛ `TaraErrorState` با `role="alert"`؛ فرم‌ها/LinkForm/Login دارای `role` مناسب هستند.
- **Field Help:** `TaraFieldHelp` با `open-on-click` و `open-on-focus` و `role="button"`/`tabindex="0"`/`aria-label` قابل دسترسی با کیبورد و لمس است.
- **Dialog:** `TaraDialog` دارای `aria-labelledby` برای Title و Close Button با `aria-label` است؛ Focus Management پیش‌فرض Vuetify حفظ شده است.
- **Date:** `TaraDatePicker` با Label، Input، تقویم و دکمه‌های دارای `aria-label`/Tooltip.
- **RTL/LTR:** ESLint کلاس‌های فیزیکی `ml/mr/pl/pr` را در Template منع می‌کند؛ Stylelint قاعدهٔ `liberty/use-logical-spec` را فعال دارد؛ `TaraLtrText` برای URL/شناسه.
- **Vuetify Locale:** `fa`/`en` و `VLocaleProvider :rtl` با زبان همگام‌اند.

## ۲. استانداردهای اجباری برای توسعه

### رنگ و کنتراست
- متن اصلی/پس‌زمینه حداقل ۴٫۵:۱ (متن بزرگ ۳:۱)؛ برای Primary در هر دو تم مقدار AA رعایت شده و تغییر رنگ باید با تست کنتراست باشد.
- وضعیت‌ها فقط با رنگ نمایش داده نشوند؛ متن + آیکون (TaraStatusBadge) الزامی است.
- از Color به‌عنوان تنها نشانگر خطای فرم استفاده نشود؛ پیام متنی Validation هم نمایش داده شود.

### Keyboard و Focus
- همهٔ عملیات با Tab/Shift+Tab/Enter/Space/Escape قابل انجام باشند.
- Focus Ring حذف نشود مگر جایگزین واضح‌تر تعریف شود.
- Dialogها Focus را در خود نگه دارند و بعد از بستن به Trigger برگردند.
- Tooltipها با Focus/Tap هم باز شوند (نه فقط Hover).

### نام‌های دسترس‌پذیر
- دکمه‌های آیکونی `aria-label` الزامی (از `TaraIconButton` استفاده کنید).
- فرم‌ها Label دارند؛ Placeholder جایگزین Label نیست.
- جدول‌ها Header با `scope="col"` و در صورت نیاز `aria-label` دارند.

### Live Region و پیام‌ها
- پیام موفقیت/اطلاع‌رسانی: `role="status"` و `aria-live="polite"`.
- خطا: `role="alert"` و در صورت لزوم `aria-live="assertive"`.
- Stack Trace، Token، Connection String یا جزئیات حساس هرگز در UI نمایش داده نشود.

### اهداف لمسی و Responsive
- حداقل هدف لمسی در موبایل ۴۴px (کنترل‌های Footer فرم‌ها در موبایل ۴۴px؛ دکمه‌های اصلی حداقل ۴۰px در دسکتاپ).
- در Zoom 200% و عرض ۳۲۰/۳۹۰/۷۶۸px بررسی شود؛ محتوای ضروری حذف نشود.

### حرکت
- Transitionها کوتاه و با `prefers-reduced-motion` سازگار باشند؛ از انیمیشن‌های اجباری/طولانی پرهیز شود.

## ۳. چک‌لیست تست دسترس‌پذیری

1. پیمایش کامل صفحه با کیبورد (بدون Trap ناخواسته).
2. بررسی Focus Visible روی تمام کنترل‌ها و Iconها.
3. باز/بسته کردن Dialog با Keyboard و بررسی بازگشت Focus.
4. Screen Reader: نام دکمه‌ها، Label فرم‌ها، جدول‌ها و Live Regionها.
5. بررسی کنتراست در Light/Dark.
6. بررسی Zoom 200% و موبایل ۳۹۰px.
7. بررسی RTL/LTR و ترکیب متن فارسی/انگلیسی.
8. بررسی حالت‌های Loading/Empty/Error و پیام‌های خطا.

## ۴. ابزارها و تست

- Typecheck و Build بخشی از QA است.
- Playwright موجود (`e2e/`) برای سناریوهای واقعی استفاده می‌شود؛ Screenshotها در `artifacts/TARA-Link-E2E` ذخیره می‌شوند.
- Axe/Visual Regression در صورت وجود زیرساخت یا تأیید افزودن ابزار در فاز بعد قابل اضافه‌شدن است.
