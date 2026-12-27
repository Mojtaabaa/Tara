# ADR-LINK-07: چند‌مستأجری، Permission ریزدانه و نگاشت به RBAC موجود

## Status
Proposed

## Context
TARA نقش‌های `Admin`, `Viewer`, `TenantOperator`, `Node` و جدول `gateway.Tenants` را دارد و Tenant Scope از Claim `tara_tenant` و API Key می‌آید. Permission ریزدانه و Quota وجود ندارد. سند TARA Link نقش‌ها و Permissionهای متعددی پیشنهاد داده و Tenant Isolation را از فاز اول الزامی کرده است.

## Decision
- `TenantId` در همه موجودیت‌های Link (Links, Domains, Categories, Tags, Destinations, Rules, Experiments, Campaigns, Jobs, Webhooks, Policies...) وجود دارد و همه Queryها/Commandها به Environment و Tenant Scope محدود می‌شوند؛ Admin می‌تواند همه Tenantها را ببیند/مدیریت کند.
- Permission Catalog ثابت (`links.*`) در Claim `tara_perm` هنگام صدور JWT/OIDC Map تولید می‌شود؛ AuthorizationHandler برای Backward Compatibility نقش‌های موجود را نیز به Permission Map می‌کند.
- Policyهای Backend برای هر Endpoint الزامی است؛ UI فقط نمایش می‌دهد و جایگزین کنترل سمت سرور نیست.
- نقش‌های پیشنهادی (Link Administrator/Manager/Creator/Analyst/Viewer/API Consumer) در Seed/Config اختیاری تعریف می‌شوند و Admin/Viewer/TenantOperator فعلی رفتاری سازگار و قابل پیش‌بینی دارند.
- `LinkTenantPolicies` (Default Domain/Expiry، ServiceEnabled، Quotaها، Allowlist، Blocklist، Retention) در L1 پایه و L4 کامل می‌شود.
- Unique Indexها/Soft Delete/Cache Key/Event/Job همگی Tenant را لحاظ می‌کنند؛ Cross-Tenant دسترسی `404`/`403` بدون افشای وجود منبع.

## Consequences
- سازگاری کامل با تست‌های RBAC فعلی حفظ می‌شود.
- نیازمند تست‌های Tenant Isolation برای همه Endpointها و Export/Analytics/Job.
- تصمیم D-09 (نقش‌های جدید) قبل از L4 نهایی می‌شود؛ در L1 فقط Permissionهای لازم L1 اضافه می‌شوند.

## References
`TaraRoles.cs`, `TaraAuthExtensions.cs`, `GatewayControllerScope.cs`, `PERMISSION_MATRIX.md`
