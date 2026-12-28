# قرارداد API — TARA Link

> نسخه: L0 / 2026-12-27 — وضعیت: پیشنهادی (بدون پیاده‌سازی)  
> پایه: `docs/Markdown/05_API_Contract.md` و Controllerهای موجود (`/api/v1/environments/{environmentId}/...`)  
> قرارداد ماشینی MVP: [`openapi.yaml`](openapi.yaml)

## ۱. قواعد مشترک

- **Base Path:** `/api/v1/environments/{environmentId}/...` مطابق Convention موجود TARA (به‌جای `/api/v1/links` پیشنهادی سند اولیه). این نگاشت در بخش ۳ آمده است.
- **Format:** JSON UTF-8؛ زمان‌ها ISO-8601 UTC (`Z`)؛ شناسه‌ها `uuid`.
- **Authentication:** JWT Bearer (همان `JwtBearer` موجود) یا OIDC؛ در L4 API Consumer با `X-Api-Key` یا OAuth Scope (نیازمند طراحی Additive). Nodeها با mTLS/JWT Node.
- **Authorization:** Permission-based Claim (`links.*`) با Fallback نقش‌های موجود؛ `Admin` همه، `Viewer` فقط خواندن، `TenantOperator` محدود به Tenant خود. جدول کامل در `PERMISSION_MATRIX.md`.
- **Tenant Scope:** `Admin` می‌تواند `tenantId` را در Query/Body تعیین کند؛ `TenantOperator` همیشه به Tenant Claim خود محدود است و تلاش برای دسترسی دیگر `403`/`404` (بدون افشای وجود).
- **Versioning:** مسیر `/api/v1` ثابت؛ تغییرات Additive. Breaking فقط با `/api/v2` طبق سیاست موجود. Endpointهای جدید پشت Feature Flag `Tara:Link:Enabled` هستند؛ در حالت خاموش `404` (یا `503` با کد `link_feature_disabled`؛ تصمیم نهایی در L1 ثبت می‌شود).
- **Idempotency:** برای `POST /links`، `POST /links/bulk/*`، `POST /link-domains` و عملیات Job در L2: هدر `Idempotency-Key` اختیاری/توصیه‌شده؛ محدوده Actor + Endpoint + Environment؛ تکرار با Payload یکسان همان پاسخ قبلی (Replay) و Payload متفاوت `409 Conflict`.
- **Optimistic Concurrency:** در `PUT/PATCH` موجودیت‌های ویرایش‌پذیر، `If-Match` با ETag برگشتی از GET/PUT الزامی است؛ نبود هدر `428`، عدم تطابق `412`.
- **Pagination:** `page` (۱-based، پیش‌فرض ۱) و `pageSize` (۱..۱۰۰، پیش‌فرض ۲۰/۵۰)؛ پاسخ شامل `items`, `page`, `pageSize`, `total`. برای لیست‌های بزرگ `cursor` در آینده Additive.
- **Filtering/Sorting:** Query Parameterهای صریح (`q`, `status`, `domainId`, `categoryId`, `tagId`, `tenantId`, `fromUtc`, `toUtc`, `sortBy`, `sortDir=asc|desc`)؛ Whitelist برای `sortBy`؛ بدون Dynamic SQL.
- **Problem Details:** خطاها با `application/problem+json` (RFC 7807) شامل `type`, `title`, `status`, `detail`, `instance`, `traceId`, `errors` (برای Validation). هیچ Stack Trace/Secret/نام جدول. Controllerهای جدید همه از Problem Details استفاده می‌کنند؛ Controllerهای موجود دست‌نخورده می‌مانند.
- **Correlation:** هدر `X-Correlation-Id` از `CorrelationIdMiddleware` موجود؛ در پاسخ/Problem Details traceId قابل پیگیری.
- **Rate Limiting:** روی API مدیریت (L4: per Consumer/Tenant) با `429` و `Retry-After`؛ روی Redirect عمومی (دامنه/IP/Slug) با `429`.
- **Audit:** همه Writeها در `audit.AuditLogs` و `audit.ActivityLogs` با Redaction فیلدهای حساس (`password`, `secret`, `token`, `destinationUrlQuery` حساس) ثبت می‌شوند.
- **OpenAPI:** مستندات از `Microsoft.AspNetCore.OpenApi` (موجود)؛ Snapshot به‌روزرسانی/بررسی می‌شود؛ فایل MVP در `openapi.yaml`.

