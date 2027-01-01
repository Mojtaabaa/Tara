# TARA UI/UX Standard

این سند قواعد لازم‌الاجرا برای توسعهٔ Frontend کنسول TARA است. جزئیات توکن‌ها در `DESIGN_TOKENS.md`، معماری در `DESIGN_SYSTEM.md`، API کامپوننت‌ها در `COMPONENT_CATALOG.md` و الگوهای تعاملی در `INTERACTION_PATTERNS.md` آمده‌اند.

## ۱. اصول کلی

- هیچ تغییر UI نباید منطق کسب‌وکار، API Contract، RBAC یا مدل داده را تغییر دهد.
- تجربهٔ کاربر در همهٔ ماژول‌ها باید یکسان باشد: همان عملیات = همان ظاهر، همان Label، همان Icon، همان ترتیب و همان رفتار.
- استفادهٔ مستقیم از رنگ/اندازه Hardcoded در صفحات ممنوع است؛ Token در `design-system` یا CSS Variables استفاده شود.
- از اضافه‌کردن کتابخانهٔ UI جدید بدون تأیید پرهیز شود؛ Vuetify + Remix Icon مبنا هستند.

## ۲. استاندارد صفحات

انواع صفحه: List، Detail، Create، Edit، Dashboard، Settings، Report، Management، Master-Detail.
هر صفحه باید شامل موارد زیر باشد:

1. **Page Header** از Layout/Breadcrumb موجود (`TaraPageHeader`) + عنوان/توضیح در `TaraPageCard` یا Header استاندارد.
2. **Primary Action** حداکثر یکی در محدودهٔ اصلی (ذخیره/ایجاد/تأیید)؛ بقیه Tonal/Outlined/Text.
3. **Loading State** در زمان واکشی (Skeleton/Linear/Progress) بدون پرش Layout.
4. **Empty State** تفکیک‌شده: بدون داده، بدون نتیجهٔ جستجو، بدون نتیجهٔ فیلتر، عدم دسترسی، عدم دسترسی به سرور.
5. **Error State** با پیام کاربرپسند و Retry؛ خطای Field-level نزدیک خود Field.
6. **Responsive**: در موبایل جدول/Wrapper Scroll افقی یا نمای کارتی، فرم‌ها تک‌ستونه، دکمه‌های Footer تمام‌عرض در صورت نیاز؛ هیچ Overflow صفحه ایجاد نشود.
7. **RTL/LTR**: در هر دو زبان fa/en آزمایش شود؛ جهت URLها LTR و ایزوله باشد.

## ۳. دکمه‌ها و Actionها

- در صفحات جدید یا در حال مهاجرت از `TaraActionButton` با `action="save|delete|cancel|refresh|..."` استفاده کنید.
- رنگ عملیات معنا دارد: Primary برای ایجاد/ذخیره/تأیید؛ Secondary/Tonal برای ویرایش/مشاهده/بازگشت؛ Error برای حذف/Reject/عملیات مخرب؛ Warning برای هشدار/غیرفعال‌سازی.
- متن‌های دکمه از Locale و Glossary مرکزی (`actions.*` یا کلید صفحه) بیایند.
- دکمه‌های Icon-only باید `aria-label` و Tooltip داشته باشند (`TaraIconButton`).
- در یک ردیف/فرم بیش از یک Primary نداشته باشید. ترتیب Cancel سپس Confirm در Footer استاندارد است.
- برای عملیات کم‌کاربرد یا Row Actionهای متعدد از `TaraActionMenu` استفاده کنید.

## ۴. فرم‌ها

- Label همیشه نمایش داده می‌شود؛ Placeholder جایگزین Label نیست.
- فیلد اجباری با Rule و Required Marker استاندارد (`TaraFieldLabel/Help`) مشخص شود.
- راهنمای کوتاه با `TaraFieldHelp` (Hover/Focus/Tap/Keyboard) و راهنمای طولانی با Help Text/Persistent Hint یا Section Description ارائه شود؛ اطلاعات ضروری فقط با Hover قابل دسترسی نباشد.
- Validation هم در Field (Rule) و هم در صورت نیاز خلاصهٔ بالای فرم نمایش داده شود؛ داده‌های واردشده هنگام خطا پاک نشوند.
- Submit دکمه Loading/Disabled ضد ارسال چندباره داشته باشد؛ در صورت موفقیت یا خطا وضعیت واضح نمایش داده شود.
- فرم‌های دارای تغییرات ذخیره‌نشده از `useTaraUnsavedChangesGuard` استفاده کنند.
- تاریخ‌ها/زمان‌ها با `TaraDatePicker` و نمایش با `useTaraLocaleFormat` ارسال شوند؛ فرمت عدد/مبلغ/درصد استاندارد باشد.

