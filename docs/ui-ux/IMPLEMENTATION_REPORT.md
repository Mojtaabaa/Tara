# TARA UI/UX Implementation Report

تاریخ: ۳۱ دسامبر ۲۰۲۶ (نسخهٔ فعلی کنسول: Vuetify 3.10 / Vue 3.5)

## ۱. فازهای اجراشده

### Phase 0 — Audit
- گزارش کامل در `docs/ui-ux/UI_UX_AUDIT_REPORT.md` (۵۸ صفحه، آمار واقعی الگوها، ماتریس صفحات، ریسک‌ها).

### Phase 1 — Design Foundation
- ایجاد `src/TARA.Console/src/design-system/tokens/colors.ts`، `typography.ts`، `metrics.ts`، `index.ts`.
- ایجاد `src/TARA.Console/src/design-system/theme.ts` و تبدیل `plugins/vuetify/theme.ts` به Re-export منبع واحد.
- ایجاد `design-system/actions.ts` (Action Map کامل)، `icons.ts` (Icon Map عملیات/وضعیت) و `status.ts` (Status Map).
- ایجاد `src/TARA.Console/src/assets/styles/tokens.scss` با CSS Variables Semantic/Sizing/Spacing/Radius/Elevation/Motion/Z-Index و Import در `styles.scss`.
- افزودن اسکریپت‌های `lint:check` و `stylelint` به `package.json` بدون افزودن وابستگی جدید.

### Phase 2 — Shared Components
**ایجادشده:**
- `components/tara/TaraActionButton.vue`
- `components/tara/TaraIconButton.vue`
- `components/tara/TaraConfirmDialog.vue`
- `components/tara/TaraNotifyHost.vue` + `composables/useTaraNotify.ts` (نصب سراسری در `App.vue`)
- `components/tara/TaraStatusBadge.vue`
- `components/tara/TaraDataTable.vue`
- `components/tara/TaraActionMenu.vue`
- `components/tara/TaraSearchBox.vue`
- `components/tara/TaraFilterBar.vue`
- `components/tara/TaraFormSection.vue`
- `components/tara/TaraFormActions.vue`
- `components/tara/TaraLoadingState.vue`
- `components/tara/TaraErrorState.vue`
- `components/tara/TaraPermissionGuard.vue`
- `components/tara/TaraLtrText.vue`
- `components/tara/TaraUnsavedChangesHost.vue` + `composables/useTaraUnsavedChangesGuard.ts` (نصب سراسری در `App.vue`)

**تکمیل‌شده:**
- `components/tara/TaraDialog.vue`: Header/Title/Icon/Close/Type/Footer استاندارد با حفظ سازگاری کامل با Slot خام قبلی و `z-index` از Tokens.
- `components/tara/TaraEmptyState.vue`: افزودن `variant` (`empty|no-results|filtered|forbidden|unavailable`)، `role=status` و عنوان پیش‌فرض no-results.
- `components/tara/TaraBtnSave.vue`، `TaraBtnCancel.vue`، `TaraBtnDanger.vue`، `TaraBtnSecondary.vue`، `TaraBtnTonal.vue`: تبدیل به Wrapper روی `TaraActionButton` (حفظ API قبلی).

### Phase 3 — Page Patterns
- مستندسازی کامل در `DESIGN_SYSTEM.md`، `UI_UX_STANDARD.md`، `INTERACTION_PATTERNS.md`، `DESIGN_TOKENS.md`.
- الگوی Form با `TaraFormSection`/`TaraFormActions`/Guard تغییرات ذخیره‌نشده در `LinkForm` پیاده شد.