## ۲. خطاهای استاندارد Link

| HTTP | کد/معنا | توضیح |
| --- | --- | --- |
| 400 | `validation_error` | ورودی نامعتبر (فیلدها در `errors`) |
| 401 | `unauthenticated` | بدون/با Token نامعتبر |
| 403 | `forbidden` / `tenant_forbidden` / `link_feature_disabled` | عدم Permission یا Scope |
| 404 | `not_found` | منبع یا Scope خارج |
| 409 | `conflict` | Slug تکراری، Domain تکراری، Idempotency Payload متفاوت، حذف دامنه دارای لینک |
| 410 | (Redirect عمومی) | لینک غیرفعال/منقضی |
| 412 | `precondition_failed` | ETag/If-Match ناهمخوان |
| 413 | `payload_too_large` | فایل Import بزرگ‌تر از حد |
| 422 | `policy_violation` | URL/دامنه/Policy نامعتبر (یا 400 طبق Convention نهایی) |
| 428 | `precondition_required` | نبود If-Match/Approval در عملیات لازم |
| 429 | `rate_limited` | عبور از Rate Limit API/Redirect |
| 503 | `service_unavailable` | Feature/زیرساخت حیاتی (Fail Closed) یا صف/Job در دسترس نیست |

## ۳. نگاشت مسیرهای پیشنهادی سند به Convention فعلی

| مسیر پیشنهادی سند | مسیر نهایی TARA Link |
| --- | --- |
| `GET/POST /api/v1/links` | `GET/POST /api/v1/environments/{environmentId}/links` |
| `GET/PUT/DELETE /api/v1/links/{id}` | `.../links/{linkId}` |
| `POST /api/v1/links/{id}/enable` و `disable` | `.../links/{linkId}/enable` و `disable` (+ `restore`, `duplicate`) |
| `GET/POST /api/v1/link-domains` | `.../link-domains` |
| `PUT/DELETE /api/v1/link-domains/{id}` | `.../link-domains/{domainId}` |
| `POST /api/v1/link-domains/{id}/verify` | `.../link-domains/{domainId}/verify` |
| `GET/POST /api/v1/link-categories` | `.../link-categories` (+ PUT/DELETE) |
| `GET /api/v1/link-analytics/summary` | `.../link-analytics/summary` |
| `GET /api/v1/links/{id}/analytics` | `.../links/{linkId}/analytics` |
| `POST /api/v1/links/bulk/enable` و `disable` | `.../links/bulk/enable` و `disable` (L1) و `.../links/bulk/*` (L2) |
| `GET/PUT /api/v1/link-settings` | `.../link-settings` |
| `GET/POST /api/v1/link-tags` | `.../link-tags` |
| QR / Rules / Experiments / Webhooks / Campaigns / Consumers / Import | زیر همان Environment Scope (جزئیات در بخش ۵) |

## ۴. APIهای MVP (L1)

### ۴.۱ لینک‌ها

- `GET /environments/{environmentId}/links` — فیلتر `q`, `status`, `domainId`, `categoryId`, `tagId`, `tenantId`, `fromUtc`, `toUtc`; مرتب‌سازی `createdUtc|updatedUtc|title|clicks|expiresUtc`; صفحه‌بندی.
  - پاسخ: `PagedResult<LinkListItemDto>` با فیلدهای عنوان، لینک کوتاه، مقصد، دامنه، وضعیت، تعداد کلیک، تاریخ ایجاد/انقضا، ایجادکننده، Category/Tags.
