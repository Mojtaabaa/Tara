# TARA Component Catalog

صفحهٔ نمایش داخلی: `/design-system` (فقط Admin؛ در صورت دسترسی نداشتن، Router Guard به خانه هدایت می‌کند). پیاده‌سازی: `src/TARA.Console/src/pages/design-system.vue`.

## ۱. کامپوننت‌های جدید یا تکمیل‌شده

### `TaraActionButton.vue`
- **مسیر:** `src/TARA.Console/src/components/tara/TaraActionButton.vue`
- **نقش:** دکمهٔ استاندارد بر اساس Action Map مرکزی.
- **Props اصلی:** `action` (کلید `design-system/actions.ts`)، `variant`/`color`/`icon` (Override محدود)، `noIcon`، `hideLabel`، `tooltip`، `size`، `loading`، `disabled`، `block`، `label`.
- **الگو:**
```vue
<TaraActionButton action="save" :loading="saving" @click="save">ذخیره</TaraActionButton>
<TaraActionButton action="delete" :loading="busy" data-testid="confirm-action">حذف</TaraActionButton>
<TaraActionButton action="refresh" variant="tonal" @click="load" />
```
- **نکته:** در صورت نبود Slot، Label از `actions.*` می‌آید؛ Dropdown/Icons با `hideLabel` و Tooltip نام دسترس‌پذیر می‌گیرند.

### `TaraIconButton.vue`
- Props: `icon`, `ariaLabel` (الزامی)، `tooltip?`, `size`, `color`, `variant`, `disabled`, `loading`.
- همیشه Tooltip و `aria-label`/`title` دارد.

### `TaraDialog.vue` (تکمیل‌شده)
- سازگار با استفادهٔ قبلی (Slot خام) و حالت ساخت‌یافته با `title`, `subtitle`, `icon`, `type` (`form|info|warning|danger|success`), `showClose`, `closeLabel`, `#actions`, `#header`.
- ویژگی‌ها: Scrollable، Fullscreen موبایل (`adaptiveFullscreen`)، `z-index` از Token، `aria-labelledby`، Close Button استاندارد.

### `TaraConfirmDialog.vue`
- Props: `modelValue`, `title`, `message`, `entityName`, `confirmLabel`, `cancelLabel`, `action` (`confirm|delete|purge|restore|warning|archive|reject`)، `loading`, `icon`, `ackLabel`, `ackRequired`.
- Emits: `confirm`, `cancel`.
- برای عملیات Purge/Delete حساس از `entityName` و `ackRequired` استفاده کنید.

### `TaraNotifyHost.vue` + `useTaraNotify.ts`
- Host در `App.vue` سراسری است.
- API: `success`, `error`, `warning`, `info`, `progress`, `dismiss`, `clear`.
- گزینه‌ها: `title`, `timeout`, `dismissible`, `action` (برای Retry)، `dedupeKey`.
- Queue/Dedupe دارد؛ Error به‌صورت `role="alert"` و بقیه `role="status"`.

### `TaraStatusBadge.vue` + `design-system/status.ts`
- Props: `status`, `label?` (برای ترجمهٔ اختصاصی ماژول)، `size`, `showIcon`.
- Mapping مرکزی: Active/Enabled/Healthy/Online/Published/... → success؛ Pending/Draining/Degraded/... → warning؛ Failed/Unhealthy/Offline/Rejected/Expired → error؛ Disabled/Inactive/Cancelled/Archived → neutral.
- برای برچسب‌های دامنه‌ای، `label` را از Locale همان ماژول بدهید تا معنای واقعی حفظ شود.

### `TaraDataTable.vue`
- Wrapper استاندارد روی VDataTable با `headers`, `items`, `loading`, `error`, `emptyTitle`, `emptyDescription`, `emptyIcon`, `emptyVariant`, `mobile`, `density`, `itemValue`, `itemsPerPage`, `hideDefaultFooter`.
- از Slotهای VDataTable (`#item.*`) پشتیبانی می‌کند؛ Empty/Error State استاندارد و Wrapper Scroll افقی دارد.
- Emit `retry` برای Error State.

### `TaraActionMenu.vue`
- Props: `items: TaraActionMenuItem[]` (`title`, `icon?`, `danger?`, `disabled?`, `loading?`, `divider?`, `testId?`, `onClick?`, `to?`)، `ariaLabel`, `icon`, `disabled`, `loading`, `size`.
- `$attrs` روی دکمهٔ Activator اعمال می‌شود (مثلاً `data-testid`).

### `TaraEmptyState.vue` (تکمیل‌شده)
- Props: `icon`, `title`, `description`, `variant: empty|no-results|filtered|forbidden|unavailable`, Slot `action`.
- `role="status"` دارد؛ برای عدم دسترسی/نتیجهٔ فیلتر متن و آیکون مناسب.

### `TaraLoadingState.vue`
- `variant: spinner|skeleton|inline` با `label`، `height` و `aria-busy`.

