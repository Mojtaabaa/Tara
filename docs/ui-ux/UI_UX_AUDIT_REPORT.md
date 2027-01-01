# گزارش فاز ۰ — ممیزی UI/UX و معماری Design System

- **تاریخ:** ۳۱ دسامبر ۲۰۲۶
- **دامنه:** کنسول مدیریت TARA (`src/TARA.Console`)
- **وضعیت:** Phase 0 — Audit فقط؛ هیچ تغییر کدی در صفحات یا کامپوننت‌ها انجام نشد.
- **مبنای بررسی:** ساختار واقعی Frontend، کامپوننت‌ها، Layoutها، Theme، CSS، Localeها، Navigation، Composableها و E2Eهای موجود.

---

## ۱. خلاصهٔ اجرایی

کنسول TARA روی **Vue 3.5 + Vuetify 3.10 + Pinia + vue-i18n + Vite + TypeScript** ساخته شده است. کتابخانهٔ UI اصلی **Vuetify** است (PrimeVue در پروژه استفاده نمی‌شود) و ساختار پایه از قالب Materialize/Vuexy نگه‌داری شده است. هویت بصری فعلی (سبزآبی تیره در Light و سبزآبی روشن در Dark، فونت Vazirmatn، RTL پیش‌فرض فارسی و LTR انگلیسی) قابل حفظ است و زیرساخت Theme آن در `theme.ts` نسبتاً خوب شروع شده است.

با این حال، محصول در وضعیت فعلی **یک Design System متمرکز و کامل ندارد**؛ بخشی از قواعد به‌صورت پراکنده در Vuetify defaults، SCSS قالب و چند کامپوننت `Tara*` وجود دارد و بخش بزرگی از صفحات — به‌ویژه ۳۸ صفحهٔ ماژول Links و چند صفحهٔ اصلی Core — الگوهای مستقل و تکراری دارند.

### آمار کلیدی وضعیت فعلی

| شاخص | وضعیت واقعی |
|---|---:|
| کل صفحات | ۵۸ صفحه (۲۰ Core + ۳۸ Links) |
| فایل‌های Vue | ۱۶۶ فایل |
| خطوط Vue | حدود ۲۵٬۵۷۳ خط |
| تگ‌های `<VBtn>` در صفحات و کامپوننت‌ها | ۳۷۷ |
| توزیع Variant دکمه‌ها | ۱۲۳ text، ۱۲۲ tonal، ۹۷ default، ۲۷ outlined، ۳ elevated |
| توزیع Color دکمه‌ها | ۲۲۸ default، ۷۸ primary صریح، ۳۳ error، ۱۲ secondary، ۱۱ success، ۶ warning |
| `<VAlert>` | ۲۱۸ |
| `<VTable>` | ۶۴ مورد در ۳۹ فایل |
| `<VDataTable>` | ۵ مورد در فقط ۴ صفحه |
| `<VDialog>` خام | ۴۶ مورد در ۱۷ صفحهٔ Links، ۱۶ دیالوگ Legacy قالب و ۳ فایل Layout/Core |
| `<TaraDialog>` | ۱۶ مورد در ۷ فایل |
| `TaraEmptyState` | ۸ مورد در فقط ۶ صفحه |
| `role="alert"` | فقط ۳ فایل |
| `aria-live` | فقط ۴ فایل |
| `VSkeletonLoader` | فقط ۱ مورد در یک کامپوننت قالب (`AppBarSearch.vue`) |
| `TaraFieldLabel` | ۷۱ مورد |
| `TaraFieldHelp` | ۵ مورد |
| `TaraPageCard` | ۸۰ مورد |
| `showNotice` محلی | ۱۰۱ ارجاع در ۲۶ فایل (از جمله ۲ Composable مربوط به Links) |
| لینک‌های ناوبری دارای آیکون Breadcrumb | فقط مسیرهای Core در `taraRouteIcons.ts`؛ ۳۸ مسیر Links نگاشت آیکون ندارند |

### نقاط قوت قابل حفظ

1. **Theme نیمه‌متمرکز:** `src/TARA.Console/src/plugins/vuetify/theme.ts` رنگ‌های Semantic اصلی، Light/Dark، Opacityها و Shadow Variableها را دارد و کنتراست Primary در هر دو Theme مستند شده است.
2. **Defaults مفید Vuetify:** `plugins/vuetify/defaults.ts` برای Inputها، Selectها، VBtn و… پیش‌فرض‌های متمرکز تعریف کرده است.
3. **ترکیب RTL/LTR و Date:** `TaraDatePicker`، `utils/taraDate.ts`، `useTaraLocaleFormat` و Locale-aware formatting برای شمسی/میلادی و اعداد فارسی وجود دارد و باید حفظ شود.
4. **الزامات اولیهٔ دسترس‌پذیری:** `:focus-visible` سراسری، Skip-link، پشتیبانی `prefers-reduced-motion`، Helper برای Screen Reader و ساختار Breadcrumb با `aria-current`.
5. **قواعد ابزارها:** ESLint قاعدهٔ `vue/no-restricted-class` برای کلاس‌های فیزیکی `ml/mr/pl/pr`، محدودیت آیکون‌های غیر Remix، و Stylelint با `liberty/use-logical-spec` دارد.
6. **E2E موجود:** Playwright با ۶ Spec (`console-refinement`, `date-locale`, `link-l1` تا `link-l4`) و زیرساخت Screenshot/Traceonly-on-failure دارد.

---

## ۲. معماری فعلی Frontend

### ۲.۱. ساختار اصلی

```text
src/TARA.Console/src/
├── pages/                 # ۵۸ صفحه (روتینگ خودکار با unplugin-vue-router)
│   └── links/             # ۳۸ صفحه ماژول Links
├── components/
│   ├── tara/              # کامپوننت‌های مشترک TARA (Dialog, PageCard, FieldLabel, ...)
│   ├── dialogs/           # ۱۶ دیالوگ؛ ۱۴ مورد Legacy و بدون استفاده
│   ├── links/             # LinkForm، RuleConditionEditor
│   └── *.vue              # کامپوننت‌های صفحه‌ای/عملیاتی
├── @core/                 # هستهٔ قالب (Theme, Vuetify, SCSS, Composable, Components قالب)
├── @layouts/              # Layout و Storeهای Layout
├── layouts/               # default و blank و اجزای Navbar/Footer
├── plugins/
│   ├── vuetify/           # theme.ts, defaults.ts, icons.ts, index.ts
│   ├── 0.i18n.ts
│   ├── 1.router/
│   └── iconify/
├── navigation/            # منوی عمودی و افقی
├── composables/           # ۱۹ Composable دامنه‌ای TARA
├── stores/                # auth، tara-environment، linkCapabilities، inbox
├── locales/               # fa.json (~۱۷۱۶ کلید) و en.json
├── assets/styles/         # styles.scss و متغیرهای SCSS
└── utils/                 # api, paginationMeta, parseApiError, taraDate, ...
```

### ۲.۲. لایه‌های Layout و Navigation

- `layouts/default.vue` صفحهٔ اصلی Layout (Vertical/Horizontal) را می‌سازد، `TaraPageHeader` را قبل از `RouterView` نمایش می‌دهد و `Suspense` با `AppLoadingIndicator` دارد.
- `layouts/components/DefaultLayoutWithVerticalNav.vue` Navbar، Command Palette، Theme Switcher، i18n، UserProfile و Footer را دارد.
- `components/TaraPageHeader.vue` Breadcrumb، عنوان مخفی/نمایشی و `TaraQuickNav` را رندر می‌کند؛ Layout و صفحات نیز هر دو ناوبری و عنوان دارند.
- `composables/useTaraNavItems.ts` منوی عمودی را بر اساس RBAC و `linkCapabilities` فیلتر می‌کند؛ `navigation/horizontal/index.ts` فعلاً همان منوی Vertical را Re-export می‌کند.
- `composables/useTaraBreadcrumbs.ts` برای ۵۸ صفحه عنوان تعریف کرده، اما `composables/taraRouteIcons.ts` آیکون فقط برای مسیرهای Core دارد و مسیرهای Links بدون آیکون Breadcrumb می‌مانند.

### ۲.۳. وضعیت کامپوننت‌های مشترک موجود

| گروه | موجود | ارزیابی Phase 0 |
|---|---|---|
| دکمه‌ها | `TaraBtnSave` (۱۴)، `TaraBtnCancel` (۱۷)، `TaraBtnDanger` (۴)، `TaraBtnSecondary` (۳)، `TaraBtnTonal` (۸) | خوب به‌عنوان شروع، اما Action Map ندارند؛ Invocationها با `VBtn` خام و `variant/color/size` متفاوت پراکنده‌اند و برخی کاربردها از نظر معنایی اشتباه است (مثلاً Refresh با `TaraBtnCancel`). |
| Dialog | `TaraDialog`، `TaraDialogActions` | ساختار پایه و Fullscreen موبایل خوب است؛ اما Header/Title/Icon/Actions استاندارد ندارد و در ۱۷ صفحهٔ Links از `VDialog` خام استفاده می‌شود. |
| صفحه/کارت | `TaraPageCard` | پرکاربردترین الگوی مشترک (۸۰ مورد)؛ اما پشتیبانی از Toolbar، Filter، Empty/Error/Loading State و Footer Action ندارد و چند صفحهٔ Core آن را کنار گذاشته‌اند. |
| فرم | `TaraFieldLabel`، `TaraFieldHelp`، `useTaraFieldRules` | جهت‌گیری درست؛ اما Help فقط Tooltip دارد، Required Marker استاندارد ندارد، پوشش Help در فرم‌های Links تقریباً صفر است و Layout فرم‌ها متفاوت است. |
| تاریخ | `TaraDatePicker`، `useTaraLocaleFormat`، `utils/taraDate.ts` | قابلیت مهم و ارزشمند؛ باید به‌عنوان `AppDatePicker` استاندارد حفظ و به بقیهٔ فرم‌ها تعمیم داده شود. |
| خالی/بارگذاری/خطا | `TaraEmptyState` | فقط ۶ صفحه از آن استفاده می‌کنند؛ Loading Skeleton، Error State با Retry و Empty Stateهای تفکیک‌شده (بدون داده / بدون نتیجه / فیلتر / دسترسی) وجود ندارد. |
| اعلان | `VSnackbar` در ۲ صفحه، `VAlert` در ۲۱۸ مورد، `showNotice` محلی در ۲۶ فایل | Notification System متمرکز وجود ندارد؛ setTimeoutهای تکراری و Alertهای بدون Live Region در صفحات تکرار شده‌اند. |
| جدول/صفحه‌بندی | `TaraPagination`، `useTaraResponsiveTable` | در Core فقط ۵ `VDataTable` وجود دارد و ۶۴ `VTable` خام در صفحات (خصوصاً Links) داریم؛ Header/Empty/Loading/Responsive رفتار یکسان ندارند. |
| آیکون | Remix Icon + Aliasهای Vuetify (`plugins/vuetify/icons.ts`) | یکپارچگی Icon Library خوب است؛ اما Icon Mapping عملیات وجود ندارد و ۱۱ `VBtn` آیکونی فاقد `aria-label/title` در کد (عمدتاً Tiptap/Legacy) شناسایی شد. |