- `POST /environments/{environmentId}/links` — هدر `Idempotency-Key`؛ بدنه: `title`, `description?`, `domainId`, `slug?` (خالی = خودکار), `destinationUrl`, `redirectType?` (پیش‌فرض 302), `validFromUtc?`, `validUntilUtc?`, `categoryId?`, `tagIds?`, `queryPolicy?` (`mode`, `allowedParams`, `fixedParams`, `utm`, `dropIncoming`), `tenantId?` (فقط Admin), `isEnabled?`. پاسخ `201` + `ETag` + `Location`؛ خطاهای 400/403/404/409/422.
- `GET /environments/{environmentId}/links/{linkId}` — جزئیات کامل + `ETag`.
- `PUT /environments/{environmentId}/links/{linkId}` — با `If-Match`؛ ویرایش عنوان/توضیح/مقصد/سیاست‌ها/دسته/تگ/اعتبار/RedirectType؛ پاسخ `200` + `ETag` جدید.
- `DELETE /environments/{environmentId}/links/{linkId}` — Soft Delete؛ `204`؛ نیازمند `links.delete`.
- `POST /environments/{environmentId}/links/{linkId}/enable` و `/disable` — تغییر وضعیت؛ `200` + ETag.
- `POST /environments/{environmentId}/links/{linkId}/restore` — بازیابی تا Retention؛ `200`.
- `POST /environments/{environmentId}/links/{linkId}/duplicate` — نسخه مشابه با Slug جدید؛ `201`.
- `POST /environments/{environmentId}/links/bulk/enable` و `/bulk/disable` — بدنه `{ linkIds: [...] }`؛ Idempotency-Key؛ پاسخ نتیجه per-item یا `202` در تعداد بالا (L1 محدود به ۱۰۰ آیتم؛ بیشتر در L2 Job).

### ۴.۲ دامنه‌ها

- `GET /environments/{environmentId}/link-domains` — لیست + `linkCount`, `enabledLinkCount`, `verificationStatus`, `dnsStatus`, `healthStatus`, `isDefault`, `isDefaultForTenant`, `certificateThumbprint`, `certificateExpiresUtc`.
- `POST /environments/{environmentId}/link-domains` — `{ host, tenantId?, verificationMethod }`؛ `201`.
- `PUT /environments/{environmentId}/link-domains/{domainId}` — ویرایش `enabled`, `isDefault`, `isDefaultForTenant`, `redirectStatusCodeOverride`, `rateLimitPerMinute`, `certificateThumbprint?`؛ با `If-Match`.
- `DELETE /environments/{environmentId}/link-domains/{domainId}` — فقط بدون لینک غیرحذف‌شده یا پس از انتقال/غیرفعال‌سازی؛ در غیر این صورت `409`.
- `POST /environments/{environmentId}/link-domains/{domainId}/verify` — بدنه `{ method: "DnsTxt"|"AdminApproval", evidence? }`؛ `200` با وضعیت جدید؛ `202` در صورت نیاز به بررسی async (DNS Lookup محدود به همان Host و بدون SSRF به IP دلخواه).

### ۴.۳ دسته‌بندی و تگ

- `GET/POST /environments/{environmentId}/link-categories`; `PUT/DELETE /.../{categoryId}`.
- `GET/POST /environments/{environmentId}/link-tags`; `DELETE /.../{tagId}`.

### ۴.۴ Analytics پایه

- `GET /environments/{environmentId}/link-analytics/summary?fromUtc=&toUtc=&domainId=&categoryId=&tagId=&tenantId=` — مجموع لینک‌ها/فعال/غیرفعال/منقضی/امروز، بازدید امروز/کل، نرخ خطا، Top Links، روند زمانی (L1: تجمیع پایه).
- `GET /environments/{environmentId}/links/{linkId}/analytics?fromUtc=&toUtc=` — کلیک، موفق/ناموفق، منقضی/غیرفعال، روند روزانه/ساعتی؛ در L2 کشور/دستگاه/مرورگر/OS/Referrer/UTM/P95/P99 و خروجی CSV/Excel.

### ۴.۵ تنظیمات

- `GET /environments/{environmentId}/link-settings` — تنظیمات Environment/Tenant قابل مشاهده.
- `PUT /environments/{environmentId}/link-settings` — Admin؛ طول Slug، Reserved Slugs، Redirect پیش‌فرض، Expired Status Code، Retention، Rate Limit؛ با `If-Match`.

