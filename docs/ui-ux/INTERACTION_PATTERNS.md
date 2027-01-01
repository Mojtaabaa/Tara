# TARA Interaction Patterns

## ۱. Actionها و سلسله‌مراتب

| مفهوم | Action استاندارد | Variant/Color | Icon (Remix) |
|---|---|---|---|
| ایجاد/افزودن | `create`/`add` | Elevated/Primary | `ri-add-line` |
| ذخیره/ثبت | `save`/`submit` | Elevated/Primary | `ri-save-3-line` / `ri-send-plane-line` |
| تأیید | `confirm` | Elevated/Primary | `ri-check-line` |
| ویرایش | `edit` | Tonal/Primary | `ri-pencil-line` |
| مشاهده | `view` | Text/Primary | `ri-eye-line` |
| حذف | `delete` | Elevated/Error | `ri-delete-bin-6-line` |
| حذف دائمی | `purge` | Elevated/Error | `ri-delete-bin-7-line` |
| انصراف/بستن | `cancel`/`close` | Text/Secondary | `ri-close-line` |
| بازگشت | `back` | Text/Secondary | `ri-arrow-right-line` (RTL Flip) |
| رد | `reject` | Outlined/Error | `ri-close-circle-line` |
| بازیابی | `restore` | Tonal/Success | `ri-restart-line` |
| فعال/غیرفعال | `enable`/`disable` | Tonal/Success/Warning | `ri-toggle-line` |
| جستجو | `search` | Tonal/Primary | `ri-search-line` |
| پاک‌کردن فیلتر | `reset` | Text/Secondary | `ri-filter-off-line` |
| دانلود/خروجی | `download`/`export` | Tonal/Primary | `ri-download-2-line` |
| بارگذاری/ورود | `upload`/`import` | Tonal/Primary | `ri-upload-2-line` |
| تازه‌سازی | `refresh` | Tonal/Primary | `ri-refresh-line` |
| چاپ | `print` | Tonal/Primary | `ri-printer-line` |
| کپی | `copy` | Text/Secondary | `ri-file-copy-line` |
| تلاش مجدد | `retry` | Outlined/Primary | `ri-restart-line` |

- در یک Action Bar یک Primary کافی است. در Dialog/Form Footer: Cancel/Secondary و سپس Confirm/Primary (`TaraDialogActions`/`TaraFormActions`).
- برای ردیف‌های جدول با بیش از دو عملیات یا عملیات مخرب/کم‌کاربرد از `TaraActionMenu` استفاده کنید؛ ردیف‌های ساده می‌توانند Text Buttonهای محدود داشته باشند.
- دکمهٔ Icon-only فقط با `TaraIconButton` (الزام `ariaLabel`) استفاده شود.

## ۲. تأییدیه‌ها

| موقعیت | الگو | الزامات |
|---|---|---|
| حذف/بازیابی/بایگانی | `TaraConfirmDialog` | نمایش نام رکورد (`entity-name`)؛ پیامد ذکر شود |
| حذف دائمی (Purge) | `TaraConfirmDialog` با `ack-required` | Checkbox تأیید صریح؛ دکمه تا تیک غیرفعال |
| Bulk Action | `TaraConfirmDialog` | تعداد رکوردها + پیامد + Loading |
| خروج با تغییرات ذخیره‌نشده | `TaraUnsavedChangesHost` / `useTaraUnsavedChangesGuard` | تصمیم ماندن/خروج؛ حفظ داده تا تصمیم |
| عملیات کم‌خطر قابل بازگشت | بدون Confirm اضافه | نمایش موفقیت با Notification |

## ۳. اعلان‌ها