---

## ۳. شکاف‌های Design System و یافته‌های ممیزی

شدت‌ها: **Critical / High / Medium / Low**. اولویت‌ها: **P0 (فاز ۱–۲)، P1 (فاز ۲–۴)، P2 (فاز ۴–۵)، P3 (بهبود تدریجی)**.

### ۳.۱. Tokens، رنگ، تایپوگرافی و فاصله‌ها

| شناسه | مسیر / ماژول | مشکل | شدت | راهکار پیشنهادی | اولویت |
|---|---|---|---|---|---|
| TOK-01 | `src/plugins/vuetify/theme.ts`، `assets/styles/styles.scss` | Theme اصلی Semantic دارد، اما Design Token مستقل و قابل استفاده در JS/Chart/کامپوننت‌ها وجود ندارد؛ مقادیری مثل `#0F766E`، `#DC2626`، Shadowها و Opacityها در چند لایه تکرار می‌شوند. | High | ایجاد `design-system/tokens` به‌عنوان منبع واحد (CSS Variables + TS Object) و Mapping آن به Vuetify Theme و Chartها. | P0 |
| TOK-02 | `pages/analytics.vue` (خطوط ۳۰–۳۷ و ۴۲)، `pages/links/tags.vue`، `pages/links/qr.vue`، `components/dialogs/ReferAndEarnDialog.vue` | رنگ‌های Hardcoded (`#B9CBD9`, `#475569`, `#2D4960`, `#E2E8F0`, `#0F766E`, `#DC2626`, `#3b82f6`, `#3B5998` و…) در چند فایل وجود دارد. رنگ QR سیاه/سفید استثنای فنی قابل قبول است، اما بقیه باید Token شوند. | High | حذف Fallbackهای Hardcoded رنگ و استفاده از Tokenهای `chart-label`, `chart-grid`, `danger`, `brand-*` یا استثنای مستند. | P0/P1 |
| TOK-03 | SCSS قالب (`@core/scss/template/libs/vuetify/_variables.scss`)، `assets/styles/styles.scss` | Spacing/Sizing/Radius/Shadow/Z-index پراکنده‌اند؛ بعضی مقادیر مستقیم در SCSS قالب و Inline Styleها آمده‌اند (مثلاً `z-index: 2400` در `TaraDialog.vue`، `z-index: 3000` در `styles.scss`، `z-index: 9999` در `AppLoadingIndicator.vue`، `max-width: 28rem` در `TaraEmptyState.vue`). | High | تعریف Formal Tokens برای Spacing، Sizing، Radius، Border، Elevation، Z-index، Breakpoint و Motion؛ حذف تدریجی Inline Styleهای ابعادی. | P0 |
| TOK-04 | `plugins/vuetify/defaults.ts`، `@core/scss/template/libs/vuetify/_variables.scss` | Defaultهای فرم‌ها `comfortable` و `outlined` هستند، اما در Links از `density="compact"` و `hide-details` به‌صورت موردی استفاده می‌شود و Body Font Size با `font-size: 15px !important` در Override قالب تحمیل شده است. | Medium | تثبیت Typography Scale و Density استاندارد برای List/Form/Dialog و حذف Overrideهای `!important` غیرضروری در فاز ۱. | P0 |
| TOK-05 | `pages/analytics.vue`، `pages/links/analytics.vue` و Chartها | Chartها Theme Colorها را جداگانه در JS می‌سازند و Fallback Hex دارند؛ در Dark/Light ممکن است از Tokenهای اصلی جدا شوند. | Medium | Export توکن‌های Chart از Design Tokens و ساخت Chart Theme مشترک. | P1 |

### ۳.۲. دکمه‌ها، عملگرها و سلسله‌مراتب

| شناسه | مسیر / ماژول | مشکل | شدت | راهکار پیشنهادی | اولویت |
|---|---|---|---|---|---|
| BTN-01 | کل صفحات و `components/tara/TaraBtn*.vue` | ۳۷۷ `VBtn` خام در برابر ۴۶ استفادهٔ محدود از ۵ کامپوننت `TaraBtn*`؛ Variant/Color/Size توسط هر صفحه انتخاب می‌شود. نمونه: ایجاد کلاستر با `TaraBtnSecondary` (Outlined) در `pages/clusters.vue` در برابر ایجاد لینک با `VBtn color="primary" prepend-icon="ri-add-line"` در `pages/links/list.vue`. | High | ایجاد `TaraActionButton` (یا توسعهٔ `TaraBtn*` به یک Action Map مرکزی) با `action` و تعیین Variant/Color/Icon/Size از استاندارد؛ ممنوعیت تعیین رنگ سلیقه‌ای در صفحات. | P1 |
| BTN-02 | `pages/clusters.vue`، `pages/routes.vue`، `pages/nodes.vue`، `pages/gateway.vue`، `pages/links/*.vue` | عملیات Refresh در بعضی صفحات `tonal` بدون آیکون، در بعضی با `prepend-icon="ri-refresh-line"`، در بعضی با `TaraBtnCancel` در `TaraPublishPanel` (خط ۲۰۷) و در بعضی با متن «بررسی مجدد» است. | High | Action Map برای `refresh` با Variant `tonal`، آیکون `ri-refresh-line`، Label استاندارد و Loading/Disabled یکسان. | P1 |
| BTN-03 | `components/TaraPublishPanel.vue` (خط ۲۰۷)، `pages/clusters.vue` (ردیف‌های جدول)، `pages/routes.vue` | ترتیب و سلسله‌مراتب دکمه‌ها یکسان نیست: ذخیره/تأیید/لغو در بعضی Dialogها متفاوت است؛ حذف در جدول به‌صورت دکمهٔ متنی قرمز و در جای دیگر داخل Menu است؛ عملیات کم‌کاربرد در ردیف مستقیم نمایش داده می‌شود. | High | تعریف ترتیب `Secondary → Primary` در RTL و `Cancel → Confirm` در LTR با `TaraDialogActions`؛ انتقال عملیات زیاد/کم‌کاربرد به `TaraActionMenu`؛ حذف کاربردهای اشتباه `TaraBtnCancel` برای Refresh. | P1 |
| BTN-04 | `components/dialogs`، `components/tara/TaraDialogActions.vue` | دکمه‌های بعضی Dialogها (مثل ConfirmDialog قالب) متن انگلیسی `Confirm/Cancel/Ok` دارند و در چند Dialog Links، دکمهٔ Confirm با `color="primary"` یا `error` به‌صورت شرطی ساخته می‌شود. | Medium | `TaraConfirmDialog` با نوع `delete|warning|info` و دکمه‌های استاندارد؛ حذف کامپوننت Legacy پس از تأیید. | P1 |
| BTN-05 | `@core/components/TiptapEditor.vue` (۹ مورد)، `components/dialogs/ShareProjectDialog.vue`، `components/links/RuleConditionEditor.vue`، `pages/links/domains.vue` | ۱۱ دکمهٔ Icon-only فاقد `aria-label` یا `title` در کد شناسایی شد؛ بعضی دکمه‌ها فقط با آیکون و بدون Tooltip هستند. | Medium | `TaraIconButton` با الزام `aria-label` و Tooltip؛ افزودن `aria-label` به موارد باقی‌مانده. | P1/P2 |

### ۳.۳. فرم‌ها، اعتبارسنجی و ذخیره‌سازی

| شناسه | مسیر / ماژول | مشکل | شدت | راهکار پیشنهادی | اولویت |
|---|---|---|---|---|---|
| FRM-01 | `pages/clusters.vue` (فرم مقصد در `clusters-dest-row`)، `pages/routes.vue`، `pages/settings.vue`، `pages/gateway.vue`، `pages/links/*.vue` | Label/Help یکسان نیست: ۷۱ `TaraFieldLabel` در برابر فیلدهای متعدد با `:label` ساده یا Placeholder؛ ۵ `TaraFieldHelp` در کل پروژه؛ `pages/gateway.vue` خط ۲۸۵ دارای `hint="path-service-b or empty for *"` انگلیسی Hardcoded است. | High | استاندارد `TaraFieldLabel` با نشانگر Required و `TaraFieldHelp` با Tooltip/Popover؛ اجبار Help برای فیلدهای دامنه‌ای؛ حذف Hintهای Hardcoded و انتقال به Locale. | P1 |
| FRM-02 | `pages/maintenance.vue` (توابع `schedule` و `cancelWindow`)، `pages/releases.vue` (`save`/`rollback`)، `pages/clusters.vue`، `pages/links/*.vue` | اعتبارسنجی ناهمگون است: بعضی فرم‌ها `VForm.validate()` و Rule Field-level دارند، بعضی با `if` دستی در Script بررسی می‌کنند و خطا را فقط در `VAlert` بالای صفحه نشان می‌دهند؛ در `maintenance.cancelWindow` نه Guard تکرار کلیک و نه Catch/Error State دیده می‌شود. | High | استاندارد `useTaraForm` یا الگوی Form با Ruleهای مشترک `useTaraFieldRules`، Error Field-level + خلاصهٔ خطا، Busy Guard واحد، دکمهٔ Submit با Loading و Disabled. | P1 |
| FRM-03 | جستجو در همهٔ صفحات | `onBeforeRouteLeave`/`beforeunload`/Unsaved Changes Guard در هیچ فایلی وجود ندارد؛ فرم‌های ویرایش بدون هشدار تغییرات ذخیره‌نشده رها می‌شوند. | High | `TaraUnsavedChangesGuard` (Composable + Dialog) برای فرم‌های Create/Edit و Dialogهای Form. | P1/P2 |
| FRM-04 | `pages/configuration.vue`، `pages/links/smart.vue` و چند صفحهٔ Links | Error Handling یکدست نیست: `configuration.vue` در `loadActive` خطا را بی‌صدا Null می‌کند و Import/Exportها Try/Catch ندارند؛ `links/smart.vue` چند درخواست را با `.catch(() => [])` خطا را پنهان می‌کند؛ پیام خطای فنی از `parseApiError` ممکن است مستقیم به کاربر برسد. | High | الگوی Error State با Retry و تفکیک «خطای شبکه/دسترسی/اعتبارسنجی/سرور»؛ Logging داخلی و نمایش پیام کاربرپسند؛ عدم پنهان‌سازی خطا در Promiseها. | P1/P2 |
| FRM-05 | `components/links/LinkForm.vue`، `pages/links/analytics.vue`، `pages/clusters.vue` | Density/Layout فرم‌ها متفاوت است (Compact در Links، Comfortable در Core)، بعضی Rows/Colls فاصله‌های متفاوت دارند و Sectionهای اختیاری/Advanced الگوی یکسان ندارند. | Medium | تعریف `TaraFormSection` و Layout استاندارد دو ستونه/تک‌ستونه؛ استفاده از Density مشخص برای فرم‌های Dialog و صفحه؛ Section گروه‌بندی با Divider/عنوان. | P2 |

