# ADR-LINK-06: خط لوله Analytics غیرهمزمان و حریم خصوصی

## Status
Proposed

## Context
Analytics موجود TARA (`TaraAnalyticsCollector` در حافظه Proxy + Pull توسط Management API) برای گزارش per-link/Tenant/بعد کافی نیست و نباید Redirect را بلاک کند. TARA RabbitMQ Publisher و Outbox دارد؛ در L2 می‌توان از RabbitMQ استفاده کرد. الزامات حریم خصوصی: IP کامل ذخیره نشود، Query حساس/Token ذخیره نشود، Dedup رویدادها و متریک افتاده‌ها.

## Decision
- در Data Plane یک `ILinkEventSink` با `Channel` محدود (Capacity قابل تنظیم، سیاست Drop + شمارنده) وجود دارد؛ ثبت رویداد هرگز پاسخ Redirect را بلاک نمی‌کند.
- L1: Dispatcher دوره‌ای دسته‌ای به Ingestion Endpoint داخلی Management API می‌فرستد (Auth سرویس/Node، Timeout/Retry محدود)؛ در نبود Control Plane رویداد Drop و متریک ثبت می‌شود.
- L2: در صورت فعال بودن RabbitMQ، Publisher با Confirm به Exchange/Queue پایدار `tara.link.events`؛ Consumer در Control Plane با Prefetch محدود، Inbox/Dedup بر `EventId`، Retry/Backoff و DLQ. Fallback قابل تنظیم به Ingestion HTTP یا Drop.
- هر رویداد `EventId` GUID و زمان UTC دارد؛ SQL Unique روی `EventId` و پردازش Idempotent.
- مدل داده: Raw Events (Retention کوتاه) + Rollups روزانه/ساعتی/ابعاد؛ VisitorKey = HMAC با Salt روزانه (نه IP خام)؛ Referrer فقط Host؛ UTM فقط مقادیر مجاز؛ بدون Query String کامل.
- متریک‌ها: عمق صف، رویدادهای Drop، نرخ خطای Consumer؛ GeoIP/Device/Bot تقریبی برچسب می‌خورند.
- Retention پیش‌فرض Raw=30 روز (قابل تنظیم؛ در صورت حجم بالا کاهش به ۷ روز با تصمیم D-10)، Hourly=90 روز، Daily/Breakdown=13 ماه.

## Consequences
- Redirect مستقل از Analytics و RabbitMQ است.
- At-least-once ممکن است؛ Consumers و Rollup باید Idempotent باشند.
- در L1 Abstraction اجازه می‌دهد Transport در L2 بدون تغییر Resolver عوض شود.
- نیازمند تصمیم D-06 و بررسی حجم/Partitioning در L2.

## References
`TaraAnalyticsCollector.cs`, `OutboxDispatcherHostedService.cs`, `RabbitMqPublisher.cs`, `GAP-11`, `GAP-12`, `GAP-15`