### Phase 4 — Module Migration
- `pages/design-system.vue` + Router Guard `requiresAdmin` در `plugins/1.router/guards.ts` اضافه شد (Catalog داخلی فقط Admin).
- `pages/clusters.vue`: `TaraActionButton`, `TaraDataTable`, `TaraErrorState`, Empty State استاندارد.
- `pages/routes.vue`: `TaraActionButton`, `TaraDataTable` loading، `TaraErrorState`.
- `pages/nodes.vue`: `TaraActionButton`, `TaraDataTable`, `TaraStatusBadge`, `TaraErrorState` (به‌همراه کلید Locale جدید `nodes.empty`).
- `pages/settings.vue`: `TaraPageCard`, `TaraActionButton`, `TaraErrorState`, `TaraLoadingState`.
- `pages/links/list.vue`: `TaraPageCard`, `TaraDataTable`, `TaraActionMenu`, `TaraSearchBox`, `TaraStatusBadge`, `TaraDialog` استاندارد Confirm، `useTaraNotify`.
- `pages/links/categories.vue` و `pages/links/tags.vue`: `TaraDataTable`, `TaraDialog`, `TaraConfirmDialog`, `TaraActionButton`, `TaraStatusBadge`؛ حذف `globalThis.confirm` و رنگ Hardcoded در Tags.
- `components/links/LinkForm.vue`: `TaraFormActions`, `TaraActionButton`, Alertهای ARIA، `useTaraUnsavedChangesGuard`, حفظ کامل Test IDها و API.
- `pages/links/create.vue`: `TaraPermissionGuard` با حفظ `data-testid="permission-denied"`.
- `pages/links/[id].vue`: Confirm استاندارد با `TaraDialog`/`TaraActionButton`، `TaraStatusBadge`, `TaraIconButton`.
- همهٔ صفحات Links که `showNotice` محلی داشتند + Composableهای `useLinkL3/useLinkL4`: انتقال به `useTaraNotify()` و Host سراسری؛ Alertهای `notice` قدیمی دیگر استفاده نمی‌شوند ولی برای سازگاری DOM باقی مانده‌اند.
- `pages/analytics.vue`: حذف Fallbackهای Hex رنگ Chart و استفاده از Tokens.

### Phase 5 — QA (نتایج واقعی)
- `npm run typecheck`: **موفق** (EXIT=0).
- `npm run build`: **موفق** (EXIT=0، Vite build + PWA generateSW؛ پیش‌cache ۲۵۸ ورودی).
- بررسی JSON زبان‌ها (`fa.json` و `en.json`): معتبر.
- تست‌های E2E موجود Playwright در این دور اجرا نشدند، زیرا به سرویس‌های محلی Control/Data Plane، SQL و Seed وابسته‌اند و در این محیط اجرا نشده‌اند؛ این مورد به‌عنوان **اجرا‌نشده** ثبت می‌شود، نه موفق. اجرای آن‌ها از طریق Runnerهای موجود (`scripts/Run-TaraLinkL1E2E.ps1` و Specهای `e2e/`) پس از بالا آوردن سرویس‌ها انجام شود.
- تست‌های Backend مربوط به Proxy fix قبلی در این Worktree همچنان معتبرند و تغییر جدیدی در Backend/API انجام نشده است.

### Phase 6 — Governance
- تمام ۱۱ مستند `docs/ui-ux/` ایجاد/تکمیل شد:
  - `UI_UX_AUDIT_REPORT.md`
  - `UI_UX_STANDARD.md`
  - `DESIGN_SYSTEM.md`
  - `DESIGN_TOKENS.md`
  - `COMPONENT_CATALOG.md`
  - `INTERACTION_PATTERNS.md`
  - `UI_TERMINOLOGY.md`
  - `ACCESSIBILITY_GUIDELINES.md`
  - `MIGRATION_PLAN.md`
  - `UI_UX_REVIEW_CHECKLIST.md`
  - `IMPLEMENTATION_REPORT.md`
- بخش UI/UX به `AGENTS.md` اضافه شد.
- صفحهٔ Component Catalog (`/design-system`) فقط برای Admin در دسترس است.

## ۲. فایل‌های اصلی تغییرکرده/ایجادشده