### ۳.۴. Dialog، Modal و تأییدیه‌ها

| شناسه | مسیر / ماژول | مشکل | شدت | راهکار پیشنهادی | اولویت |
|---|---|---|---|---|---|
| DLG-01 | ۱۷ صفحهٔ Links (`pages/links/api-consumers.vue`, `applications.vue`, `domains.vue`, `experiments.vue`, `health.vue`, `list.vue`, `webhooks.vue` و…) و `components/dialogs/*` | ۴۶ `VDialog` خام در برابر ۱۶ `TaraDialog`؛ ساختار VCard/Title/Footer، اندازه، `persistent`، رفتار Escape/Backdrop و Fullscreen موبایل یکسان نیست. | High | تکمیل `TaraDialog` با Header/Icon/Title/Body/Actions، انواع `form|confirm|warning|info|detail`، Size Token، مدیریت Focus و `persistent` هوشمند؛ مهاجرت تدریجی Dialogهای Links. | P1 |
| DLG-02 | `pages/clusters.vue`، `pages/routes.vue`، `pages/links/list.vue`، `pages/links/[id].vue`، `components/dialogs/ConfirmDialog.vue` | الگوهای Confirmation تکراری است: هر صفحه VDialog و VCard خاص خود را دارد؛ نمایش نام رکورد و پیامد عملیات در بعضی Confirmها هست و در بعضی نیست؛ `ConfirmDialog.vue` قالب Legacy دارای متن انگلیسی Hardcoded و سه Dialog جدا است. | High | `TaraConfirmDialog` استاندارد با `title`, `entityName`, `consequence`, `confirmAction`, `danger`, `loading`, `ackCheckbox`؛ حذف Dialogهای Confirm دست‌ساز در فاز مهاجرت. | P1 |
| DLG-03 | `pages/links/domains.vue`، `pages/links/webhooks.vue`، `pages/links/api-consumers.vue` | بعضی Dialogها بعد از بازشدن Secret یک‌بارمصرف یا اطلاعات حساس ساختار و پیام متفاوت دارند؛ مدیریت Focus و بستن امن یکسان نیست. | Medium | نوع Dialog `secretOnce/detail` با ساختار استاندارد، دکمه Copy، هشدار امنیتی و رفتار Close امن. | P2 |

### ۳.۵. پیام‌ها، Notification و Error State

| شناسه | مسیر / ماژول | مشکل | شدت | راهکار پیشنهادی | اولویت |
|---|---|---|---|---|---|
| MSG-01 | ۲۶ فایل شامل `composables/useLinkL3.ts`، `composables/useLinkL4.ts`، `pages/links/*.vue`، `pages/clusters.vue`، `pages/settings.vue` | Notification System متمرکز وجود ندارد: ۲۱۸ `VAlert` و ۱۰۱ ارجاع `showNotice` با `setTimeout(3500)` تکراری در ۲۶ فایل؛ فقط ۲ `VSnackbar` در کل پروژه؛ Queue/Dedupe/Progress وجود ندارد. | High | ایجاد `useTaraNotify` + `TaraNotificationHost` در Layout با Queue، Dedupe، Timeout قابل تنظیم، Progress، Retry برای خطا و Live Region؛ Alerts فقط برای پیام‌های پایدار Inline بمانند. | P1 |
| MSG-02 | کل صفحات | فقط ۳ فایل `role="alert"` و ۴ فایل `aria-live` دارند؛ پیام‌های موفقیت/خطا توسط Screen Reader با تأخیر یا اصلاً اعلام نمی‌شوند. | High | استاندارد Alert/Toast با `role="status"` یا `role="alert"`، `aria-live` مناسب، Focus مدیریت‌شده در Dialog و عدم اتکا به رنگ. | P1 |
| MSG-03 | `pages/errors/index.vue`، `pages/nodes.vue`، `pages/links/*.vue` | پیام‌های خطای موفق/ناموفق در بعضی صفحات به‌صورت Alert بالای صفحه و بدون Close/Retry هستند؛ بعضی خطاها فقط در Console دیده می‌شوند؛ پیام‌های تکراری هم‌زمان کنترل نمی‌شوند. | Medium | `TaraErrorState` / `TaraInlineAlert` با نوع، عنوان، توضیح، Retry و Close؛ کنترل پیام‌های هم‌زمان در Notification Host. | P1/P2 |

### ۳.۶. جدول‌ها، فیلترها و جستجو

| شناسه | مسیر / ماژول | مشکل | شدت | راهکار پیشنهادی | اولویت |
|---|---|---|---|---|---|
| TBL-01 | ۳۹ فایل دارای `VTable`؛ نمونه `pages/links/list.vue`، `pages/links/analytics.vue`، `pages/gateway.vue`، `pages/intelligence.vue`، `pages/maintenance.vue` | ۶۴ `VTable` خام در برابر ۵ `VDataTable`؛ Header، Toolbar، Loading، Empty، Error، Sorting، Pagination، Row Density و Responsive در هر صفحه دستی پیاده‌سازی شده است؛ `useTaraResponsiveTable` فقط ۶ فایل استفاده شده. | High | ایجاد `TaraDataTable` بر پایهٔ Vuetify با Props/Slotهای استاندارد (`loading`, `error`, `empty`, `toolbar`, `actions`) و استفاده از آن به‌جای VTableهای خام؛ VTable فقط برای جداول مقایسه‌ای/ثابت به‌عنوان استثنا. | P1/P2 |
| TBL-02 | `pages/links/list.vue`، `pages/links/*.vue` | Row Actionها بین صفحات متفاوت‌اند: بعضی `VMenu` با `VList` دارند، بعضی ردیف مستقیم با چند `VBtn`، بعضی Icon-only؛ ترتیب/آیکون/Tooltip یکسان نیست. | High | `TaraActionMenu` استاندارد با Itemهای `{ label, icon, color, danger, disabled, loading, action }`؛ استفاده در همهٔ جدول‌ها و کارت‌ها. | P1/P2 |
| TBL-03 | `pages/links/list.vue`، `pages/activities.vue`، `pages/errors/index.vue`، سایر صفحات Links | الگوی Search/Filter متفاوت است: بعضی Debounce دارند (مثلاً `links/list.vue` با ۲۵۰ms)، بعضی جستجوی فوری یا بدون Clear Filters؛ نمایش Active Filterها/تعداد نتایج/No Result یکسان نیست. | High | `TaraSearchBox` با Debounce استاندارد، `TaraFilterBar` با Active Chips و Reset، نمایش تعداد نتایج و Empty State تفکیک‌شده. | P1/P2 |
| TBL-04 | `pages/links/list.vue`، `pages/links/[id].vue` و سایر صفحات Links | Pagination فقط در تعداد محدودی صفحه با `TaraPagination` است؛ بعضی صفحات Client-side بدون Pagination هستند؛ حفظ Page/Filter/Sort هنگام بازگشت وجود ندارد. | Medium | استاندارد Server/Client Pagination در `TaraDataTable`؛ ذخیرهٔ وضعیت فیلتر/صفحه/مرتب‌سازی در Query/Store هنگام Back Navigation. | P2 |

### ۳.۷. صفحه‌ها، Layout و Navigation

| شناسه | مسیر / ماژول | مشکل | شدت | راهکار پیشنهادی | اولویت |
|---|---|---|---|---|---|
| PAGE-01 | `pages/clusters.vue`, `routes.vue`, `nodes.vue`, `analytics.vue`, `intelligence.vue`, `maintenance.vue`, `gateway.vue`, `settings.vue`, `configuration.vue` | الگوی Page یکسان نیست: بعضی `TaraPageCard` دارند، بعضی `VCard` خام با `VCardTitle` دست‌ساز، بعضی `<div>` و `<h4 class="text-h4">` (نمونه `pages/nodes.vue` خطوط ۳۷۵–۳۸۰)؛ عنوان صفحه در `TaraPageHeader`/Breadcrumb و کارت تکرار می‌شود. | High | تعریف Page Patternهای `List`, `Detail`, `Create/Edit`, `Dashboard`, `Settings`, `Management`؛ تکمیل `TaraPageCard`/`TaraPageHeader` با Slots استاندارد و مهاجرت تدریجی Core. | P1/P2 |
| PAGE-02 | `pages/analytics.vue`، `pages/index.vue`، `pages/links/index.vue`، `pages/links/enterprise-dashboard.vue` | Dashboardها کارت‌های متریک را دستی با کلاس‌های مختلف می‌سازند؛ عنوان/آیکون/رنگ معیار و Empty/Loading State یکسان ندارند. | Medium | کامپوننت `TaraMetricCard` یا الگوی کارت آماری استاندارد با Semantic Color، Icon، Trend و Loading. | P2 |
| NAV-01 | `navigation/vertical/index.ts`، `composables/taraRouteIcons.ts`، `composables/useTaraBreadcrumbs.ts` | مسیرهای Links در Breadcrumb آیکون ندارند؛ Horizontal Nav فقط Re-export Vertical است؛ عنوان برخی مسیرهای Links با کلیدهای متفاوت می‌آید؛ `TaraEnvironmentBar` در اکثر صفحات دستی تکرار شده و در بعضی صفحات (مثل `profile.vue`، `health.vue`) وجود ندارد. | Medium | `taraRouteIcons` را برای همهٔ مسیرها کامل کنید؛ `TaraEnvironmentBar` را به Layout/Page Shell منتقل یا Pattern استاندارد کنید؛ سیاست نمایش Tabs/Breadcrumb/Active State را مستند کنید. | P2 |
| NAV-02 | `layouts/default.vue`، `layouts/components/DefaultLayoutWithVerticalNav.vue` | `TaraPageHeader` هم در Layout و هم به‌صورت Import در Layout Vertical وجود دارد (Import بدون استفاده) و Page Header در Layout باعث می‌شود صفحات نتوانند Header خود را با Actions استاندارد مدیریت کنند. | Medium | `TaraPageHeader` را به `TaraPageShell`/Slots با Actions/Title/Description تبدیل کنید و Importهای تکراری را پاک‌سازی کنید. | P2 |