### ۴.۶ Endpoint عمومی Redirect (جدا از Management API)

- `GET https://{linkDomain}/{slug}` و `HEAD https://{linkDomain}/{slug}` — خروجی `3xx` یا خطای برند؛ Accept: HTML/JSON؛ بدون احراز هویت Management.
- `POST https://{linkDomain}/__tara/confirm/{slug}` (L2) — تأیید لینک حساس با Antiforgery/Token؛ پاسخ `303` به مقصد.
- `GET https://{linkDomain}/__tara/challenge/{slug}` (L2) — صفحه رمز/تأیید.
- مسیرهای رزرو: `/health/*`, `/metrics`, `/ops/*`, `/__tara/*`, `/api/*`, `/favicon.ico`, `/robots.txt` هرگز Slug نیستند.

## ۵. APIهای فازهای بعد (برنامه‌ریزی‌شده)

> این بخش قرارداد کلان است؛ جزئیات OpenAPI هر فاز پیش از پیاده‌سازی همان فاز تثبیت می‌شود.

| فاز | Endpointها |
| --- | --- |
| L2 | `GET/PUT /links/{linkId}/qr`، `GET /links/{linkId}/qr.png|svg`، `POST /links/qr/bulk`، `GET /qr/bulk/{jobId}/download`; `GET/PUT /links/{linkId}/access-policy`; `POST /links/{linkId}/policy/simulate`; `POST /links/import` (preview/commit)، `GET /import-jobs/{id}`، `POST /export-jobs`، `GET /export-jobs/{id}/download`; `POST /links/bulk/update|delete`; `GET /link-analytics/reports`، `GET /link-analytics/export`; `GET /link-analytics/queue-status`. |
| L3 | `GET/POST/PUT/DELETE /links/{linkId}/destinations`; `GET/POST/PUT/DELETE /links/{linkId}/routing-rules`; `POST /links/{linkId}/routing-rules/simulate`; `GET/POST/PUT /links/{linkId}/experiments`، `POST /experiments/{id}/start|pause|complete|rollback`، `POST /experiments/{id}/conversion`; `GET /link-routing/destination-health`، `POST /links/{linkId}/destinations/{id}/health/check`. |
| L4 | `GET/PUT /tenants/{tenantId}/link-policy`; `GET /link-tenants/usage`; `GET/POST/PUT/DELETE /link-webhooks/subscriptions`، `POST /link-webhooks/subscriptions/{id}/test`، `GET /link-webhooks/deliveries`، `POST /link-webhooks/deliveries/{id}/retry`; `GET/POST/PUT/DELETE /link-campaigns`، `GET /link-campaigns/{id}/analytics`، `POST /link-campaigns/{id}/export`; `GET/POST/PUT/DELETE /link-api-consumers`، `POST /link-api-consumers/{id}/rotate|revoke`، `GET /link-api-consumers/{id}/usage`; `GET /link-events/types`. |

## ۶. نمونه‌ها

### ایجاد لینک (L1)

```http
POST /api/v1/environments/11111111-1111-1111-1111-111111111101/links
Authorization: Bearer <token>
Idempotency-Key: 9b2c0f2e-6f4a-4c7e-9d3e-2c1a8e5b7f11
Content-Type: application/json

{
  "title": "ثبت‌نام دوره",
  "domainId": "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
  "slug": "training",
  "destinationUrl": "https://lms.example.ir/register?course=42",
  "redirectType": 302,
  "validUntilUtc": "2027-01-31T23:59:59Z",
  "categoryId": "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
  "tagIds": ["cccccccc-cccc-cccc-cccc-cccccccccccc"],
  "queryPolicy": {
    "mode": "AllowList",
    "allowedParams": ["ref"],
    "fixedParams": { "utm_source": "tara" },
    "utm": { "source": "campaign", "medium": "sms", "campaign": "winter-2027" }
  }
}
```

پاسخ `201 Created` (خلاصه): `id`, `shortUrl: "https://go.example.ir/training"`, `status: "Active"`, `clicks: 0`, `etag`, `createdUtc`.

### تغییر مقصد