```text
docs/ui-ux/*.md (11 files)
AGENTS.md
src/TARA.Console/package.json
src/TARA.Console/src/App.vue
src/TARA.Console/src/design-system/**
src/TARA.Console/src/assets/styles/tokens.scss
src/TARA.Console/src/assets/styles/styles.scss
src/TARA.Console/src/plugins/vuetify/theme.ts
src/TARA.Console/src/plugins/1.router/guards.ts
src/TARA.Console/src/locales/fa.json
src/TARA.Console/src/locales/en.json
src/TARA.Console/src/composables/useTaraNotify.ts
src/TARA.Console/src/composables/useTaraUnsavedChangesGuard.ts
src/TARA.Console/src/composables/useLinkL3.ts
src/TARA.Console/src/composables/useLinkL4.ts
src/TARA.Console/src/components/tara/TaraActionButton.vue
src/TARA.Console/src/components/tara/TaraIconButton.vue
src/TARA.Console/src/components/tara/TaraDialog.vue
src/TARA.Console/src/components/tara/TaraDialogActions.vue (موجود، استفاده می‌شود)
src/TARA.Console/src/components/tara/TaraConfirmDialog.vue
src/TARA.Console/src/components/tara/TaraNotifyHost.vue
src/TARA.Console/src/components/tara/TaraStatusBadge.vue
src/TARA.Console/src/components/tara/TaraDataTable.vue
src/TARA.Console/src/components/tara/TaraActionMenu.vue
src/TARA.Console/src/components/tara/TaraSearchBox.vue
src/TARA.Console/src/components/tara/TaraFilterBar.vue
src/TARA.Console/src/components/tara/TaraFormSection.vue
src/TARA.Console/src/components/tara/TaraFormActions.vue
src/TARA.Console/src/components/tara/TaraLoadingState.vue
src/TARA.Console/src/components/tara/TaraErrorState.vue
src/TARA.Console/src/components/tara/TaraEmptyState.vue
src/TARA.Console/src/components/tara/TaraPermissionGuard.vue
src/TARA.Console/src/components/tara/TaraLtrText.vue
src/TARA.Console/src/components/tara/TaraUnsavedChangesHost.vue
src/TARA.Console/src/components/tara/TaraBtnSave.vue / Cancel / Danger / Secondary / Tonal
src/TARA.Console/src/components/links/LinkForm.vue
src/TARA.Console/src/components/AvatarCropDialog.vue
src/TARA.Console/src/pages/design-system.vue
src/TARA.Console/src/pages/clusters.vue
src/TARA.Console/src/pages/routes.vue
src/TARA.Console/src/pages/nodes.vue
src/TARA.Console/src/pages/settings.vue
src/TARA.Console/src/pages/analytics.vue
src/TARA.Console/src/pages/links/list.vue
src/TARA.Console/src/pages/links/categories.vue
src/TARA.Console/src/pages/links/tags.vue
src/TARA.Console/src/pages/links/create.vue
src/TARA.Console/src/pages/links/[id].vue
src/TARA.Console/src/pages/links/{import,jobs,moderation,policies,qr,secure,api-consumers,...}.vue (Notification migration)
```

## ۳. موارد باقی‌مانده و استثناها

- بخشی از صفحات Core و اکثر صفحات L3/L4 هنوز از `VTable`/`VDialog` خام استفاده می‌کنند؛ در `MIGRATION_PLAN.md` با اولویت ثبت شده‌اند. آن‌ها از Theme/Tokens/Notification Host فعلی بهره می‌برند اما نیاز به Wave مهاجرت بعدی دارند.
- `pages/links/domains.vue` هنوز از `globalThis.prompt` برای ویرایش اطلاعات TLS و `globalThis.confirm` برای حذف استفاده می‌کند؛ تبدیل آن به Dialog/Confirm استاندارد در Wave بعدی پیشنهاد می‌شود.
- ۱۴ کامپوننت Legacy قالب در `components/dialogs/` به‌دلیل ریسک حذف بدون تأیید باقی مانده‌اند و در Catalog رسمی نیستند.
- `pages/second-page.vue` Redirect دموی قدیمی و صفحات Blank عمومی به‌عنوان Exception مستند باقی مانده‌اند.
- E2Eهای Playwright در این دور اجرا نشدند (نیازمند سرویس‌های محلی) و باید در گام QA استقرار اجرا شوند؛ هیچ نتیجهٔ موفقیتی برای آن‌ها ادعا نمی‌شود.
- کامپوننت `TaraFilterBar` آماده است اما هنوز در صفحات مهاجرت‌شده استفاده نشده و در Waveهای بعدی برای فیلترهای پیشرفته به‌کار می‌رود.
