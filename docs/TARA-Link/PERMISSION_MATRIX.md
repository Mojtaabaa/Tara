# ماتریس Permission و RBAC — TARA Link

> نسخه: L0 / 2026-12-27 — وضعیت: طراحی پیشنهادی برای پیاده‌سازی Additive  
> وضعیت موجود TARA: نقش‌ها `Admin`, `Viewer`, `TenantOperator`, `Node` (`TARA.Contracts/Security/TaraRoles.cs`)؛ Policyها `TaraViewer`, `TaraAdmin`, `TaraTenantGateway`, `TaraNode`؛ JWT فقط Role Claim دارد.

## ۱. Permission Catalog (پیشنهادی)

| Permission | توضیح | فاز |
| --- | --- | --- |
| `links.view` | مشاهده لیست/جزئیات لینک | L1 |
| `links.create` | ایجاد لینک و Duplicate | L1 |
| `links.update` | ویرایش لینک | L1 |
| `links.delete` | حذف منطقی لینک | L1 |
| `links.restore` | بازیابی لینک حذف‌شده | L1 |
| `links.enable` | فعال‌سازی لینک | L1 |
| `links.disable` | غیرفعال‌سازی لینک | L1 |
| `links.bulk.manage` | عملیات گروهی، Import/Bulk Update/Delete | L1 (Bulk Enable/Disable) / L2 |
| `links.domains.view` | مشاهده دامنه‌ها | L1 |
| `links.domains.manage` | ایجاد/ویرایش/حذف دامنه | L1 |
| `links.domains.verify` | تأیید مالکیت دامنه (TXT/Admin) | L1 |
| `links.analytics.view` | مشاهده داشبورد و گزارش‌ها | L1 |
| `links.analytics.export` | خروجی CSV/Excel و گزارش‌ها | L2 |
| `links.qrcode.generate` | تولید/دانلود/گروهی QR | L2 |
| `links.routing.view` | مشاهده مقصدها/قوانین/سلامت/آزمون‌ها | L3 |
| `links.routing.manage` | مدیریت مقصد/قانون/آزمون/سلامت | L3 |
| `links.routing.publish` | انتشار تغییرات Routing/Experiment (شاید همان Publish) | L3 |
| `links.experiments.manage` | مدیریت A/B (زیرمجموعه routing.manage) | L3 |
| `links.campaigns.manage` | مدیریت کمپین‌ها و UTM | L4 |
| `links.security.manage` | Blocklist/Quarantine/سیاست امنیتی/Abuse | L1 (سیاست پایه) / L2 |
| `links.tenants.manage` | سیاست/Quota/Tenant Service Link | L4 |
| `links.integrations.manage` | مدیریت یکپارچه‌سازی‌ها/API Consumers | L4 |
| `links.webhooks.manage` | مدیریت Webhook و Delivery/Retry | L4 |
| `links.settings.manage` | تنظیمات ماژول (Slug/Redirect/Retention/Reserved) | L1 |
| `links.audit.view` | مشاهده Activity/Audit مرتبط با Link | L1 (استفاده از API موجود + فیلتر) |

## ۲. نقش‌های پیشنهادی و نگاشت

| Role | Permissionهای اصلی | معادل/نگاشت فعلی |
| --- | --- | --- |
| **Link Administrator** | همه `links.*` | زیرمجموعه `Admin` (Admin همه را دارد) |
| **Link Manager** | view/create/update/delete/restore/enable/disable/bulk, domains.view/manage/verify, analytics.view/export, qrcode, routing.*, experiments, campaigns, security.manage, settings.manage, audit.view | زیرمجموعه `Admin` یا نقش جدید در L4 |
| **Link Creator** | view, create, update (محدود به لینک‌های خود/تیم؟ پیش‌فرض سازمان)، enable/disable, qrcode | نقش جدید یا از `TenantOperator` |
| **Link Analyst** | view, analytics.view, analytics.export, qrcode | نقش جدید |
| **Link Viewer** | view, domains.view, analytics.view, routing.view | نگاشت `Viewer` فعلی (فقط خواندن) |
| **Link API Consumer** | Scopeهای محدود API (مثلاً `links.create`, `links.view`, `links.domains.view`, `links.analytics.view`) | L4 `LinkApiConsumers` (بدون دسترسی Management UI) |
| **TenantOperator (فعلی)** | همه Permissionهای Link در محدوده Tenant خود (به‌جز settings/tenant management؟ تصمیم: view/create/update/delete/domains/manage/verify/analytics/routing view/manage در Tenant خود) | حفظ نقش موجود با Claimهای Permission محدود به Tenant |
| **Admin (فعلی)** | همه Permissionها در همه Environment/Tenant | حفظ کامل رفتار فعلی |

