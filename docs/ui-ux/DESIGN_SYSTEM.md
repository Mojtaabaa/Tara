# TARA Design System

## ۱. معماری

```text
src/TARA.Console/src/
├── design-system/
│   ├── tokens/          # colors.ts، typography.ts، metrics.ts، index.ts
│   ├── theme.ts         # ساخت ThemeDefinitionهای Vuetify از Tokens
│   ├── actions.ts       # Action Map و نوع ActionMenuItem
│   ├── icons.ts         # Icon Map عملیات و وضعیت‌ها
│   └── status.ts        # نگاشت وضعیت ماژول‌ها به Semantic Status
├── assets/styles/
│   ├── tokens.scss      # CSS Variables و Aliasهای Semantic
│   └── styles.scss      # Global a11y، responsive table، notify host
├── components/tara/     # کامپوننت‌های مشترک TARA
└── pages/               # صفحات Core و Links
```

## ۲. تصمیم‌های معماری

- **Vuetify 3.10** کتابخانهٔ UI اصلی است؛ کتابخانهٔ جدیدی اضافه نمی‌شود.
- **Remix Icon** مجموعهٔ آیکون اصلی است (Aliasهای SVG ووتیفای برای Checkbox/Radio استثنای فنی هستند).
- **Theme**: `plugins/vuetify/theme.ts` فقط Re-export از `design-system/theme.ts` است؛ تغییر رنگ/تم از یک نقطه انجام می‌شود.
- **Action Map مرکزی**: `design-system/actions.ts` تعیین می‌کند هر Action چه Variant/Color/Icon/Label استانداردی دارد. صفحات نباید رنگ/ظاهر Actionها را سلیقه‌ای تعیین کنند.
- **Status Map مرکزی**: `design-system/status.ts` وضعیت‌های اختصاصی ماژول‌ها را به Tones استاندارد (`success`, `warning`, `error`, `info`, `neutral`) نگاشت می‌کند؛ معنای واقعی وضعیت‌ها حفظ می‌شود.
- **کامپوننت مشترک فقط در صورت وجود رفتار/ساختار تکرارشونده** ساخته می‌شود؛ برای VTextField/VSelect/VSwitch ووتیفای Wrapper ساخته نمی‌شود و استاندارد از طریق Defaults + `TaraFieldLabel/Help` + `TaraFormSection` اعمال می‌شود.

## ۳. Theme Management

- تم‌های موجود: `light`, `dark`, `system` با ذخیره در Cookie و همگام‌سازی `html[data-theme]` (بدون تغییر در رفتار فعلی).
- تم‌های آینده با افزودن Object جدید در `design-system/theme.ts` و Tokens رنگ امکان‌پذیر است؛ نیازی به تغییر صفحات نیست.
- کنتراست Primary در هر دو تم مستند است: Light `#0F766E` روی سفید ۵٫۴۷:۱؛ Dark `#2DD4BF` روی `#15324A` ۷٫۱۱:۱.

## ۴. Component Standards