### ۳.۸. وضعیت‌ها، Loading/Empty/Error و Responsive

| شناسه | مسیر / ماژول | مشکل | شدت | راهکار پیشنهادی | اولویت |
|---|---|---|---|---|---|
| ST-01 | کل صفحات | `VCard :loading` یا `VBtn :loading` پراکنده است؛ Skeleton فقط در یک کامپوننت قالب وجود دارد؛ بعضی صفحات با `VProgressCircular` ساده (مثل `settings.vue`) Loading را نشان می‌دهند؛ تغییر Layout هنگام Loading رخ می‌دهد. | High | `TaraLoadingState` و `TaraSkeleton` استاندارد؛ Skeleton برای جدول/کارت/فرم؛ حداقل ارتفاع ثابت برای جلوگیری از Layout Shift. | P1/P2 |
| ST-02 | `pages/*` و `pages/links/*` | `TaraEmptyState` فقط ۸ بار در ۶ صفحه استفاده شده؛ در بسیاری از VTableها Empty State یک `<tr><td>متن</td></tr>` است و تفاوت «هیچ داده‌ای نیست» با «نتیجه‌ای برای فیلتر/جستجو نیست» و «عدم دسترسی» مشخص نمی‌شود. | High | `TaraEmptyState` با `variant: empty|no-results|filtered|forbidden|unavailable`، آیکون/عنوان/توضیح/CTA و استفادهٔ اجباری در DataTable/List. | P1/P2 |
| ST-03 | `pages/configuration.vue`، `pages/links/smart.vue` و صفحاتی با `catch` خالی | Error State استاندارد وجود ندارد: بعضی خطا را بی‌صدا رد می‌کنند، بعضی فقط Alert بالای صفحه دارند و Retry ندارند؛ در `links/smart.vue` چند `.catch(() => [])` خطای واقعی را پنهان می‌کند. | High | `TaraErrorState` با پیام کاربرپسند، Retry، شناسهٔ خطا (در صورت وجود) و تفکیک خطای دسترسی؛ حذف Catchهای خالی. | P1/P2 |
| ST-04 | `pages/links/*.vue`، `pages/gateway.vue`، `pages/intelligence.vue` | جدول‌ها در موبایل اغلب داخل `tara-table-responsive` نیستند و در عرض کم ممکن است Overflow یا فشردگی ایجاد کنند؛ بعضی Filterها با VColهای ثابت چیده شده‌اند. | Medium | Responsive Table Policy: VDataTable موبایل یا Scroll Wrapper استاندارد؛ Breakpointهای Tokenized؛ Test در ۳۲۰/۳۷۵/۷۶۸/۱۰۲۴/۱۴۴۰. | P2 |
| ST-05 | `pages/clusters.vue`، `pages/routes.vue`، `pages/nodes.vue`، `pages/gateway.vue` | نمایش وضعیت‌ها با `VChip` و توابع رنگی محلی (`healthColor`، `statusColor` و…) انجام می‌شود؛ بعضی Chipها `label` و بعضی `tonal` هستند و Mapping وضعیت مشترک نیست. | High | `TaraStatusBadge` با Mapping مرکزی `Active|Enabled|Pending|Error|Draft|Published|Archived|Cancelled|Expired|...`؛ رنگ + آیکون + متن. | P1 |

### ۳.۹. RTL/LTR، دسترس‌پذیری، واژگان و تم

| شناسه | مسیر / ماژول | مشکل | شدت | راهکار پیشنهادی | اولویت |
|---|---|---|---|---|---|
| A11Y-01 | کل صفحات؛ نمونه `TaraFieldHelp.vue`، `TaraPagination.vue`، `TaraDialog.vue` | پایه‌های خوب وجود دارد (`:focus-visible`, Skip Link, Reduced Motion)، اما Live Regionها کم‌اند (۳ `role=alert` و ۴ `aria-live`)، Dialogها Label/Aria استاندارد ندارند، ۱۱ دکمهٔ Icon-only بدون `aria-label` هستند و وضعیت Focus/Hover/Disabled در همهٔ کامپوننت‌های سفارشی یکسان نیست. | High | Checklist WCAG 2.2 AA، استاندارد Focus/Keyboard/Dialog/Toast/Table/Form، Audit دسترس‌پذیری در فاز ۲ و ۵، Playwright Axe در صورت امکان بدون افزودن وابستگی بدون تأیید. | P1/P2 |
| A11Y-02 | `pages/links/*.vue` (استفادهٔ زیاد از `TaraDatePicker` با `density="compact"` و ...)، `components/tara/TaraDialogActions.vue` | اندازهٔ اهداف تعاملی در بعضی دکمه‌های `x-small`/`small` روی موبایل کمتر از حد مطلوب است؛ در `TaraDatePicker` بعضی آیکون‌ها/دکمه‌های روز ممکن است کوچک باشند. | Medium | حداقل ۴۴×۴۴px برای هدف لمسی در موبایل (یا Padding کافی)، بازبینی در Component Catalog، تست با Keyboard/Page Zoom. | P2 |
| RTL-01 | `src/locales/fa.json`, `pages/links/*.vue`, `TaraPageHeader.vue` | زیرساخت خوب است (ESLint کلاس‌های فیزیکی را منع می‌کند و Stylelint Logical را چک می‌کند)، اما `dir="ltr"` در بیش از ۱۰۰ نقطه دستی تکرار شده و اندازه‌گیری/جهت آیکون‌های جهت‌دار در چند کامپوننت پراکنده است. | Medium | کامپوننت `TaraLtrText`/Utility استاندارد برای URL/شناسه، تست RTL/LTR هر دو Locale برای Layoutها و جداول. | P2 |
| I18N-01 | `src/locales/fa.json` و صفحات Links/Core | واژگان ناهمگون است: `refresh` در `fa.json` به‌صورت «بازخوانی»، «به‌روزرسانی»، «بررسی مجدد»، «تازه‌سازی» و «یک‌بارگذاری مجدد» آمده؛ `cancel` گاهی «انصراف» و گاهی «لغو»؛ `save` گاهی «ذخیره»، «ثبت» و «اعمال»؛ نمونه‌ها: `dashboard.refresh`، `clusters.refresh`، `links.common.refresh`، `links.l2.common.refresh` و `links.common.purge`. | Medium | Glossary مرکزی واژگان (`UI_TERMINOLOGY.md`) و یکسان‌سازی کلیدهای عمومی؛ نگه‌داشتن تفاوت‌های معنایی واقعی مثل Purge (حذف دائمی) با برچسب روشن. | P2 |
| I18N-02 | `pages/gateway.vue` (Hint انگلیسی)، `components/dialogs/ConfirmDialog.vue` (متن‌های انگلیسی)، `pages/links/*.vue` (بعضی Enumها) | متن‌های Hardcoded انگلیسی در Templateها وجود دارد؛ در بعضی فرم‌ها Enumهای فنی مثل `utm_source` عمداً انگلیسی‌اند (استثنا) اما Hintهای توضیحی باید Translate شوند. | Medium | استخراج تمام متن‌های قابل ترجمه به Locale؛ مستندسازی استثناها (نام فیلدهای فنی/UTM). | P1/P2 |
| THEME-01 | `plugin/vuetify/theme.ts`، `analytics.vue`، `styles.scss` | Light/Dark وجود دارد و کنتراست Primary مستند است، اما برخی رنگ‌ها/سایه‌ها/Opacityها در فایل‌های جدا تکرار شده‌اند و حالت‌های Hover/Focus/Disabled/Selected در Custom Componentها از Vuetify Token استفاده نمی‌کنند. | Medium | Tokenهای Semantic برای همهٔ Stateها؛ بررسی کنتراست در هر دو Theme؛ انتقال Hardcodedها به CSS Variable و تست Theme. | P1 |

### ۳.۱۰. کامپوننت‌های قدیمی/تکراری و بدهی فنی