## ۳. ماتریس Permission × Role

راهنما: ✅ مجاز — ❌ ممنوع — ◐ محدود به Tenant/مالکیت خود — `A` فقط Admin محیط.

| Permission | Admin | Viewer | TenantOperator | Link Admin | Link Manager | Link Creator | Link Analyst | Link Viewer | API Consumer |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| links.view | ✅ | ✅ | ◐ | ✅ | ✅ | ✅ | ✅ | ✅ | Scope |
| links.create | ✅ | ❌ | ◐ | ✅ | ✅ | ✅ | ❌ | ❌ | Scope |
| links.update | ✅ | ❌ | ◐ | ✅ | ✅ | ◐ | ❌ | ❌ | Scope |
| links.delete | ✅ | ❌ | ◐ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| links.restore | ✅ | ❌ | ◐ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| links.enable / disable | ✅ | ❌ | ◐ | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| links.bulk.manage | ✅ | ❌ | ◐ | ✅ | ✅ | ◐ | ❌ | ❌ | ❌ |
| links.domains.view | ✅ | ✅ | ◐ | ✅ | ✅ | ✅ | ✅ | ✅ | Scope |
| links.domains.manage | ✅ | ❌ | ◐ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| links.domains.verify | ✅ | ❌ | ❌ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| links.analytics.view | ✅ | ✅ | ◐ | ✅ | ✅ | ✅(خود) | ✅ | ✅ | Scope |
| links.analytics.export | ✅ | ❌ | ◐ | ✅ | ✅ | ❌ | ✅ | ❌ | ❌ |
| links.qrcode.generate | ✅ | ❌ | ◐ | ✅ | ✅ | ✅ | ✅ | ❌ | Scope |
| links.routing.view | ✅ | ✅ | ◐ | ✅ | ✅ | ❌ | ✅ | ✅ | ❌ |
| links.routing.manage | ✅ | ❌ | ◐ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| links.routing.publish | ✅ | ❌ | ❌ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| links.experiments.manage | ✅ | ❌ | ◐ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| links.campaigns.manage | ✅ | ❌ | ◐ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| links.security.manage | ✅ | ❌ | ❌ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| links.tenants.manage | ✅ | ❌ | ❌ | ✅(A) | ❌ | ❌ | ❌ | ❌ | ❌ |
| links.integrations.manage | ✅ | ❌ | ❌ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| links.webhooks.manage | ✅ | ❌ | ◐ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| links.settings.manage | ✅ | ❌ | ❌ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| links.audit.view | ✅ | ✅ | ◐ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |

## ۴. نحوه اعمال در Backend

- **Permission Claim:** هنگام صدور JWT (و OIDC Role Mapper) Claim `tara_perm` (چندمقداری) از نگاشت Role → Permission تولید می‌شود. Policyهای Link با Requirement بررسی `tara_perm` یا Fallback Role انجام می‌شوند:
  - `Admin` → همه Permissionها (Backward Compatible با تست‌های فعلی).
  - `Viewer` → فقط Permissionهای خواندنی (`links.view`, `links.domains.view`, `links.analytics.view`, `links.routing.view`, `links.audit.view`).
  - `TenantOperator` → Permissionهای ◐ با محدودیت Tenant Claim.
