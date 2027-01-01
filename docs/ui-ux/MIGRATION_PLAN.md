# TARA UI/UX Migration Plan

مرجع ماتریس کامل صفحات و شدت مشکلات: `UI_UX_AUDIT_REPORT.md`.
وضعیت فعلی پیاده‌سازی و فایل‌های تغییرکرده: `IMPLEMENTATION_REPORT.md`.

## Phase 0 — Audit (انجام شد)

- ۵۸ صفحه بررسی شد (۲۰ Core + ۳۸ Links)، آمار واقعی کامپوننت‌ها/الگوها ثبت شد، ماتریس صفحه‌ها و ریسک‌ها در `UI_UX_AUDIT_REPORT.md` آماده است.

## Phase 1 — Design Foundation (انجام شد)

- Tokens در `src/TARA.Console/src/design-system/tokens/` ایجاد شد.
- `design-system/theme.ts` و Re-export در `plugins/vuetify/theme.ts` منبع واحد Theme شدند.
- Action Map (`actions.ts`)، Icon Map (`icons.ts`) و Status Map (`status.ts`) ایجاد شد.
- CSS Variables در `assets/styles/tokens.scss` و Import در `styles.scss` اضافه شد.
- اسکریپت‌های `lint:check` و `stylelint` به `package.json` اضافه شد (بدون افزودن Package).

## Phase 2 — Shared Components (انجام شد)

ایجاد/تکمیل‌شده: `TaraActionButton`, `TaraIconButton`, `TaraDialog` (Header/Footer استاندارد)، `TaraConfirmDialog`, `TaraNotifyHost` + `useTaraNotify`, `TaraStatusBadge`, `TaraDataTable`, `TaraActionMenu`, `TaraSearchBox`, `TaraFilterBar`, `TaraFormSection`, `TaraFormActions`, `TaraLoadingState`, `TaraErrorState`, `TaraEmptyState` (Variants)، `TaraPermissionGuard`, `TaraLtrText`, `useTaraUnsavedChangesGuard` + `TaraUnsavedChangesHost`.
`TaraBtnSave/Cancel/Danger/Secondary/Tonal` به Wrapper روی Action Map تبدیل شدند.

## Phase 3 — Page Patterns (انجام شد)

- الگوهای List/Detail/Form/Dashboard/Settings/Management در `DESIGN_SYSTEM.md` و `INTERACTION_PATTERNS.md` مستند شد.
- Layout/Page Header/Breadcrumb موجود حفظ و قواعد Header/Actions/States تثبیت شد.
- الگوی Form با `TaraFormSection`/`TaraFormActions`/Field Label/Help و Guard تغییرات ذخیره‌نشده تعریف و در `LinkForm` پیاده شد.

## Phase 4 — Module Migration

### تکمیل‌شده / نیمه‌تکمیل‌شده در این دور

| محدوده | وضعیت | توضیح |
|---|---|---|
| `pages/design-system.vue` + `/design-system` | کامل | Catalog داخلی Admin-only با محافظت Router Guard |
| `pages/clusters.vue` | کامل‌تر | ActionButton، DataTable، ErrorState؛ Dialogها از TaraDialog استفاده می‌کنند |
| `pages/routes.vue` | کامل‌تر | ActionButton، DataTable/EmptyState/ErrorState |
| `pages/nodes.vue` | کامل‌تر | ActionButton، DataTable، StatusBadge، ErrorState |
| `pages/settings.vue` | کامل‌تر | TaraPageCard، ActionButton، ErrorState، LoadingState |
| `pages/links/list.vue` | کامل‌تر | DataTable، ActionMenu، SearchBox، StatusBadge، Dialog استاندارد Confirm، Notification Host |
| `pages/links/categories.vue` | کامل | DataTable، Dialog استاندارد، ConfirmDialog، ActionButton، StatusBadge |
| `pages/links/tags.vue` | کامل | DataTable، ConfirmDialog، ActionButton، رنگ از Token |
| `components/links/LinkForm.vue` | کامل‌تر | FormActions، ActionButton، Unsaved Guard، Alertهای ARIA |
| `pages/links/create.vue` | کامل‌تر | PermissionGuard با حفظ `permission-denied` |
| `pages/links/[id].vue` | کامل‌تر | ConfirmDialog استاندارد، StatusBadge، TaraIconButton |
| `pages/analytics.vue` | جزئی | حذف رنگ‌های Hardcoded Chart با Fallback از Tokens |
| تمام صفحات Links دارای `showNotice` | کامل از نظر Notification | اعلان‌ها به `useTaraNotify`/Host سراسری منتقل شدند |
| تمام صفحات استفاده‌کننده از `TaraBtn*` | سازگار با Action Map | Wrapperها روی `TaraActionButton` سوار شدند |

