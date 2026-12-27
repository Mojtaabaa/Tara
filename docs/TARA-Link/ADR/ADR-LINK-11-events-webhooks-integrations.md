# ADR-LINK-11: رویدادها، Outbox/Inbox، Webhook و یکپارچه‌سازی سازمانی

## Status
Proposed

## Context
TARA Outbox (`integrations.Outbox`)، `OutboxDispatcherHostedService` و `RabbitMqPublisher` دارد اما Event Envelope استاندارد، مصرف‌کننده/Inbox پایدار، Webhook و API Consumer وجود ندارد. L4 نیازمند یکپارچگی با RASA/JAM/LMS/TMS/RAAVI/CDN و Webhook امن است. ارسال Webhook نباید در مسیر Redirect باشد.

## Decision
- Event Envelope استاندارد (`eventId`, `eventType`, `eventVersion`, `tenantId`, `environmentId`, `linkId`, `occurredUtc`, `correlationId`, `subjectId`, `data`) برای رویدادهای `tara.link.*` تعریف می‌شود.
- تغییر وضعیت‌ها در همان Transaction مدیریتی در Outbox ثبت می‌شوند؛ Dispatcher موجود با Retry/Backoff و Dedup تحویل می‌دهد. Inbox پایدار برای Consumerها و DLQ اضافه می‌شود.
- Webhook Subscription/Delivery با جدول‌های اختصاصی؛ Secret به‌صورت Reference امن؛ امضای HMAC-SHA256 روی Timestamp+Body؛ پنجره زمانی و EventId برای Replay Protection؛ Retry/Backoff/Jitter؛ DLQ و Manual Retry؛ SSRF Guard و محدودیت Concurrency/Rate.
- API Consumer Management در L4 با Scopeها از Permission Catalog؛ کلید Hash شده و فقط یک‌بار نمایش؛ Rotation/Expiry/Revoke/IP Restriction/Usage Report. تصمیم نهایی بین توسعه Additive `gateway.ApiKeys` یا جدول `links.ApiConsumers` در ابتدای L4 ثبت می‌شود؛ پیشنهاد اولیه جدول جدا برای عدم تغییر رفتار Gateway موجود است.
- Integrationها از REST API و در صورت نیاز SDK نازک استفاده می‌کنند؛ در نبود سامانه واقعی، Mock/Contract ساخته می‌شود و وضعیت آن Pending/Contract-Only است نه Completed.
- لینک کوتاه هرگز AuthZ سامانه مقصد را دور نمی‌زند؛ RAAVI/CDN باید Signed URL/AuthZ خود را حفظ کنند.

## Consequences
- Outbox موجود توسعه می‌یابد ولی مسیر Publish موجود دست‌نخورده می‌ماند.
- نیازمند تست‌های Contract/Replay/SSRF/Retry و هماهنگی با مالکان سامانه‌ها در L4.
- Payloadها حداقلی و بدون Secret/PII هستند.

## References
`OutboxDispatcherHostedService.cs`, `RabbitMqIntegrationBroker.cs`, `SlaWebhookDelivery.cs`, `INTEGRATION_GUIDE.md`