```http
PUT /api/v1/environments/{environmentId}/links/{linkId}
If-Match: "AAAAAAAAB9E="
Content-Type: application/json

{ "destinationUrl": "https://lms.example.ir/register?course=43" }
```

پاسخ `200 OK` با `ETag` جدید؛ در صورت تغییر هم‌زمان `412 Precondition Failed`.

### خطای Problem Details

```json
{
  "type": "https://tara.local/problems/link-slug-conflict",
  "title": "Slug already exists on this domain.",
  "status": 409,
  "detail": "The slug 'training' is already used.",
  "instance": "/api/v1/environments/.../links",
  "traceId": "0HN...",
  "errors": { "slug": ["Slug already exists."] }
}
```

## ۷. الزامات غیرعملکردی API

- **Pagination اجباری** برای لیست‌ها؛ سقف `pageSize=100`؛ Export برای حجم بالا Job است.
- **Timeout/Size Limits:** حداکثر بدنه JSON برای Create/Update (مثلاً 64KB)؛ Import فایل طبق Limit جدا؛ QR/Export در Background برای حجم بالا.
- **Cache-Control:** APIهای مدیریت `no-store` برای داده‌های حساس؛ ETag برای Concurrency نه Cache عمومی.
- **OpenAPI Drift:** هر تغییر Contract باید Snapshot OpenAPI را به‌روز کند؛ CI مغایرت را می‌گیرد (پس از رفع Baseline موجود).
- **Contract Tests:** تست‌های `ApiContractBaselineTests` الگوی موجود؛ برای Link تست‌های Schema/Problem Details/Permission اضافه می‌شود.

## ۸. Policy و Rate Limit

- Rate Limit API مدیریت در L1 اختیاری/پایه (بر اساس IP/User) و در L4 بر اساس Tenant/Consumer.
- Rate Limit Redirect در Data Plane: کلید `Domain + IP (یا VisitorKey) + Window`؛ حد پیش‌فرض Config؛ Redis اختیاری؛ در صورت استفاده و قطع Redis طبق سیاست Fail-Open/Closed صریح (پیش‌فرض Fail-Closed برای لینک‌های حساس، Fail-Open با متریک برای عادی؛ تصمیم در L1 تثبیت می‌شود).
- پاسخ `429` همراه `Retry-After`؛ عدم افشای آستانه دقیق در بدنه.

## ۹. سازگاری و مهاجرت API

- هیچ Endpoint موجود TARA تغییر نمی‌کند.
- افزودن Controllerهای جدید فقط با Route جدید؛ Feature Flag خاموش باعث عدم دسترسی می‌شود.
- تغییرات آینده Additive: فیلدهای جدید Optional با Default؛ حذف/تغییر Semantics فقط در `/api/v2` و با ADR.
- OpenAPI نسخه `1.0.0-link-l0` برای قرارداد پیشنهادی L1؛ پس از پیاده‌سازی به نسخه محصول TARA (`0.3.9.1`+) و Snapshot رسمی هم‌گام می‌شود.

## L2 API Addendum (2026-12-28)

Generated contract: `docs/API/management-openapi.v1.json` (re-exported from running Management API and verified by OpenAPI contract tests). Summary of L2 additions:

- Link security: `GET /environments/{environmentId}/links/{linkId}/security`; `PUT|DELETE .../security/password`; `PUT .../security/usage`; `PUT .../security/access-policy` (If-Match required; ETag returned; no password/hash in response).
- QR: `POST|GET /environments/{environmentId}/links/{linkId}/qr` (PNG/SVG binary); bulk ZIP `POST /environments/{environmentId}/links/bulk/qr`; templates `GET|POST /environments/{environmentId}/link-qr-templates`, `PUT|DELETE .../{templateId}`.
- Bulk/jobs: `POST /links/bulk/create|update|restore|import/preview|import|export`; `GET /links/bulk/jobs`, `.../jobs/{jobId}`, `.../jobs/{jobId}/errors`, `.../jobs/{jobId}/download`; `POST .../jobs/{jobId}/cancel`.
- Analytics: `GET /environments/{environmentId}/link-analytics/advanced`; `GET .../advanced/export?format=csv|xlsx`; `GET .../pipeline/status`; `GET .../cache/status`; `POST .../cache/invalidate`; `POST .../rollups/backfill|reconcile`; `POST .../retention/run`.
- Moderation: `POST /links/{linkId}/quarantine|release`; `GET|POST /link-security/blocklist`, `DELETE .../{entryId}`; `GET|POST /link-abuse-reports`, `POST .../{reportId}/resolve`.
- Internal resolver node API (node key header, no user JWT): `POST /api/v1/link-resolver/password/verify`, `POST /api/v1/link-resolver/usage/consume`.
- DTO changes are additive/optional (existing clients remain compatible): Link DTO security/usage/policy/quarantine fields, LinkSettings retention months, LinkCapabilities features dictionary, LinkClickEvent analytics dimensions/UTM fields, snapshot optional link fields (backward-compatible v1 canonical hash).