### باقی‌مانده برای Waveهای بعدی (با اولویت)

این صفحات از Design Foundation، Theme، Notification Host و Wrapperهای دکمه بهره می‌برند اما بخشی از VTable/VDialogهای خام یا Layoutهای اختصاصی هنوز مهاجرت کامل نشده‌اند:

- **Core Wave 2:** `configuration`, `gateway`, `intelligence`, `maintenance`, `releases`, `health`, `activities`, `errors/index`, `profile`, `login` — تبدیل تدریجی VTable/VDialog خام، Heading/Layout و States.
- **Links Wave 3/4:** `domains`, `secure`, `policies`, `moderation`, `import`, `jobs`, `qr`, `analytics`, `settings` و صفحات L3/L4 (`smart`, `destinations`, `rules`, `simulator`, `experiments`, `health`, `routing-history`, `enterprise-*`, `quotas`, `applications`, `api-consumers`, `campaigns`, `utm-builder`, `conversions`, `webhooks`, `notification-*`, `scheduled-reports`, `developer-docs`) — تبدیل VTable/VDialog خام به `TaraDataTable`/`TaraActionMenu`/`TaraDialog`/`TaraConfirmDialog` و حذف `globalThis.confirm`/`prompt`.
- **Legacy:** حذف کامپوننت‌های قالب بدون استفاده پس از تأیید نهایی؛ حفظ `second-page`/صفحات Exception طبق Audit تا تصمیم مالک محصول.

## Phase 5 — Quality Assurance

- `npm run typecheck`: موفق (EXIT=0).
- `npm run build`: موفق (Vite build + PWA generateSW).
- تست‌های Backend/Integration مربوط به Proxy پیش‌تر موفق بوده‌اند؛ E2Eهای Playwright موجود نیازمند سرویس‌های محلی Control/Data Plane و Seed هستند و در این محیط اجرا نشدند (به‌عنوان اجرا‌نشده گزارش می‌شوند). برای اجرای آن‌ها از `scripts/Run-TaraLinkL1E2E.ps1` یا Runner موجود استفاده کنید.
- تست‌های دستی پیشنهادی پس از استقرار: `/links/list`، `/links/categories`، `/links/tags`، `/clusters`، `/routes`، `/nodes`، `/settings`، `/design-system` (با Admin و غیرAdmin)، RTL/LTR، Light/Dark، موبایل ۳۹۰px و کنسول بدون خطای جدید.

## Phase 6 — Governance (انجام شد)

- مستندات `docs/ui-ux/*` (۱۱ فایل) ایجاد/تکمیل شد.
- استانداردهای UI/UX در `AGENTS.md` ثبت شد.
- Component Catalog داخلی و محافظت‌شده `/design-system` اضافه شد.
- چک‌لیست Review در `UI_UX_REVIEW_CHECKLIST.md` آماده است.
- اسکریپت‌های `lint:check` و `stylelint` بدون تغییر وابستگی‌ها اضافه شد؛ اجرای Error-level آن‌ها روی کل کد قدیمی به‌دلیل بدهی موجود به‌صورت تدریجی/Review توصیه می‌شود تا Build فعلی نشکند.