- **نبود Claim در Tokenهای قدیمی:** برای سازگاری، AuthorizationHandler می‌تواند Role را به Permission نگاشت کند؛ پس از استقرار، توکن‌های جدید Claim دارند.
- **Tenant Scoping:** در Application Service یک `LinkRequestContext` شامل `EnvironmentId`, `TenantId`, `IsAdmin`, `User`, `TraceId` ساخته می‌شود؛ همه Queryها به `TenantId` محدود می‌شوند مگر Admin.
- **کنترل سمت سرور اجباری:** مخفی کردن منو/دکمه فقط UX است؛ هر Controller/Endpoint باید Policy و Tenant Scope داشته باشد.
- **Feature Flag:** در حالت خاموش، Endpointهای Link پیش از Authorization یا پس از آن `404`/`503` برمی‌گردانند؛ Policyها حذف نمی‌شوند.
- **Audit:** تغییرات Permission/Role و عملیات Link در Audit ثبت می‌شوند؛ Redaction فیلدهای حساس اجباری است.
- **UI:** منوی Link بر اساس Flag و Permissionهای برگشتی از پروفایل/Endpoint قابلیت‌ها (یا Claimهای Token) نمایش داده می‌شود؛ مسیرهای پنهان همچنان در Backend محافظت می‌شوند.

## ۵. تست‌های الزامی Permission

1. Viewer در همه Writeها → `403` و Audit با Outcome=`Forbidden`.
2. TenantOperator با ID/دامنه Tenant دیگر → `404/403` و عدم افشای وجود.
3. Admin می‌تواند همه Tenantها را ببیند/مدیریت کند.
4. API Consumer فقط Scope مجاز را دارد؛ Scope دیگر → `403`.
5. Claimهای Permission جعل‌شده در Token امضاشده توسط سرور قابل تولید نیست؛ امضای JWT بررسی می‌شود.
6. کاربر Anonymous → `401`.
7. Endpointها با Flag خاموش → رفتار تعیین‌شده (`404/503`) برای همه نقش‌ها.
8. UI منو/دکمه‌ها با Permission هم‌خوان است ولی تست امنیتی بر Backend متمرکز است.

## L2 Permission Enforcement Update (2026-12-28)

L2 added/changed enforced permissions and policies:

| Permission | Policy | Used For |
| --- | --- | --- |
| `links.analytics.export` | `TaraLinkAnalyticsExport` | Advanced analytics CSV/XLSX export |
| `links.qrcode.generate` | `TaraLinkQrCode` | QR preview/download, bulk QR ZIP |
| `links.security.manage` | `TaraLinkSecurityManage` | Quarantine/release, blocklist list/add/delete, abuse report list/resolve |
| `links.update` | existing `TaraLinkUpdate` | Security settings GET? GET uses View; password/usage/access-policy PUT/DELETE use Update |
| `links.bulk.manage` | existing `TaraLinkBulk` | Bulk create/update/restore, import/export/jobs/error report/download, job cancel |
| `links.settings.manage` | existing `TaraLinkSettingsManage` | QR template create/update/delete, rollup/backfill/retention/cache/pipeline admin; template list uses View |
| `links.create` | existing `TaraLinkCreate` | Abuse report creation by authenticated caller |
| `links.analytics.view` | existing `TaraLinkAnalyticsView` | Advanced analytics query |

Role mapping note: `Viewer` has analytics view but no export/create/update/security; `TenantOperator` has link CRUD/bulk/analytics view but no security.manage/analytics.export in current catalog unless explicitly granted; `LinkManager`/`LinkAdministrator`/`Admin` include `links.security.manage` and export per catalog. Feature flags further gate UI/capability display (`LinkCapabilitiesDto.Features`). Tenancy/environment scoping is enforced in services for blocklist, abuse reports, jobs, QR templates and security settings; internal resolver endpoints authenticate with node key (`X-Tara-Link-Node-Key`), not user JWT.

## L3 Permission Enforcement Update (2026-12-28)