| شناسه | مسیر / ماژول | مشکل | شدت | راهکار پیشنهادی | اولویت |
|---|---|---|---|---|---|
| LEG-01 | `components/dialogs/AddEditAddressDialog.vue` تا `UserUpgradePlanDialog.vue` (۱۴ فایل) و `components/AppPricing.vue`، `components/AppSearchHeader.vue` | ۱۴ کامپوننت Dialog قالب Legacy و چند کامپوننت قالب در کد فعلی استفاده نمی‌شوند؛ بعضی متن‌های انگلیسی و ساختار Vuetify قدیمی دارند و ممکن است در Component Catalog یا جستجوها باعث سردرگمی شوند. | Medium | علامت‌گذاری Deprecated در Phase 0؛ حذف تدریجی فقط با تأیید و بررسی مسیرهای Dynamic؛ فعلاً از Catalog اصلی کنار گذاشته شوند. | P2 |
| LEG-02 | `pages/second-page.vue`، `pages/[...error].vue`، `pages/errors/public/[publicId].vue` | `second-page.vue` یک Redirect دموی قدیمی است؛ صفحهٔ خطای عمومی و OIDC Layout Blank عمداً متفاوت‌اند و باید به‌عنوان Exception مستند شوند. | Low | ثبت در جدول استثناها؛ بررسی حذف `second-page` با تأیید در فاز بعد. | P3 |
| QUAL-01 | `package.json`, `.eslintrc.cjs`, `.stylelintrc.json` | `lint` با `--fix` اجرا می‌شود و اسکریپت `lint:check`، `stylelint` یا `test` در package.json وجود ندارد؛ CI فعلی ممکن است فقط Build/Typecheck را اجرا کند. | Medium | افزودن اسکریپت‌های غیرمخرب `lint:check` و `stylelint` در فاز ۱ و اجرای آن‌ها روی Baseline بدون شکستن گسترده (قواعد جدید ابتدا Warn). | P2 |
| QUAL-02 | `e2e/` | ۶ Spec Playwright عمدتاً Links و چند صفحهٔ Core را پوشش می‌دهند؛ Component Test، Visual Regression و Axe/Keyboard Test وجود ندارد. | Medium | تکمیل E2E برای CRUDهای Core، Responsive/RTL/LTR، Dialog Focus، Notificationها؛ Screenshot Baseline قبل/بعد در فاز ۵. | P2 |

---

## ۴. معماری پیشنهادی Design System متمرکز

### ۴.۱. اصول

1. **Vuetify به‌عنوان پایهٔ اصلی** و عدم افزودن کتابخانهٔ UI جدید.
2. **یک منبع حقیقت برای Tokens** (TypeScript + CSS Variables) و Mapping آن به Vuetify Theme/defaults؛ حذف Hardcoded Valueها از صفحات.
3. **کامپوننت مشترک فقط برای رفتار/ساختار/استاندارد معنادار**؛ Wrapper بی‌دلیل برای همهٔ Vuetify Components ساخته نمی‌شود.
4. **حفظ منطق کسب‌وکار، APIها، RBAC و قابلیت‌های موجود**؛ تغییرات فقط لایهٔ ارائه و تعامل.
5. **مهاجرت مرحله‌ای:** ابتدا پایه و کامپوننت‌های پرتکرار، سپس ماژول‌های High Priority، سپس ماژول‌های Links.

### ۴.۲. ساختار پیشنهادی پوشه‌ها

```text
src/TARA.Console/src/
├── design-system/
│   ├── tokens/
│   │   ├── colors.ts       # Semantic palettes + light/dark
│   │   ├── typography.ts
│   │   ├── spacing.ts
│   │   ├── sizing.ts
│   │   ├── elevation.ts
│   │   ├── motion.ts
│   │   ├── z-index.ts
│   │   └── breakpoints.ts
│   ├── theme/
│   │   ├── vuetify-theme.ts # maps tokens -> Vuetify ThemeDefinition
│   │   └── defaults.ts
│   ├── icons/
│   │   └── action-icons.ts # Operation -> Remix icon mapping
│   ├── actions.ts            # Action semantic map (primary/secondary/danger/...)
│   └── status.ts             # Module status -> semantic status mapping
├── assets/styles/
│   ├── tokens/_variables.scss # CSS variables exported from tokens
│   ├── styles.scss
│   └── ...
└── components/
    ├── tara/                 # Shared TARA components (canonical)
    ├── catalog/              # Internal UI Showcase only (Admin/Opt-in)
    └── (legacy cleanup later)
```

### ۴.۳. Design Tokens پیشنهادی (با حفظ هویت فعلی)

#### Semantic Colors

| Token | Light پیشنهادی (مبنا: theme.ts فعلی) | Dark پیشنهادی | کاربرد |
|---|---|---|---|
| `primary` | `#0F766E` | `#2DD4BF` | عملیات اصلی، لینک‌ها، Focus Ring |
| `primary-hover / darken` | `#115E59` | `#14B8A6` | Hover/Pressed |
| `secondary` | `#526071` | `#94A3B8` | عملیات ثانویه، متن فرعی |
| `success` | `#15803D` | `#4ADE80` | موفقیت، Enabled، Healthy |
| `warning` | `#B45309` | `#FBBF24` | هشدار، Draining، Pending |
| `error / danger` | `#DC2626` | `#F87171` | حذف، خطا، Unhealthy |
| `info` | `#0369A1` | `#38BDF8` | اطلاع‌رسانی |
| `background` | `#F1F5F9` | `#0B1B2B` | پس‌زمینهٔ صفحه |
| `surface` | `#FFFFFF` | `#12283D` | کارت/سطح |
| `surface-variant` | `#F8FAFC` | `#163047` | سطح ثانویه |
| `on-*` | مطابق `theme.ts` | مطابق `theme.ts` | متن روی رنگ معنایی |
| `disabled` | `on-surface` با `disabled-opacity` | همان | غیرفعال |
| `overlay/scrim` | `#0F172A` با Opacity | `#020617` | Dialog/Backdrop |
| `focus-ring` | `primary` | `primary` | `:focus-visible` |

#### Typography

- Font: `Vazirmatn, Tahoma, "Segoe UI", sans-serif`؛ Monospace برای URL/شناسه: `Consolas, "Cascadia Mono", monospace`.
- Scale موجود Vuetify در `@core/scss/template/libs/vuetify/_variables.scss` حفظ شود: `h1` تا `caption` با Line-height و Weight تعریف‌شده.
- نقش‌های Semantic: `display`, `page-title`, `section-title`, `card-title`, `body`, `label`, `helper`, `caption`, `mono-url`.
- حذف `font-size: 15px !important` سراسری در صورت عدم نیاز و جایگزینی با Token Body؛ بدون تغییر محسوس ظاهر فعلی.

#### Spacing / Sizing / Radius / Elevation / Motion / Z-index / Breakpoints

| دسته | مقادیر پیشنهادی |
|---|---|
| Spacing Scale | `0, 4, 8, 12, 16, 20, 24, 32, 40, 48px` (متناظر با کلاس‌های Vuetify 0–12) |
| Control Height | Button: `32(small)/40(default)/48(large)`؛ Input: `40(compact)/48(comfortable)`؛ Touch target در موبایل حداقل `44px` |
| Icon Size | `16/18/20/24/32/40/48px` (Helper 16، Button 18/20، Navigation 24، Empty State 48) |
| Radius | `xs 2`, `sm 4`, `md 6`, `lg 8`, `xl 10`, `pill 999` (مبنا: `$rounded` فعلی) |
| Border | `1px solid` با `--v-border-color` و Opacity استاندارد؛ Focus Ring `2px` + Offset `2px` |
| Elevation | Map به Shadow فعلی Vuetify: `0` Flat، `2` Card، `6` Dropdown/Popover، `8` Dialog، `12` Notification/Overlay |
| Motion | `fast 150ms`, `normal 200ms`, `slow 300ms`؛ Easing `ease-out`/`ease-in-out`؛ احترام به `prefers-reduced-motion` |
| Z-index | `base 0`, `sticky 10`, `navbar 100`, `navOverlay 1002`, `nav 1003`, `dialog 2400`, `skipLink 3000`, `toast 3100`؛ ثبت مرکزی و ممنوعیت عدد جادویی جدید |
| Breakpoints | Vuetify: `xs < 600`, `sm 600–959`, `md 960–1279`, `lg 1280–1919`, `xl ≥ 1920`؛ Overlay Nav زیر `lg` مطابق وضع فعلی |

### ۴.۴. Action Map مرکزی دکمه‌ها

کامپوننت پیشنهادی: **`TaraActionButton`** با API سازگار با `VBtn` (`props` اضافی پاس داده شود) و Prop اصلی `action`.

| Action | Semantic / Variant | Icon پیشنهادی (Remix) | Label استاندارد (fa / en) | Confirm؟ |
|---|---|---|---|---|
| `create` / `add` | `primary` / default-elevated یا flat | `ri-add-line` | ایجاد / ایجاد جدید | خیر |
| `save` / `submit` | `primary` | `ri-save-3-line` | ذخیره / ثبت | خیر (Submit فرم) |
| `confirm` | `primary` یا `success` بر اساس Context | `ri-check-line` | تأیید | در عملیات حساس |
| `edit` | `secondary` / tonal یا text | `ri-pencil-line` | ویرایش | خیر |
| `view` / `details` | `secondary` / text | `ri-eye-line` | مشاهده / جزئیات | خیر |
| `delete` | `error` / elevated یا text danger در ردیف | `ri-delete-bin-6-line` | حذف | بله + نام رکورد |
| `purge` | `error` / elevated | `ri-delete-bin-7-line` | حذف دائمی | بله + Checkbox تأیید |
| `cancel` / `close` | `secondary` / text یا outlined | `ri-close-line` (Cancel می‌تواند بدون آیکون) | انصراف / بستن | خیر |
| `back` | `secondary` / text | `ri-arrow-right-line` در RTL با Flip صحیح | بازگشت | خیر |
| `reject` | `error` / outlined/tonal | `ri-close-circle-line` | رد درخواست | بله |
| `warning` | `warning` / tonal | `ri-alert-line` | هشدار/اقدام هشدار | بسته به Context |
| `restore` | `success` / tonal | `ri-restart-line` | بازیابی | بله در صورت حساس |
| `archive` | `secondary` / tonal | `ri-archive-line` | بایگانی | بله |
| `enable` | `success` / tonal | `ri-toggle-line` | فعال‌سازی | خیر |
| `disable` | `warning` یا secondary / tonal | `ri-toggle-line` | غیرفعال‌سازی | خیر/در Bulk بله |
| `search` | `primary` / tonal یا Icon | `ri-search-line` | جست‌وجو | خیر |
| `reset` | `secondary` / text | `ri-filter-off-line` | پاک‌کردن فیلترها | خیر |
| `download` / `export` | `secondary` / tonal | `ri-download-2-line` | دانلود / خروجی | خیر |
| `upload` / `import` | `secondary` / tonal | `ri-upload-2-line` | بارگذاری / ورود | در Import بله |
| `refresh` | `secondary` / tonal | `ri-refresh-line` | به‌روزرسانی / بازخوانی (یک واژه انتخاب شود) | خیر |
| `print` | `secondary` / tonal | `ri-printer-line` | چاپ | خیر |
| `copy` | `secondary` / text | `ri-file-copy-line` | کپی | خیر |