## L3 API Addendum (2026-12-28)

Generated contract re-exported to `docs/API/management-openapi.v1.json` (OpenAPI contract test passes). All L3 routes are additive under `/api/v1/environments/{environmentId}` and require JWT permissions; feature flags return `404 link_feature_disabled` when off.

- **Destinations:** `GET|POST /links/{linkId}/destinations`; `GET|PUT|DELETE /links/{linkId}/destinations/{destinationId}`; ETag/If-Match on update/delete (`428`/`412`); validation `400`, policy violation (last destination/disable last) `422`, missing/in-use `404`/`409`.
- **Routing policy:** `GET|PUT /links/{linkId}/routing-policy` (ETag/If-Match; algorithms whitelist, Manual requires `manualDestinationId`).
- **Routing rules:** `GET|POST /links/{linkId}/routing-rules`; `GET|PUT|DELETE /links/{linkId}/routing-rules/{ruleId}`; `POST /links/{linkId}/routing-rules/reorder` (all rule ids exactly once, priorities renumbered 10,20,…; max 100/link; validation rejects unknown fields/operators/headers/depth/width/CIDR/timezone).
- **Experiments:** `GET|POST /links/{linkId}/experiments`; `GET|PUT|DELETE /{experimentId}`; `POST /{experimentId}/{start|pause|resume|stop|rollback}`; `POST /{experimentId}/winner`; `GET /{experimentId}/analytics` (`links.analytics.view`); `POST /{experimentId}/conversions` (idempotent replay returns `200 Duplicate=true`; `409` for conflict/state).
- **Health policies:** `GET|POST /environments/{environmentId}/link-health-policies`; `GET|PUT|DELETE .../{policyId}` (names unique per env/tenant; in-use delete `409 health_policy_in_use`).
- **Destination health:** `GET /links/{linkId}/destinations/{destinationId}/health`; `GET .../health/history?limit=`; `POST .../health/probe`; `POST .../health/override`; overview `GET /link-routing/health/overview`.
- **Simulator/validation:** `POST /link-routing/simulate` (returns selected destination/rule/experiment, decision/fallback/weight/health reasons, rule condition trace tree, destination eligibility, policyVersion; zero DB/outbox/trace writes); `POST /link-routing/validate` (`links.routing.publish`, compiles full snapshot and returns `{valid,linkCount,message}`).
- **Traces/history:** `GET /link-routing/traces?linkId&fromUtc&toUtc&limit` (privacy-safe routing metadata projection); `GET /link-routing/history?linkId&page&pageSize`.
- **Capabilities:** `/link-capabilities` features now include `routing`, `routingExperiments`, `routingHealth` in addition to L2 flags; existing permissions catalog gains enforced policies `TaraLinkRoutingView`, `TaraLinkRoutingManage`, `TaraLinkRoutingPublish` (permissions `links.routing.view`, `links.routing.manage`, `links.routing.publish`).
- **Additive DTOs:** Link destination/rules/policy/experiment/conversion/health/trace/simulation contracts in `TARA.Contracts.Links`; `LinkClickEventDto` gains optional `DestinationId`, `RuleId`, `ExperimentId`, `VariantId`, `DecisionReason`, `PolicyVersion`, `CorrelationId`; snapshot adds optional `Destinations`, `RoutingPolicy`, `Settings.AllowedHeaders` (backward-compatible v1).