- `useTaraNotify().success/warning/info/error/progress` برای پیام‌های موقت.
- خطا: `timeout=8000`، `role=alert`، امکان `action` برای Retry؛ بدون Stack Trace یا جزئیات حساس.
- موفقیت: کوتاه و مشخص (۴۵۰۰ms) با Dedupe برای جلوگیری از پیام تکراری.
- Progress با `timeout=0` تا اتمام کار؛ در پایان به Success/Error تبدیل شود.
- Alerts پایدار داخل فرم/صفحه با `role="alert"` یا `role="status"` و `aria-live` مناسب (نمونه: `LinkForm`, `login`, `links/list`).

## ۴. فرم‌ها

- ساختار: `TaraFormSection` برای گروه‌بندی؛ `VTextField`/`VSelect`/`TaraDatePicker` با Label؛ `TaraFieldLabel` + `TaraFieldHelp` برای راهنمای ضروری.
- `useTaraFieldRules` برای قواعد مشترک (`required`, `maxLength`, `resourceId`, `absoluteHttpUrl`, ...).
- Submit: بررسی `VForm.validate()` (یا Ruleهای Field-level)، نمایش خلاصهٔ خطا، Disabled/Loading دکمه در حین ارسال، جلوگیری از درخواست تکراری.
- پس از موفقیت: پیام/Notification و انتقال منطقی یا بازخوانی داده؛ پس از خطا: حفظ داده و نمایش راهکار.
- فرم‌های Create/Edit دارای Guard تغییرات ذخیره‌نشده (نمونه `LinkForm`).

## ۵. جدول‌ها، جستجو و فیلتر

- `TaraDataTable` برای جدول‌های داده‌ای؛ `TaraSearchBox` با Debounce ۲۵۰ms پیش‌فرض (در صورت وجود Debounce در Logic صفحه می‌توان `debounce-ms=0` داد).
- نمایش تعداد نتایج و فیلترهای فعال؛ دکمهٔ Reset با `action="reset"`.
- Empty State تفکیک‌شده: `empty` / `no-results` / `filtered` / `forbidden` / `unavailable`.
- Pagination با `TaraPagination`؛ در صورت امکان حفظ Page/Filter/Sort هنگام بازگشت (مثلاً Query String/Store).
- Row Selection + Bulk Action با نوار/دکمه‌های روشن و Disabled هنگام نبود انتخاب.

## ۶. Loading / Empty / Error

- Loading اولیهٔ بخش: `TaraLoadingState variant="skeleton"` یا `VCard :loading`؛ دکمهٔ در حال اجرا: `:loading` (ضد ارسال تکراری).
- Empty State همیشه پیام روشن + در صورت امکان CTA دارد.
- Error State همیشه پیام کاربرپسند و در صورت امکان Retry دارد؛ خطاهای Field-level کنار Field می‌مانند.

## ۷. ناوبری و حفظ وضعیت

- Breadcrumb و عنوان صفحه از `TaraPageHeader`/`useTaraBreadcrumbs`؛ عنوان صفحات Links در Locale موجود است و آیکون‌های Core از `taraRouteIcons` می‌آیند.
- صفحهٔ `/design-system` فقط برای Admin؛ در صورت عدم دسترسی، هدایت به خانه بدون افشای محتوا.
- در بازگشت به لیست‌ها، وضعیت فیلتر/صفحه در حد امکان حفظ شود (در صفحهٔ `links/list` فعلاً فیلتر/صفحه در State محلی است و حفظ کامل آن در Migration آینده باقی مانده است).

## ۸. Keyboard، Focus و Reduced Motion

- Focus Ring سراسری با `:focus-visible` (۲px، Offset ۲px)؛ Skip-link به `#main-content`.
- Dialogها با `TaraDialog`/`TaraConfirmDialog` و مدیریت Focus ووتیفای؛ `Escape`/کلیک بیرون به‌جز در `persistent`/Loading.
- Tooltipهای `TaraFieldHelp` و `TaraIconButton` با Focus/Tap قابل دسترسی‌اند.
- انیمیشن‌ها با `prefers-reduced-motion` غیرفعال/کوتاه می‌شوند.
