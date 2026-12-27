# ADR-LINK-08: Conventionهای API مدیریت، Idempotency، Concurrency و Feature Flag

## Status
Proposed

## Context
APIهای موجود TARA زیر `/api/v1/environments/{environmentId}/...` هستند و از JWT/Permission، Problem Details (نسبتاً)، ETag در NodeSync و Outbox استفاده می‌کنند؛ Idempotency عمومی وجود ندارد. سند اولیه مسیر `/api/v1/links` پیشنهاد داده بود. Feature Flag باید در Production پیش‌فرض خاموش باشد.

## Decision
- APIهای Link با Environment Scope ساخته می‌شوند: `/api/v1/environments/{environmentId}/links`, `/link-domains`, `/link-categories`, `/link-tags`, `/link-analytics`, `/link-settings`. نگاشت به مسیرهای پیشنهادی سند در `API_CONTRACT.md` ثبت شده است.
- Idempotency: هدر `Idempotency-Key` برای Create/Bulk/Domain Create و Jobها؛ جدول `LinkIdempotencyKeys` با Unique `(EnvironmentId, Scope, Key)` و `RequestHash`؛ Payload متفاوت با همان Key = 409.
- Optimistic Concurrency: `RowVersion` + `ETag`/`If-Match`؛ نبود هدر 428، عدم تطابق 412.
- خطاها `application/problem+json` با `traceId` و `errors`؛ بدون Stack Trace/Secret.
- Versioning: `/api/v1` ثابت؛ تغییرات Additive؛ Breaking فقط `/api/v2` با ADR.
- Feature Flagها: `Tara:Link:Enabled` و `Tara:Link:ResolverEnabled` پیش‌فرض false در Production؛ Flagهای زیرقابلیت L2-L4. خاموش بودن Flag هیچ رفتاری از TARA موجود را تغییر نمی‌دهد.
- Public Redirect Endpoint از Management API جدا و بدون JWT است؛ Ingestion داخلی Analytics با Auth سرویس/Node محافظت می‌شود.

## Consequences
- مسیرها با Convention فعلی یکدست می‌شوند (Decision D-02).
- نیازمند تست‌های Idempotency/Concurrency/Problem Details و OpenAPI.
- Endpointهای Flag خاموش باید رفتار یکسان و تست‌شده داشته باشند (`404` یا `503` طبق تصمیم L1).

## References
`API_CONTRACT.md`, `openapi.yaml`, `ApiRoutes.cs`, `PublishController.cs`, `NodeSyncController.cs`