- ترتیب استاندارد در Footer Dialog: در RTL **Secondary/Cancel در سمت راست بصری، Primary/Confirm در سمت چپ یا کنار آن مطابق `TaraDialogActions`**؛ در DOM/Keyboard: Secondary → Primary (یا ترتیب منطقی RTL/LTR) ثابت و در همهٔ Dialogها یکسان.
- حداکثر یک Primary در هر محدوده؛ در ردیف جدول از `TaraActionMenu` برای عملیات زیاد/کم‌کاربرد و از Icon-only فقط با Tooltip+`aria-label`.
- `TaraBtnSave/Cancel/Danger/Secondary/Tonal` فعلی می‌توانند در Phase 2 به Aliasهای Thin روی Action Map تبدیل شوند و پس از مهاجرت کامل بازنشسته شوند.

### ۴.۵. Icon System

- کتابخانهٔ اصلی: **Remix Icon** (طبق ESLint فعلی؛ آیکون‌های `mdi`/`tabler` ممنوع‌اند؛ نواقص Legacy نظیر `mdi-checkbox` فقط SVGهای Alias Vuetify هستند و استثنا دارند).
- فایل `design-system/icons/action-icons.ts` mapping `action -> icon` و `status -> icon`.
- جهت آیکون‌های جهت‌دار (`arrow`, `chevron`, `back`) با Utility/کلاس منطقی و Flip در RTL، نه انتخاب دستی در هر صفحه.
- Icon-only Button: همیشه `aria-label` و Tooltip؛ عملیات‌های مبهم/حساس متن دارند.

### ۴.۶. Theme، Typography و Accessibility Standards

- Themeها: `light`, `dark`, `system` فعلی حفظ شوند؛ `theme.ts` فقط از `design-system/theme/vuetify-theme.ts` تغذیه شود؛ Themeهای آینده با افزودن Object جدید در Tokens، بدون تغییر صفحات.
- Accessibility baseline: WCAG 2.2 AA؛ Contrast AA، Keyboard complete، Visible Focus، Accessible Name، Semantic HTML، ARIA فقط در جای لازم، Dialog Focus Trap/Return Focus، Toast Live Region، Error Text همراه با رنگ، Reduced Motion، Target Size حداقل 44px در موبایل.
- RTL/LTR: استفاده از Logical Properties در SCSS/CSS (`margin-inline`, `padding-inline`, `inset-inline`)، تست هر دو Locale، عدم استفاده از کلاس‌های فیزیکی `ml/mr/pl/pr` (ESLint فعلی حفظ شود)، استفاده از `TaraLtrText` برای URL/شناسه/کد.

---

## ۵. کامپوننت‌های مشترک پیشنهادی

### ۵.۱. کامپوننت‌های موجود که باید گسترش یابند

| کامپوننت فعلی | اقدام پیشنهادی | اولویت |
|---|---|---|
| `TaraPageCard.vue` | افزودن Slots استاندارد `toolbar`, `filters`, `empty`, `error`, `footer`; پشتیبانی `loading`/`error` و Patternهای List/Detail | بالا |
| `TaraPageHeader.vue` + `useTaraBreadcrumbs` | افزودن Page Actions/Title/Description Slot؛ تکمیل Icon Mapping همهٔ مسیرها؛ حذف Importهای تکراری Layout | بالا |
| `TaraDialog.vue` + `TaraDialogActions.vue` | Header/Icon/Title/Body/Footer/Close استاندارد، Size Token، Focus و Escape/Backdrop Policy، `variant` برای Form/Confirm/Detail/Secret | بالا |
| `TaraFieldLabel.vue` + `TaraFieldHelp.vue` | Required Marker استاندارد، Help کوتاه Tooltip + Help طولانی Popover/Expander، اتصال به `aria-describedby` | بالا |
| `TaraDatePicker.vue` | حفظ کامل قابلیت شمسی/میلادی؛ تطبیق با Tokens/Density/Accessibility؛ استفاده به‌عنوان DatePicker استاندارد | متوسط |
| `TaraPagination.vue` | حفظ؛ افزودن حالت Server/Client و Count/Summary استاندارد | متوسط |
| `TaraEmptyState.vue` | افزودن `variant` (`empty`, `no-results`, `filtered`, `forbidden`, `unavailable`) و CTA | بالا |
| `TaraPublishPanel.vue`, `TaraConfigurationVersions.vue`, `TaraVersionCompare.vue` | فقط تطبیق با Action/Notification/Dialog/Status استاندارد؛ منطق Publish حفظ شود | متوسط |
| `TaraEnvironmentBar.vue` | تبدیل به Page Shell/Layout slot یا حفظ در Pattern استاندارد همهٔ صفحات | متوسط |
| `TaraConsoleHelp.vue` | حفظ؛ یکسان‌سازی جایگاه/Accessibility و استفاده منظم | پایین |
| `LinkForm.vue`, `RuleConditionEditor.vue` | استفاده از Field/Form/Action/Dialog استاندارد؛ حفظ کامل Logic و API | متوسط |

### ۵.۲. کامپوننت‌های جدید پیشنهادی (با نام‌گذاری هم‌راستا با `Tara*`)

| کامپوننت | مسئولیت / API خلاصه | نیاز | اولویت |
|---|---|---|---|
| `TaraActionButton.vue` | Action Map مرکزی؛ Props: `action`, `loading`, `disabled`, `size`, `icon`, `tooltip`, `variant` override محدود | جایگزینی/توسعه `TaraBtn*` و VBtnهای پراکنده | P1 |
| `TaraIconButton.vue` | دکمه آیکونی با Tooltip و `aria-label` اجباری؛ Wrapper سبک روی `IconBtn` | کمبود Label در دکمه‌های آیکونی | P1 |
| `TaraConfirmDialog.vue` | Confirm/Delete/Warning/Info/Bulk Confirmation با `entityName`, `consequence`, `danger`, `ack`, `confirmLoading` | حذف ۳۰+ الگوی Confirm دست‌ساز | P1 |
| `TaraNotifyHost.vue` + `useTaraNotify.ts` | Notification Queue: Success/Error/Warning/Info/Progress، Dedupe، Timeout قابل تنظیم، Retry، Live Region | حذف ۱۰۱ `showNotice` و Alertهای موقت | P1 |
| `TaraStatusBadge.vue` | Mapping وضعیت‌های ماژول به Status معنایی + Icon/Color/Text | `healthColor`/`statusColor`های پراکنده | P1 |
| `TaraFormActions.vue` | Footer استاندارد فرم/دیالوگ با ترتیب دکمه‌ها و Loading | یکسان‌سازی Footer فرم‌ها | P1 |
| `TaraSearchBox.vue` | Search با Debounce، Clear، Icon، Placeholder استاندارد، Aria | یکسان‌سازی جستجو | P1/P2 |
| `TaraFilterBar.vue` | Filterهای Responsive، Active Chips، Reset، Result Count | یکسان‌سازی فیلترها | P2 |
| `TaraDataTable.vue` | Wrapper استاندارد روی VDataTable با Loading/Empty/Error/No-Result/Toolbar/Actions/Responsive | جایگزینی ۶۴ VTable خام (به‌تدریج) | P1/P2 |
| `TaraActionMenu.vue` | منوی عملیات ردیف/کارت با Icon/Color/Danger/Disabled/Loading | یکسان‌سازی Row Actionها | P1/P2 |
| `TaraLoadingState.vue` / `TaraSkeleton.vue` | Spinner/Inline/Skeleton برای کارت/جدول/فرم | نبود Loading استاندارد | P2 |
| `TaraErrorState.vue` | خطای صفحه/بخش با Retry و پیام کاربرپسند | نبود Error State استاندارد | P2 |
| `TaraFormSection.vue` | گروه‌بندی فیلدها با عنوان/توضیح/Divider/Slotهای Advanced | یکسان‌سازی Layout فرم | P2 |
| `TaraPageTabs.vue` / `TaraBreadcrumb` (در صورت نیاز) | Tab/Sub Navigation و Breadcrumb استاندارد؛ Breadcrumb عملاً در `TaraPageHeader` است | یکسان‌سازی Navigation پیچیده مثل Gateway/Links | P2 |
| `TaraPermissionGuard.vue` | نمایش/پنهان‌سازی بر اساس Capability با Fallback/Forbidden State | یکسان‌سازی RBAC UI (بدون جایگزینی Backend) | P2 |
| `useTaraUnsavedChangesGuard` | Guard خروج با Dialog/Route Guard | فرم‌های دارای تغییر ذخیره‌نشده | P1/P2 |
| `TaraLtrText.vue` / Utility | نمایش امن URL/شناسه/کد در RTL | کاهش ۱۰۰+ `dir="ltr"` دستی | P2 |
| `components/catalog/*` (Internal UI Showcase) | صفحه `/design-system` فقط Admin/داخلی با نمونهٔ Tokens/Components/States | الزام Component Catalog | P3 (Phase 6) |

> **عدم ایجاد Wrapperهای غیرضروری:** برای `VTextField`, `VSelect`, `VSwitch`, `VCheckbox` Wrapper عمومی ساخته نمی‌شود؛ استاندارد آن‌ها از طریق Vuetify Defaults + `TaraFieldLabel/Help` + `TaraFormSection` + مستندات اعمال می‌شود. `TaraDatePicker` چون رفتار تقویم شمسی/میلادی دارد استثنای ارزشمند و Wrapper واقعی است.

---

## ۶. ماتریس صفحات و برنامهٔ Migration

راهنمای ستون‌ها: **نوع** = List / Detail / Dashboard / Settings / Management / Form / Report / Wrapper / Exception. **اولویت** = High / Medium / Low. همهٔ ۵۸ صفحه در این ماتریس ثبت شده‌اند.

### ۶.۱. Core (۲۰ صفحه)