| Permission | Policy | Used For |
| --- | --- | --- |
| `links.routing.view` | `TaraLinkRoutingView` | GET destinations/policy/rules/experiments/health policies/health overview/history/traces; POST simulate; health policy/destination reads |
| `links.routing.manage` | `TaraLinkRoutingManage` | POST/PUT/DELETE destinations, rules, reorder, routing policy update, experiment create/update/delete/transitions/winner, health policy create/update/delete, health override/probe |
| `links.routing.publish` | `TaraLinkRoutingPublish` | `POST /link-routing/validate` snapshot compilation validation |
| `links.analytics.view` | `TaraLinkAnalyticsView` (existing) | `GET /links/{linkId}/experiments/{experimentId}/analytics` |
| `links.update` | `TaraLinkUpdate` (existing) | `POST /links/{linkId}/experiments/{experimentId}/conversions` |

Role mapping (from `LinkPermissionCatalog`): `Admin` all; `LinkManager` includes RoutingView/RoutingManage/RoutingPublish; `Viewer` and `LinkAnalyst` include RoutingView + AnalyticsView only; `TenantOperator` includes RoutingView only (tenant-scoped reads/simulate, no routing manage/publish); `LinkCreator` lacks routing permissions. All L3 mutations enforce Environment/Tenant scope in services; UI hides/disables controls without permission/capability; feature flags `routing`, `routingExperiments`, `routingHealth` exposed via `/link-capabilities` default off.

## L4 Addendum (2026-12-28) - L4 Permissions

New permissions registered in `TaraPermissions`/`LinkPermissionCatalog`/ASP.NET policies:
- `links.campaigns.manage` (CampaignsManage policy) - campaign CRUD, status, links, UTM, analytics.
- `links.tenants.manage` (TenantsManage policy) - enterprise policies CRUD/effective/usage, automation run.
- `links.integrations.manage` (IntegrationsManage policy) - API consumers CRUD/rotate/state/usage, notification rules CRUD, notification list.
- `links.webhooks.manage` (WebhooksManage policy) - webhook subscriptions, deliveries, replay, stats, test.
- `links.experiments.manage` (existing L3 permission) remains for experiments; L4 uses existing `links.view`, `links.update`, `links.analytics.view`, `links.analytics.export` for applications/ownership/conversions/reports/dashboard.

Role mapping (as implemented in `LinkPermissionCatalog`): Admin / LinkAdministrator = all; LinkManager = includes campaigns.manage, webhooks.manage, analytics.export, etc. (not tenants.manage/integrations.manage); TenantOperator = webhooks.manage + link update/view/analytics view (tenant-scoped, not policies/consumers/campaigns); LinkAnalyst = view/analytics view+export (scheduled report read/write/download) but not campaign/webhook/integration/tenant management; LinkCreator = view/create/update/enable/disable/analytics view/QR; Viewer = view/domains view/analytics view/routing view/audit view (read-only UI, no create/run/download/automation). Backend policies remain authoritative; UI controls are hidden/disabled based on `/link-capabilities` permissions and features. API consumer scopes use the same permission names and are further restricted by environment/tenant scoping.

## RC Addendum (2026-12-28)

- Permission matrix re-checked against implementation: tenant-scoped `links.tenants.manage` cannot run environment-wide lifecycle automation (`POST /link-enterprise/automation/run` now requires non-tenant-scoped access); `inactive-links` and dashboard/usage aggregates enforce tenant scope.
- API consumers still only receive configured permission scopes; key prefix increased to 8 random bytes (16 hex) + 32-byte secret SHA-256 hash; constant-time compare; activation/revocation/rotation/IP/expiry unchanged.
- No new permission names added in RC; existing `links.campaigns.manage/tenants.manage/integrations.manage/webhooks.manage`, view/update/analytics view/export permissions remain authoritative. Viewer/tenant/link roles mapping unchanged (code review + E2E). Details `FINAL_SECURITY_REVIEW.md`.