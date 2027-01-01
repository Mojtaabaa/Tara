# TARA UI/UX Code Review Checklist

## Design System و Tokens
- [ ] رنگ/فاصله/سایه/اندازه در صفحه به‌صورت Hardcoded تعریف نشده و از Token/CSS Variable یا کلاس Semantic استفاده شده است.
- [ ] Actionها از `TaraActionButton`/Action Map استفاده می‌کنند؛ رنگ و Variant سلیقه‌ای نیست.
- [ ] Iconها از Remix Icon و Mapping مرکزی هستند؛ آیکون عملیات یکسان با بقیهٔ ماژول‌ها هماهنگ است.
- [ ] وضعیت‌ها با `TaraStatusBadge` و Tone استاندارد نمایش داده می‌شوند (متن + آیکون، نه فقط رنگ).

## دکمه‌ها و Dialogها
- [ ] حداکثر یک Primary در هر محدوده؛ ترتیب Cancel سپس Confirm در Footer رعایت شده است.
- [ ] عملیات مخرب با Error/Confirm و در صورت حساسیت نام رکورد + Checkbox Purge دارند.
- [ ] Dialog ساخت‌یافته از `TaraDialog`/`TaraConfirmDialog` با Title/Actions/Focus/Fullscreen موبایل استفاده می‌کند.
- [ ] عملیات Icon-only دارای `aria-label` و Tooltip است.

## فرم‌ها و اعتبارسنجی
- [ ] هر فیلد Label دارد؛ Placeholder جایگزین Label نیست.
- [ ] فیلدهای اجباری و راهنمای کوتاه/طولانی مشخص هستند (`TaraFieldLabel/Help`).
- [ ] Validation هم در Field و هم در خلاصهٔ فرم (در صورت نیاز) دیده می‌شود؛ داده هنگام خطا حفظ می‌شود.
- [ ] Submit در برابر ارسال چندباره محافظت شده و Loading/Disabled دارد.
- [ ] فرم‌های دارای تغییر ذخیره‌نشده از `useTaraUnsavedChangesGuard` استفاده می‌کنند.
- [ ] تاریخ/عدد/درصد با فرمت و تقویم زبان انتخابی (`fa` شمسی، `en` میلادی) نمایش داده می‌شوند.

## جدول‌ها و فیلترها
- [ ] جدول‌های داده‌ای از `TaraDataTable` یا الگوی مصوب استفاده می‌کنند.
- [ ] Search با `TaraSearchBox` و Debounce مناسب؛ Clear Filters و نمایش تعداد نتایج وجود دارد.
- [ ] Empty/No-Result/Loading/Error State پوشش داده شده است.
- [ ] Row Actionها با `TaraActionMenu`/ترتیب یکسان هستند؛ Pagination استاندارد است.
- [ ] در موبایل/تبلت Overflow صفحه ایجاد نمی‌شود.

## پیام‌ها و خطاها
- [ ] پیام‌های موقت از `useTaraNotify` استفاده می‌کنند (نه setTimeout محلی/Alert پراکنده).
- [ ] خطاها کاربرپسند هستند و Stack Trace/Token/اطلاعات حساس نمایش داده نمی‌شود.
- [ ] Live Region (`role=alert/status` و `aria-live`) برای پیام‌های مهم تنظیم شده است.
- [ ] Retry/راهکار در خطاهای قابل‌بازیابی وجود دارد.

## دسترس‌پذیری و RTL/LTR
- [ ] پیمایش کامل با کیبورد ممکن است و Focus Visible است.
- [ ] اهداف لمسی در موبایل حداقل ۴۴px هستند (یا Padding معادل).
- [ ] از کلاس‌های فیزیکی `ml/mr/pl/pr` استفاده نشده؛ Logical Properties/Utilityهای `ms/me/ps/pe` به‌کار رفته‌اند.
- [ ] URL/شناسه در RTL ایزوله (`dir="ltr"`/`TaraLtrText`) است.
- [ ] تست در هر دو زبان fa/en و تم Light/Dark انجام شده است.

## مجوزها و منطق
- [ ] منطق کسب‌وکار/API/مدل داده/RBAC تغییر غیرمجاز ندارد.
- [ ] عملیات غیرمجاز مخفی/غیرفعال یا با پیام روشن بدون افشای اطلاعات است؛ کنترل Backend حفظ شده است.
- [ ] صفحهٔ `/design-system` فقط برای Admin قابل دسترسی است.

## کیفیت و تست
- [ ] `npm run typecheck` و `npm run build` موفق‌اند.
- [ ] Console خطای جدیدی ندارد.
- [ ] E2E/تست مرتبط در صورت امکان اجرا شده و نتیجه واقعی ثبت شده است.
- [ ] استثناها (در صورت وجود) با دلیل در `IMPLEMENTATION_REPORT.md` یا `MIGRATION_PLAN.md` ثبت شده‌اند.