| صفحه | نوع | شکاف اصلی Phase 0 | اولویت | فاز هدف |
|---|---|---|---|---|
| `pages/index.vue` | Dashboard | Layout `<div>` خام، VCard دست‌ساز، Alert بدون ARIA، متریک‌های کارت دستی | High | Phase 4 Wave 1 |
| `pages/clusters.vue` | List + Form Dialog | VCard خام، دکمه Add با `TaraBtnSecondary`، Row Action متنی، Alertهای بدون Live Region، Dialog Header/Footer دست‌ساز | High | Phase 4 Wave 1 |
| `pages/routes.vue` | List + Form Dialog | VCard خام، دکمه Add غیرهم‌راستا با Create استاندارد، VDataTable/EmptyState نسبتاً خوب اما Dialog/Alert استاندارد نیست | High | Phase 4 Wave 1 |
| `pages/configuration.vue` | Management / Detail | VCard خام، Error Handling ناقص در Load/Import/Export، Alert بدون ARIA، فرم Import با Dialog دست‌ساز | High | Phase 4 Wave 1 |
| `pages/nodes.vue` | Management / List | عنوان صفحه با `<h4>` دستی، VCard خام، VDataTable دوگانه، Alert/فرم ثبت نود و Dialogهای غیراستاندارد | High | Phase 4 Wave 1 |
| `pages/gateway.vue` | Management / Tabs | VTableهای خام متعدد، Hint انگلیسی Hardcoded، VCard خام، Tabs بدون الگوی مشترک، Empty/Loading ناقص | High | Phase 4 Wave 1 |
| `pages/settings.vue` | Settings / Form | VCard خام، Loading Spinner دستی، VForm طولانی بدون FormSection، Alertهای غیراستاندارد | High | Phase 4 Wave 1 |
| `pages/analytics.vue` | Report / Dashboard | Layout خام، VTable خام، رنگ‌های Chart Hardcoded، Empty/Loading Skeleton ناقص | Medium | Phase 4 Wave 2 |
| `pages/intelligence.vue` | Management | VCard/div خام، VTable خام، دکمه‌های Warn/Danger دستی، Empty/Loading ناقص | Medium | Phase 4 Wave 2 |
| `pages/maintenance.vue` | Management / Form / List | Layout خام، VTable خام، Cancel بدون Confirm/Error/Busy، Form Pattern ناقص | Medium | Phase 4 Wave 2 |
| `pages/releases.vue` | Management / Form | Layout خام، VAlert بدون ARIA، فرم/دکمه‌های Canary بدون Pattern استاندارد | Medium | Phase 4 Wave 2 |
| `pages/health.vue` | Detail / Status | TaraPageCard خوب است؛ Banner/Loading/Error و Accessibility و Badge استاندارد نیاز دارد | Low | Phase 4 Wave 2 |
| `pages/activities.vue` | Report / Log | TaraPageCard/VDataTable/EmptyState خوب؛ Filter/Search و Alert/Loading/Error و Responsive استاندارد شود | Low | Phase 4 Wave 2 |
| `pages/errors/index.vue` | Report / Log | VTable خام، VSnackbar محلی، EmptyState خوب؛ یکسان‌سازی Table/Alert/Search | Low | Phase 4 Wave 2 |
| `pages/profile.vue` | Settings / Form | TaraPageCard خوب؛ Input/Button/Alert و Guard تغییرات ذخیره‌نشده | Low | Phase 4 Wave 2 |
| `pages/login.vue` | Auth | Layout Login اختصاصی و قابل قبول؛ Label/Field/Button/Focus/Loading را با Form/Action استاندارد هم‌راستا کنید | Medium | Phase 4 Wave 2 |
| `pages/errors/public/[publicId].vue` | Public Detail | Layout Blank عمومی؛ استثنای مستند؛ فقط Typography/Alert/Token هم‌راستا | Low | Phase 5/Exception |
| `pages/login/oidc-callback.vue` | Auth Callback | Layout کوچک Blank؛ استثنای مستند؛ Spinner/Token استاندارد | Low | Phase 5/Exception |
| `pages/[...error].vue` | Error Page | صفحهٔ خطای عمومی؛ استثنای مستند؛ فقط Design Token و Accessibility | Low | Phase 5/Exception |
| `pages/second-page.vue` | Legacy Redirect | Redirect دموی قدیمی؛ کاندید حذف با تأیید در آینده | Low | Exception/Later |

### ۶.۲. Links (۳۸ صفحه)

| صفحه | نوع | شکاف اصلی Phase 0 | اولویت | فاز هدف |
|---|---|---|---|---|
| `pages/links/index.vue` | Dashboard | VTableهای خام متعدد، Empty Row دستی، Cards دست‌ساز | High | Phase 4 Wave 3 |
| `pages/links/list.vue` | List | الگوی نسبتاً بهتر؛ اما VTable/VDialog خام، `showNotice` محلی، Alertهای بدون Live Region، Row Action Menu دست‌ساز | High | Phase 4 Wave 3 |
| `pages/links/create.vue` | Create Wrapper | Wrapper خوب؛ Form Pattern/Error/Permission State باید استاندارد شود | High | Phase 4 Wave 3 |
| `pages/links/edit.vue` | Edit Wrapper | Wrapper کوچک؛ Form Guard/Error/Unsaved Changes ندارد | High | Phase 4 Wave 3 |
| `pages/links/[id].vue` | Detail | VDialog/VTable خام، Confirm محلی، `showNotice`، Alertهای بدون ARIA | High | Phase 4 Wave 3 |
| `pages/links/domains.vue` | Management / List | VDialogهای زیاد خام، Icon Button بدون Label در خط ۲۱۵، VTable خام | High | Phase 4 Wave 3 |
| `pages/links/categories.vue` | List / Dialog | VDialog/VTable خام، Form ساده بدون Help/Required استاندارد | High | Phase 4 Wave 3 |
| `pages/links/tags.vue` | List | VTable خام، رنگ Hardcoded `#3b82f6`، Feedback/Empty استاندارد ناقص | Medium | Phase 4 Wave 3 |
| `pages/links/analytics.vue` | Report | چند VTable خام، فیلترهای دست‌ساز، Empty/Loading ناقص | High | Phase 4 Wave 3 |
| `pages/links/settings.vue` | Settings / Form | Layout کارت‌های تودرتو، Form/Alert/Guard استاندارد | High | Phase 4 Wave 3 |
| `pages/links/secure.vue` | Management / Settings | Layout پیچیده، `showNotice` محلی، Alertهای زیاد، Form/Confirm استاندارد | Medium | Phase 4 Wave 3 |
| `pages/links/policies.vue` | Settings / Multi-card | چند TaraPageCard تودرتو، دکمه‌های اجرای Retention/Cache بدون Confirm/Status واضح، Alert محلی | Medium | Phase 4 Wave 3 |
| `pages/links/moderation.vue` | Management / List | VTable خام، `showNotice`، VDialog/Confirm/Empty استاندارد | Medium | Phase 4 Wave 3 |
| `pages/links/import.vue` | Import / Tool | VTableهای خام، Form/Upload/Result و Loading Progress استاندارد | Medium | Phase 4 Wave 3 |
| `pages/links/jobs.vue` | List / Detail | VTable خام، Empty/Error/Progress و Action Menu | Medium | Phase 4 Wave 3 |
| `pages/links/qr.vue` | Tool / Detail | VTable خام، Preview Layout دستی، رنگ QR استثنای فنی؛ Action/Download/Form استاندارد | Medium | Phase 4 Wave 3 |
| `pages/links/smart.vue` | Dashboard / Management (L3) | VTable خام، `.catch(() => [])` پنهان‌کنندهٔ خطا، `showNotice` محلی | Medium | Phase 4 Wave 4 |
| `pages/links/destinations.vue` | List / Dialog (L3) | VDialog/VTable خام، Form بزرگ در Dialog بدون Section/Unsaved Guard، Error State | Medium | Phase 4 Wave 4 |
| `pages/links/rules.vue` | List / Dialog / Builder (L3) | VDialog/VTable خام، `RuleConditionEditor` با Styleهای ثابت و Input/Select دست‌ساز | Medium | Phase 4 Wave 4 |
| `pages/links/simulator.vue` | Tool / Detail (L3) | VTableهای خام متعدد، Layout Trace اختصاصی، Empty/Error/Loading | Medium | Phase 4 Wave 4 |
| `pages/links/experiments.vue` | List / Dialog (L3) | VDialog/VTable خام، چند Dialog و Form پیچیده، `showNotice`، Error State | Medium | Phase 4 Wave 4 |
| `pages/links/health.vue` | Report / List (L3) | سه VDialog خام، سه VTable خام، `showNotice`، Status Chip دستی | Medium | Phase 4 Wave 4 |
| `pages/links/routing-history.vue` | List / Detail (L3) | VDialog/VTable خام، Trace/Dialog Detail، Alert/Loading | Medium | Phase 4 Wave 4 |
| `pages/links/enterprise-dashboard.vue` | Dashboard (L4) | VTable خام، Empty Tree/Table دستی، `showNotice` | Medium | Phase 4 Wave 4 |
| `pages/links/enterprise-policies.vue` | Management / List (L4) | دو VDialog خام، VTable خام، Form بزرگ، `showNotice` | Medium | Phase 4 Wave 4 |
| `pages/links/quotas.vue` | Management (L4) | چند VTable خام، Form دست‌ساز، Empty/Feedback | Medium | Phase 4 Wave 4 |
| `pages/links/applications.vue` | List / Dialog (L4) | دو VDialog خام، دو VTable خام، `showNotice`، Action Menu | Medium | Phase 4 Wave 4 |
| `pages/links/api-consumers.vue` | List / Dialog (L4) | سه VDialog خام، VTable خام، Secret Once/Dialog، `showNotice` | Medium | Phase 4 Wave 4 |
| `pages/links/campaigns/index.vue` | List / Dialog | VDialog/VTable خام، Form بزرگ، `showNotice` | Medium | Phase 4 Wave 4 |
| `pages/links/campaigns/[id].vue` | Detail / Edit | VTable خام، Form/Result/Validation دست‌ساز، `showNotice` | Medium | Phase 4 Wave 4 |
| `pages/links/utm-builder.vue` | Tool / Form | Layout دست‌ساز، Empty/Feedback/Loading استاندارد | Low | Phase 4 Wave 4 |
| `pages/links/conversions.vue` | List / Form | VTable خام، Form بدون Help/Validation یکپارچه، `showNotice` | Medium | Phase 4 Wave 4 |
| `pages/links/webhooks.vue` | List / Dialog | دو VDialog خام، VTable خام، Secret/Form/Confirm استاندارد | Medium | Phase 4 Wave 4 |
| `pages/links/webhook-deliveries.vue` | List / Detail | VDialog/VTable خام، Detail Dialog، `showNotice` | Medium | Phase 4 Wave 4 |
| `pages/links/notification-rules.vue` | List / Dialog | VDialog/VTable خام، Form/Validation استاندارد | Medium | Phase 4 Wave 4 |
| `pages/links/notification-history.vue` | List | VTable خام، Empty/Filter/Pagination استاندارد | Low | Phase 4 Wave 4 |
| `pages/links/scheduled-reports.vue` | List / Dialog | VDialog/VTable خام، Form/Validation/Unsaved Guard | Medium | Phase 4 Wave 4 |
| `pages/links/developer-docs.vue` | Documentation / Static | چند TaraPageCard و بلوک‌های کد؛ بیشتر محتوایی؛ Token/Typography/Responsive و Copy Button استاندارد | Low | Phase 4 Wave 4 |