## ۵. Dialogها

- Form Dialog از `TaraDialog` با `title`، `icon`، `type="form"` و `#actions` استفاده کند.
- Confirm/Delete/Purge/Restore/Warning از `TaraConfirmDialog`؛ در عملیات حساس نام رکورد (`entity-name`) نمایش داده شود؛ Purge نیاز به Checkbox تأیید صریح دارد.
- Escape و کلیک بیرون به‌صورت پیش‌فرض بسته می‌شود مگر `persistent` یا `loading/saving` فعال باشد.
- در موبایل Dialogهای طولانی تمام‌صفحه هستند (`adaptiveFullscreen`).
- Dialog نباید در دو لایه هم‌زمان باز باشد؛ Focus پس از بستن به کنترل فعال برگردد (رفتار پیش‌فرض Vuetify حفظ شود).

## ۶. پیام‌ها و اعلان‌ها

- پیام‌های موقت از `useTaraNotify()` (Success/Error/Warning/Info/Progress) با Host سراسری استفاده کنند؛ `showNotice`های محلی و setTimeoutهای پراکنده حذف/جایگزین شده‌اند.
- پیام‌های پایدار مربوط به Form/Page از `TaraErrorState`/Alert با `role="alert"` یا `role="status"` و `aria-live` استفاده کنند.
- پیام موفقیت کوتاه و مشخص؛ پیام خطا بدون Stack Trace، دارای راهکار و در صورت امکان Retry.
- پیام‌های تکراری با DedupeKey کنترل می‌شوند؛ اعلان‌های مهم تا بسته‌شدن یا اقدام کاربر باقی می‌مانند (Timeout صفر).

## ۷. جدول‌ها و فیلترها

- برای جدول‌های جدید/مهاجرت‌شده از `TaraDataTable` استفاده شود؛ `VTable` خام فقط برای جدول‌های ثابت مقایسه‌ای/گزارش ساده با تأیید در Review مجاز است.
- Header، Toolbar، Search، Filter، Empty State، Loading و Error State باید استاندارد باشند.
- Search از `TaraSearchBox` با Debounce مناسب (پیش‌فرض ۲۵۰ms) و Clearable؛ فیلترهای فعال و تعداد نتایج نمایش داده شوند؛ «پاک‌کردن فیلترها» با Action `reset`.
- Row Actionها با `TaraActionMenu` و ترتیب/آیکون یکسان؛ عملیات مخرب با رنگ Error و Confirm.
- Pagination با `TaraPagination`؛ وضعیت Filter/Page در صورت امکان هنگام بازگشت حفظ شود.

## ۸. واژگان، وضعیت و آیکون

- واژگان از `UI_TERMINOLOGY.md` و کلیدهای `actions/status/common` پیروی کنند.
- وضعیت‌ها با `TaraStatusBadge` و نگاشت `design-system/status.ts` نمایش داده شوند؛ رنگ تنها علامت وضعیت نباشد (متن + آیکون).
- آیکون‌ها فقط Remix؛ نگاشت عملیات در `design-system/icons.ts`.
- آیکون‌های جهت‌دار در RTL/LTR با Utility/Flip استاندارد نمایش داده شوند.

## ۹. دسترسی و مدیریت مجوز

- کنترل دسترسی Frontend مکمل Backend است و جایگزین آن نیست.
- عملیات غیرمجاز یا مخفی شود یا با `TaraPermissionGuard`/پیام روشن غیرفعال/ممنوع اعلام شود؛ اطلاعات حساس افشا نشود.
- صفحهٔ `/design-system` فقط برای Admin در دسترس است.

## ۱۰. تعریف انجام (Frontend DoD)

1. Build و Typecheck موفق.
2. استفاده از Tokens و کامپوننت‌های مشترک به‌جای الگوهای تکراری.
3. بررسی RTL/LTR و Responsive در ۳۹۰px و دسکتاپ.
4. بررسی Keyboard، Focus و Live Region برای اعلان‌ها.
5. بررسی Loading/Empty/Error State و جلوگیری از Submit تکراری.
6. حفظ API/Logic/RBAC و تست Regression در حد امکان.
7. ثبت استثناها در `IMPLEMENTATION_REPORT.md` یا `MIGRATION_PLAN.md`.