## L4 Addendum (2026-12-28) - L4 API Contract

All L4 routes are under `/api/v1/environments/{environmentId}/` and require `Tara:Link:Enterprise:Enabled` plus the feature flag for the area. Auth: existing JWT/OIDC bearer or `X-Tara-Api-Key: tara_l4_<prefix>.<secret>` for API consumers. Mutations use ETag/If-Match where documented; errors are ProblemDetails/ValidationProblemDetails with `traceId`; quota/rate errors use `code` + `409`/`429` + `Retry-After`. OpenAPI snapshot: `docs/API/management-openapi.v1.json` (re-exported; includes 48 L4 paths and ETag response headers).

Resource groups (full schemas/statuses in OpenAPI and controllers `LinkL4Controllers.cs`):
- `link-enterprise-policies` (CRUD, `/effective`, `/usage`) - `links.tenants.manage`, feature PoliciesEnabled.
- `link-applications` (CRUD) + `links/{linkId}/ownership` (GET/PUT) - View/Update, feature ApplicationsEnabled; returns `LinkOwnershipDto`.
- `link-api-consumers` (CRUD, `/rotate`, `/activate`, `/deactivate`, `/revoke`, `/usage`) - `links.integrations.manage`, feature ApiConsumersEnabled; raw secret returned only on create/rotate.
- `link-webhooks` (CRUD, `/pause`, `/resume`, `/rotate-secret`, `/test`, `/deliveries`, `/deliveries/{id}`, `/deliveries/{id}/retry`, `/stats`) - `links.webhooks.manage`, feature WebhooksEnabled.
- `link-campaigns` (CRUD, `/duplicate`, `/{id}/{change}`, `/links`, `/links/{linkId}`, `/utm/preview`, `/utm/apply`, `/analytics`) - `links.campaigns.manage`, feature CampaignsEnabled.
- `link-conversions` (POST record, GET list) - Update/AnalyticsView, feature ConversionsEnabled; POST returns 200 on idempotent replay or 201 new.
- `link-notification-rules` (CRUD), `link-notifications` (GET list) - `links.integrations.manage`, feature NotificationsEnabled.
- `link-scheduled-reports` (CRUD, `/pause`, `/resume`, `/run`, `/runs`, `/runs/{runId}/download`) - AnalyticsView read, AnalyticsExport write/download, feature ScheduledReportsEnabled.
- `link-enterprise` (`/dashboard`, `/usage`, `/inactive-links`, `/automation/run`, `/info`) - View except automation run `links.tenants.manage`; feature DashboardEnabled/AutomationEnabled as applicable.

Also additive optional fields on existing link DTOs: `applicationId`, `owner`, `campaignId`; list query filters `applicationId`, `owner`, `campaignId`. Existing L1-L3 endpoints/contracts remain compatible. Details and honest caveats: `API_CONSUMER_GUIDE.md`, `ENTERPRISE_INTEGRATION_DESIGN.md`, `EVENT_CATALOG.md`.

## RC Addendum (2026-12-28)

- No public API route/DTO contract breaking changes in RC; OpenAPI snapshot re-exported and unchanged; contract/snapshot tests pass (217 suite).
- Behavior clarifications: admin automation run (`POST /link-enterprise/automation/run`) rejects tenant-scoped callers (403); `GET /link-enterprise/inactive-links` is tenant/environment scoped; dashboard/usage/analytics aggregates tenant-filtered; quota hard limits now cross-process serialized on SQL Server; webhook test/delivery replay use claim semantics; SDK adds `POST .../links/{id}/enable|disable` typed methods (already existing routes).
- Error contract unchanged: ProblemDetails/ValidationProblemDetails + traceId; quota 409/429 `quota_exceeded`/code + Retry-After where rate limited; ETag/If-Match preserved.
- See `FINAL_SECURITY_REVIEW.md`, `DISTRIBUTED_QUOTAS_VALIDATION.md`, `DISTRIBUTED_WORKERS_VALIDATION.md` for limitation notes (per-node global rate limiter, at-least-once webhooks).