---

## ۷. استثناها و تصمیم‌های معماری Phase 0

1. **Vuetify تنها UI Library:** PrimeVue یا کتابخانهٔ جدید اضافه نمی‌شود؛ Vuetify 3.10 و Iconify/Remix Icon مبنا هستند.
2. **Blank Layoutها:** `login.vue`، `login/oidc-callback.vue`، `errors/public/[publicId].vue` و `[...error].vue` به‌دلیل ماهیت عمومی/ورود می‌توانند Layout متفاوت داشته باشند، اما کامپوننت‌های داخلی و Tokens باید استاندارد Follow کنند.
3. **QR Black/White:** رنگ‌های `#000000/#FFFFFF` در `pages/links/qr.vue` برای خوانایی QR استثنای فنی مجاز است.
4. **UTM/Field Nameهای فنی:** نام‌هایی مثل `utm_source` عمداً LTR/انگلیسی می‌مانند و ترجمه نمی‌شوند.
5. **Componentهای Legacy قالب:** ۱۴ Dialog و چند کامپوننت قالب در Phase 0 حذف نمی‌شوند؛ ابتدا Deprecated علامت‌گذاری و در فازهای بعد با تأیید پاک‌سازی می‌شوند.
6. **منطق کسب‌وکار و API:** هیچ تغییر API، مدل داده، RBAC یا Workflow در این پروژه مجاز نیست؛ تغییرات UI فقط Presentation/Interaction هستند.
7. **تاریخ شمسی/میلادی:** رفتار فعلی (Jalali برای `fa` با اعداد فارسی، Gregorian برای `en`، و Modelهای داخلی Gregorian Local String) حفظ می‌شود.
8. **مدیریت دسترسی:** `AppPermissionGuard` در UI مکمل Backend است و جایگزین کنترل دسترسی سمت سرور نمی‌شود؛ سیاست‌های امنیتی فعلی حفظ می‌شوند.

---

## ۸. برنامهٔ فازبندی و اولویت‌بندی اجرا

| فاز | خروجی اصلی | کارهای کلیدی | معیار خروج |
|---|---|---|---|
| **Phase 0 — Audit (همین گزارش)** | `UI_UX_AUDIT_REPORT.md` | شناسایی معماری، شکاف‌ها، ماتریس ۵۸ صفحه، ریسک‌ها و برنامه | تأیید مالک محصول بر گزارش و اولویت‌ها |
| **Phase 1 — Design Foundation** | Tokens + Theme Mapping + Icon/Action/Status Maps | ایجاد `design-system/tokens`، CSS Variables، انتقال `theme.ts` به Theme Builder، Icon/Action/Status Map، اسکریپت‌های `lint:check`/`stylelint`، مستندات `DESIGN_TOKENS.md` و `DESIGN_SYSTEM.md` | Build/Typecheck سبز؛ Visual Diff حداقلی؛ هیچ Regression در صفحات基线 |
| **Phase 2 — Shared Components** | `TaraActionButton`, `TaraIconButton`, `TaraConfirmDialog`, `useTaraNotify`/Host، `TaraStatusBadge`, `TaraFormSection`, `TaraLoadingState`, `TaraErrorState`، گسترش `TaraDialog`/`TaraPageCard`/`TaraFieldLabel`/`TaraFieldHelp` | پیاده‌سازی + Component Test/Playwright سبک + مستندات API | کامپوننت‌ها در UI Showcase نمونه دارند؛ تست‌های Component/Typecheck موفق |
| **Phase 3 — Page Patterns** | الگوهای List/Detail/Form/Dashboard/Settings/Management | `TaraPageShell`/Header Actions، Toolbar/Filter/Table Pattern، Breadcrumb/Nav استاندارد، حفظ وضعیت لیست | الگوها مستند و در حداقل ۲ صفحهٔ نمونه پیاده‌سازی شده |
| **Phase 4 — Module Migration** | مهاجرت مرحله‌ای |
| ۴.۱ Wave 1 Core High | `index`, `clusters`, `routes`, `configuration`, `nodes`, `gateway`, `settings` | استفاده از کامپوننت‌های Phase 2/3، حفظ کامل Logic/API | E2E Core + Regression موفق |
| ۴.۲ Wave 2 Core Remaining | `analytics`, `intelligence`, `maintenance`, `releases`, `health`, `activities`, `errors`, `profile`, `login` | یکسان‌سازی Charts/Table/Forms/States/A11y | E2E/Visual موفق |
| ۴.۳ Wave 3 Links High | `links/index`, `list`, `create`, `edit`, `[id]`, `domains`, `categories`, `analytics`, `settings`, `policies`, `secure`, `moderation`, `import`, `jobs`, `qr` | حذف `showNotice` محلی، VDialog/VTable خام، Alertهای بدون ARIA | E2E Link-L2 موفق |
| ۴.۴ Wave 4 Links L3/L4 | ۱۸ صفحهٔ باقی‌ماندهٔ Links | استفاده از `TaraDataTable`, `TaraConfirmDialog`, `TaraActionMenu`, `TaraStatusBadge`, `TaraFieldLabel/Help` | E2E Link-L3/L4 موفق |
| **Phase 5 — QA** | گزارش QA، Screenshots قبل/بعد، تست‌ها | Build/Typecheck/Lint/Playwright همه Specها، RTL/LTR، Responsive، Keyboard/A11y، Regression CRUD، Memory/Console Errors | همهٔ تست‌های موجود + تست‌های جدید موفق یا Skip مستند؛ بدون Console Error |
| **Phase 6 — Governance** | مستندات کامل + Component Catalog + قواعد توسعه | تکمیل ۱۱ فایل `docs/ui-ux/*`، UI Showcase داخلی محافظت‌شده، Checklist Code Review، DoD Frontend، افزودن استاندارد به `AGENTS.md`, قواعد CI غیرشکننده | Catalog در محیط غیرعمومی قابل استفاده؛ Checklist در فرآیند PR؛ CI قواعد را اجرا می‌کند |

### ۸.۱. اولویت‌بندی فوری (پیشنهاد شروع فاز ۱)

1. **Tokens + Action Map + Icon Map + Status Map** (پایهٔ همهٔ کامپوننت‌ها)
2. **`TaraDialog` + `TaraConfirmDialog` + Notification Host** (بیشترین تکرار در ۱۷ صفحهٔ Links و Core)
3. **`TaraActionButton` + `TaraFormActions` + `TaraFieldLabel/Help`** (دکمه‌ها و فرم‌های پرتکرار)
4. **`TaraPageCard`/`TaraPageHeader` Page Shell + Empty/Error/Loading State**
5. **`TaraDataTable` + `TaraSearchBox` + `TaraFilterBar` + `TaraActionMenu`** (ماژول Links)
6. **`TaraStatusBadge` + `TaraMetricCard`**

---

## ۹. ریسک‌ها و کنترل‌ها

| ریسک | کنترل پیشنهادی |
|---|---|
| تغییر ظاهر ناخواسته یا Regression بصری | Visual Baseline قبل از Phase 1 و Screenshot Diff در Phase 5؛ تغییرات ابتدا در صفحات نمونه |
| شکستن Logic/API هنگام Refactor | ممنوعیت تغییر Serviceها و API Contracts؛ Component Wrapper فقط Presentation؛ تست‌های E2E موجود حفظ و تکمیل |
| تعداد زیاد صفحات Links | مهاجرت Wave-Based با PRهای کوچک؛ در هر Wave فقط یک Family از صفحات و یک مجموعه کامپوننت |
| تداخل با تغییرات هم‌زمان تیم | استفاده از Branch/PR کوچک، ثبت فایل‌های تغییرکرده در گزارش هر فاز، عدم تغییر فایل‌های غیرمرتبط |
| قواعد سخت‌گیرانه Lint باعث شکست Build موجود شود | ابتدا Baseline و قواعد جدید به‌صورت Warn/Review؛ فعال‌سازی Error فقط بعد از پاک‌سازی تدریجی |
| وابستگی جدید | عدم افزودن Package بدون تأیید؛ Stylelint/ESLint/Playwright موجود کافی است |
| Hardcoded Colors باقی‌مانده در Chartها | استفاده از `design-system/tokens` در JS و بازبینی Theme در هر دو حالت Light/Dark |
| A11y ناقص در Dialog/Toast | Checklist WCAG در PR Template و تست Keyboard/ARIA دستی + Playwright |

---

## ۱۰. جمع‌بندی Phase 0

- ساختار Frontend و کامپوننت‌های موجود بررسی شد؛ زیرساخت Vuetify/Theme/Date/RTL قابل نگه‌داری است، اما **Design System واحد وجود ندارد** و بدهی اصلی در این حوزه‌هاست: دکمه‌ها و Action Map، Dialogها، Notification، فرم‌ها/راهنماها، جدول‌ها/فیلترها، Loading/Empty/Error State، واژگان و پوشش تست‌ها.
- هیچ تغییر کدی در صفحات/کامپوننت‌ها در این فاز انجام نشد؛ تنها این گزارش در `docs/ui-ux/UI_UX_AUDIT_REPORT.md` ایجاد شد.
- برای شروع فاز ۱، پیشنهاد می‌شود مجموعهٔ Tokens + Action/Icon/Status Map + اسکریپت‌های QA غیرمخرب به‌عنوان اولین PR کوچک بررسی و تأیید شود.