### `TaraErrorState.vue`
- Props: `title?`, `message`, `retryLabel?`, `showRetry`, `compact`; Emit `retry`; `role="alert"`.

### `TaraFormSection.vue` / `TaraFormActions.vue`
- `TaraFormSection`: `title`, `subtitle`, `divider`؛ گروه‌بندی استاندارد بخش‌های فرم.
- `TaraFormActions`: Footer با ترتیب/چیدمان Responsive و دکمه‌های تمام‌عرض در موبایل.

### `TaraSearchBox.vue`
- Props: `modelValue`, `label?`, `placeholder?`, `debounceMs` (پیش‌فرض ۲۵۰)، `loading`, `disabled`; Clearable و آیکون جستجو؛ `$attrs` روی VTextField (از جمله `data-testid`).

### `TaraFilterBar.vue`
- Props: `activeFilters?: string[]`, `showReset`; Slot پیش‌فرض و `reset`؛ Emit `clear`.

### `TaraPermissionGuard.vue`
- Props: `allowed`, `loading?`, `message?`, `testId?`; Slot اصلی و `forbidden`.
- هنگام Loading از `TaraLoadingState` و هنگام عدم دسترسی از Alert استاندارد استفاده می‌کند.

### `TaraLtrText.vue`
- نمایش ایزولهٔ LTR برای URL/شناسه/کد؛ `$attrs` منتقل می‌شود.

### `useTaraUnsavedChangesGuard` + `TaraUnsavedChangesHost.vue`
- `useTaraUnsavedChangesGuard(dirtyRef)` در Setup فرم صدا زده می‌شود؛ Route Leave و `beforeunload` را کنترل و Dialog استاندارد را نمایش می‌دهد.
- در `LinkForm.vue` پیاده‌سازی نمونه وجود دارد.

## ۲. کامپوننت‌های قبلی که حفظ/تکمیل شده‌اند

- `TaraPageCard.vue`: کارت صفحه با Title/Subtitle/Actions/Loading.
- `TaraPageHeader.vue`: Breadcrumb، عنوان و Quick Nav.
- `TaraFieldLabel.vue` + `TaraFieldHelp.vue`: Label و راهنمای Tooltip با دسترسی Keyboard/Tap.
- `TaraDatePicker.vue`: تقویم شمسی/میلادی با ارقام محلی (حفظ کامل رفتار قبلی).
- `TaraPagination.vue`: صفحه‌بندی با Tooltip و ARIA.
- `TaraBtnSave/Cancel/Danger/Secondary/Tonal.vue`: اکنون روی `TaraActionButton` سوار شده‌اند و نقش Compatibility Wrapper دارند؛ در کد جدید مستقیم از `TaraActionButton` استفاده کنید.
- `TaraPublishPanel.vue`، `TaraConfigurationVersions.vue`، `TaraVersionCompare.vue`، `TaraEnvironmentBar.vue`، `TaraConsoleHelp.vue` و سایر کامپوننت‌های دامنه‌ای حفظ شده‌اند.

## ۳. موارد Deprecated / Legacy

- ۱۴ فایل در `components/dialogs/` مربوط به قالب اولیه (`AddEditAddressDialog`, `AddEditRoleDialog`, `PaymentProvidersDialog`, `UserUpgradePlanDialog` و…) در کد محصول استفاده نمی‌شوند؛ در Catalog رسمی نیستند و حذف آن‌ها نیازمند تأیید جداگانه است.
- `ConfirmDialog.vue` قالب Legacy (با متن‌های انگلیسی و سه Dialog) جایگزین استاندارد آن `TaraConfirmDialog` است.
- `pages/second-page.vue` Redirect دموی قدیمی است.

## ۴. استفاده در صفحات مهاجرت‌شده (نمونه‌ها)

- `pages/clusters.vue`: `TaraActionButton`, `TaraDataTable`, `TaraErrorState`.
- `pages/routes.vue`: `TaraActionButton`, `TaraErrorState`.
- `pages/nodes.vue`: `TaraActionButton`, `TaraDataTable`, `TaraStatusBadge`, `TaraErrorState`.
- `pages/settings.vue`: `TaraPageCard`, `TaraActionButton`, `TaraErrorState`, `TaraLoadingState`.
- `pages/links/list.vue`: `TaraPageCard`, `TaraDataTable`, `TaraActionButton`, `TaraActionMenu`, `TaraStatusBadge`, `TaraSearchBox`, `TaraDialog`, `useTaraNotify`.
- `pages/links/categories.vue`, `pages/links/tags.vue`: `TaraDataTable`, `TaraDialog`, `TaraConfirmDialog`, `TaraActionButton`, `TaraStatusBadge`.
- `pages/links/[id].vue`, `components/links/LinkForm.vue`: Confirm استاندارد، Guard تغییرات ذخیره‌نشده، ActionButton، StatusBadge، Notification Host.
- `pages/design-system.vue`: نمایش کامل Catalog.