- **Buttons**: در صفحات جدید/مهاجرت‌شده از `TaraActionButton` با `action` استفاده شود؛ برای دکمه‌های آیکونی `TaraIconButton` با `ariaLabel` اجباری است. `TaraBtnSave/Cancel/Danger/Secondary/Tonal` به‌عنوان Wrapper سازگاری روی `TaraActionButton` باقی مانده‌اند.
- **Dialogs**: `TaraDialog` با `title`, `icon`, `type`, `#actions` ساختار استاندارد Header/Body/Footer را می‌سازد و رفتار Fullscreen در موبایل، Close Label و Focus/Labeling را پوشش می‌دهد. `TaraConfirmDialog` برای Confirm/Delete/Purge/Restore/Warning/Bulk استفاده می‌شود.
- **Notifications**: `useTaraNotify()` + `TaraNotifyHost` (در `App.vue` سراسری) با Queue، Dedupe، Timeout قابل تنظیم، Retry/action و Live Region. Alerts فقط برای پیام‌های پایدار Inline می‌مانند.
- **Fields**: `TaraFieldLabel` برای Label + Help، `TaraFieldHelp` برای Tooltip کوتاه (Hover/Focus/Tap/Keyboard)، `TaraFormSection` برای گروه‌بندی، `TaraFormActions` برای Footer فرم، `TaraDatePicker` برای تاریخ شمسی/میلادی.
- **Tables/Filters**: `TaraDataTable` روی VDataTable با States و Empty State استاندارد؛ `TaraActionMenu` برای Row Actionها؛ `TaraSearchBox` با Debounce؛ `TaraPagination` مشترک.
- **States**: `TaraLoadingState` (Spinner/Inline/Skeleton)، `TaraEmptyState` (`empty|no-results|filtered|forbidden|unavailable`)، `TaraErrorState` با Retry، `TaraStatusBadge` برای وضعیت‌ها.
- **Form Guard**: `useTaraUnsavedChangesGuard(dirty)` + `TaraUnsavedChangesHost` سراسری در `App.vue`.

## ۵. Interaction Standards

- در هر محدوده حداکثر یک عملیات Primary؛ عملیات فرعی Tonal/Outlined/Text؛ عملیات مخرب Error و در صورت نیاز Confirm با نام رکورد.
- ترتیب استاندارد Dialog/Form Actions: Cancel/Secondary سپس Confirm/Primary (در RTL/LTR با `TaraDialogActions`/`TaraFormActions`).
- Submit فرم‌ها همیشه Loading/Disabled ضد ارسال چندباره دارد.
- پیام‌های موفقیت کوتاه، خطاها دارای راهکار/Retry و فاقد Stack Trace یا اطلاعات حساس هستند.
- عملیات کم‌کاربرد در `TaraActionMenu` قرار می‌گیرد.

## ۶. Accessibility و RTL/LTR

- هدف WCAG 2.2 AA؛ Focus Visible سراسری، Skip-link، Reduced Motion، ARIA Label برای Icon-only، Live Region برای اعلان‌ها، Label برای فیلدها، عدم اتکای صرف به رنگ.
- استفاده از Logical Properties؛ ESLint کلاس‌های `ml/mr/pl/pr` را منع می‌کند و Stylelint با `liberty/use-logical-spec` بررسی می‌کند. URLها/شناسه‌ها با `TaraLtrText` یا `dir="ltr"` نمایش داده می‌شوند.
- تاریخ‌ها/اعداد با `useTaraLocaleFormat` و `TaraDatePicker` مطابق زبان و تقویم (Jalali برای `fa` با ارقام فارسی، Gregorian برای `en`) هستند.

## ۷. Exceptionها

- QR Black/White برای خوانایی فنی مجاز است.
- Layoutهای Blank برای Login، OIDC Callback، Error عمومی و صفحهٔ خطا استثنای مستند هستند.
- نام‌های فنی UTM (`utm_source` و…) و شناسه‌های سیستمی ترجمه نمی‌شوند.
- کامپوننت‌های Legacy قالب در `components/dialogs/` هنوز حذف نشده‌اند و در Catalog رسمی استفاده نمی‌شوند؛ حذف آن‌ها نیاز به تأیید جداگانه دارد.
- `globalThis.prompt` در برخی ویرایش‌های TLS دامنه هنوز باقی مانده و کاندید تبدیل به Dialog در فاز بعد است.

## ۸. Component Catalog

صفحهٔ داخلی `pages/design-system.vue` در مسیر `/design-system` با محافظت `requiresAdmin` در Router Guard قرار دارد و نمونهٔ Tokens، دکمه‌ها، وضعیت‌ها، فرم‌ها، States، Dialogها و جدول را نمایش می‌دهد. برای کاربران عادی قابل دسترسی نیست.
