# راهنمای یکپارچه‌سازی (Integration Guide) — TARA Link

> نسخه: L0 / 2026-12-27 — وضعیت: طراحی و قرارداد پیشنهادی  
> این سند «قرارداد» است؛ اتصال واقعی هر سامانه فقط پس از تست End-to-End و تأیید مالک سامانه Completed اعلام می‌شود.

## ۱. اصول یکپارچه‌سازی

- همه یکپارچه‌سازی‌ها از **Management REST API**، **SDK نازک** و **رویدادها/Webhook** استفاده می‌کنند؛ هیچ سامانه‌ای مستقیماً به SQL یا Redis دسترسی ندارد.
- **بدون وابستگی اجباری:** سامانه‌های مبدأ (مثلاً RASA در زمان ارسال SMS/Email) نباید در صورت قطع TARA Link متوقف شوند؛ فراخوانی Create Link باید Timeout کوتاه، Retry محدود و Circuit Breaker در سمت مصرف‌کننده یا SDK داشته باشد. اگر لینک ساخته نشد، سامانه می‌تواند با URL اصلی یا صف Retry ادامه دهد.
- **Scope محدود:** هر سامانه هویت مستقل (API Consumer/OAuth Client) با Scope حداقلی دریافت می‌کند؛ در L4.
- **عدم دور زدن Authorization مقصد:** URL کوتاه فقط Redirect است و هرگز جایگزین Signed URL یا مجوز دسترسی فایل خصوصی نیست. دسترسی به منبع در سامانه مقصد همچنان با AuthZ خودش بررسی می‌شود.
- **عدم ثبت Secret:** Token، Secret، Query String حساس و محتوای پیام در Log/Event/Webhook Payload ثبت نمی‌شود.

## ۲. قرارداد رویدادها (Event Envelope)

Envelope پیشنهادی (سازگار با Outbox موجود و Documentation P3):

```json
{
  "eventId": "3f0e7d5e-7f5a-4d6f-9d6a-1f7c2b9a8e11",
  "eventType": "tara.link.clicked",
  "eventVersion": 1,
  "tenantId": "11111111-1111-1111-1111-111111111111",
  "environmentId": "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
  "linkId": "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
  "occurredUtc": "2026-12-27T10:15:30Z",
  "correlationId": "0HN7...",
  "subjectId": "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
  "data": {
    "domain": "go.example.ir",
    "outcome": "Redirected",
    "redirectStatus": 302,
    "campaignId": null,
    "experimentVariantId": null
  }
}
```

قواعد:
- `eventId` یکتا برای Idempotency/دورکاری؛ Consumerها باید Dedup بر اساس `eventId` داشته باشند.
- `eventVersion` برای تغییر سازگار؛ افزودن فیلد Optional مجاز، تغییر Semantics نیازمند نسخه جدید.
- Payload هرگز شامل Password، Token، Credential، Query String کامل، IP کامل یا محتوای پیام نیست.
- رویدادهای تغییر وضعیت (Created/Updated/Enabled/Disabled/Deleted/Expired/QuotaExceeded/DomainVerified/DestinationUnhealthy/Recovered) در همان Transaction مدیریتی در Outbox ثبت می‌شوند؛ Dispatcher موجود با Retry/Backoff تحویل می‌دهد. رویداد کلیک در L2 از Data Plane → RabbitMQ/Ingestion می‌آید و در صورت فعال بودن Webhook مشترک، از Control Plane به مشترکان ارسال می‌شود.
- `tara.link.clicked` در L1/L2 ممکن است At-least-once باشد؛ Consumer باید Idempotent باشد. در L2، Dedup در Control Plane پیش از انتشار Webhook انجام می‌شود.

### فهرست رویدادهای الزامی

| Event Type | Trigger | فاز |
| --- | --- | --- |
| `tara.link.created` | ایجاد لینک | L1 |
| `tara.link.updated` | ویرایش لینک/مقصد/سیاست | L1 |
| `tara.link.enabled` / `tara.link.disabled` | تغییر وضعیت | L1 |
| `tara.link.deleted` | Soft Delete / Restore (با فیلد action) | L1 |
| `tara.link.expired` | تشخیص انقضا (Job/Event) | L2 |
| `tara.link.clicked` | هر بازدید (پس از Dedup کنترل‌شده) | L1/L2 |
| `tara.link.limit_reached` | رسیدن به سقف مصرف | L2 |
| `tara.link.destination_unhealthy` / `recovered` | تغییر سلامت مقصد | L3 |
| `tara.link.domain_verified` | تأیید دامنه | L1 |
| `tara.link.quota_exceeded` | عبور از Quota | L4 |

## ۳. Webhook Management (L4)

- ثبت Subscription با انتخاب Eventها، URL مقصد، Secret (یک‌بار نمایش، ذخیره امن)، Timeout، MaxRetries.
- امضا: `X-Tara-Signature: t=<unix_seconds>,v1=<hex(HMAC_SHA256(secret, t + "." + raw_body))>`؛ پنجره زمانی پیشنهادی ۵ دقیقه؛ `X-Tara-Event-Id` و `X-Tara-Event-Type` در Header.
- Replay Protection در سمت گیرنده: بررسی Timestamp + EventId + عدم پردازش دوباره؛ TARA نیز Delivery Idempotent بر اساس `(SubscriptionId, EventId)`.
- Retry با Exponential Backoff و Jitter (مثلاً 5s, 30s, 2m, 10m, 1h، حداکثر ۱۰ تلاش) و سپس Dead Letter قابل مشاهده/Retry دستی.
- محدودیت‌ها: Concurrent Delivery محدود، Rate Limit per Subscription، SSRF Guard (ممنوعیت Loopback/Private/Metadata بدون Allowlist صریح، Resolve و بررسی IP در زمان اتصال، عدم Follow Redirect پیش‌فرض یا محدودیت ۳)، timeout و حداکثر خواندن پاسخ.
- ارسال Webhook هرگز در مسیر پاسخ Redirect یا Management Request انجام نمی‌شود؛ فقط از Outbox/Delivery Job.
- Delivery History شامل Status، Attempts، StatusCode، LastError بدون ذخیره Payload حساس.

## ۴. API Consumer Management (L4)

- Application Registration: نام، Environment، Tenant اختیاری، Scopes، Expiry، IP Restriction، Owner.
- احراز هویت: API Key با هدر `X-Api-Key` یا `Authorization: Bearer` (OAuth/OIDC در صورت پشتیبانی IdP). کلید فقط یک‌بار در زمان ساخت/چرخش نمایش داده می‌شود؛ ذخیره Hash با Salt (الگوی `GatewayApiKeys`).
- چرخش کلید (Rotate): کلید جدید + مهلت کوتاه کلید قدیم (Overlap) یا Revoke فوری.
- Scopeها از همان Permission Catalog (`links.create`, `links.view`, `links.analytics.view` و ...)؛ اعمال در Backend.
- Quota و Rate Limit per Consumer/Tenant؛ گزارش مصرف (`LastUsedUtc`, تعداد درخواست/روز، 429).
- Revoke فوری با Audit.
- تصمیم Additive با Gateway API Keys موجود: در صورت امکان توسعه مدل موجود برای Scope/Expiry/IP یا جدول `links.ApiConsumers`؛ جزئیات در `ADR-LINK-07` و L4 تثبیت می‌شود.

## ۵. یکپارچه‌سازی با سامانه‌های هدف

### ۵.۱ RASA (اعلان SMS/Email)

| نیاز | قرارداد پیشنهادی |
| --- | --- |
| ایجاد لینک قبل از ارسال SMS/Email | `POST /api/v1/environments/{envId}/links` با Scope `links.create`؛ عنوان، مقصد، `validUntilUtc`، `campaignId`/`notificationId`/`messageId` در Metadata لینک (فیلدهای `externalRef` Additive) |
| اتصال به Notification/Message/Campaign | ذخیره `externalRefs` (کلید/مقدار محدود) روی Link یا Campaign؛ ایندکس برای Query گزارش |
| رویداد کلیک | `tara.link.clicked` (در صورت نیاز بازاریابی، پس از Dedup و بدون PII) یا Polling گزارش؛ گزارش تعداد بازدید پیام با فیلتر `externalRef`/Campaign |
| تعیین اعتبار | `validUntilUtc`؛ انقضای خودکار در Resolver و رویداد `expired` |
| عدم وابستگی اجباری | Timeout کوتاه (مثلاً 2s) و Circuit Breaker در RASA؛ در صورت خطا، ارسال پیام متوقف نشود؛ لینک در صف Retry ساخته شود |
| E2E | تا زمان دسترسی به RASA واقعی: Mock Contract + Consumer Test؛ اتصال واقعی فقط با تست End-to-End تأیید می‌شود |

پیشنهاد Endpoint کمکی (Additive، L4): `POST /api/v1/environments/{envId}/link-integrations/rasa/messages/{messageId}/link` یا استفاده مستقیم از Create Link با فیلدهای `externalRefs`. برای MVP L1 فقط Create Link عمومی کافی است؛ قرارداد نهایی در L4 با مالک RASA تثبیت می‌شود.

### ۵.۲ JAM، LMS و TMS

| سامانه | سناریو | لینک کوتاه | نکته |
| --- | --- | --- | --- |
| LMS | ثبت‌نام دوره/کلاس/آزمون | لینک با تاریخ اعتبار دوره، Category آموزشی | عدم قرار دادن Token ثبت‌نام در Query قابل مشاهده؛ استفاده از توکن یک‌بارمصرف سمت LMS در مقصد |
| TMS | فرم/صفحه اختصاصی/اطلاع‌رسانی | لینک زمان‌دار + UTM/کمپین | لینک‌های اطلاع‌رسانی با QR در L2 |
| JAM | فرم/رویداد/صفحه | لینک با Custom Slug خوانا | کنترل Permission و Tenant |
| عمومی | لینک اشتراک‌گذاری | زمان‌دار/محدود با Access Policy L2 | لینک کوتاه جایگزین AuthZ مقصد نیست |

قرارداد مشترک: REST API استاندارد + Webhook برای `clicked` در صورت نیاز؛ یا Polling `GET /links/{id}/analytics` با Scope `links.analytics.view`. هیچ سامانه‌ای مستقیم به DB متصل نمی‌شود.

### ۵.۳ RAAVI و CDN

| نیاز | قرارداد |
| --- | --- |
| لینک اشتراک‌گذاری زمان‌دار | Link با `validUntilUtc` + سیاست L2 (سقف مصرف/رمز) + مقصدی که خودش Signed URL/CDN Token معتبر دارد |
| اتصال به مجوز دسترسی منبع | TARA فقط Redirect می‌کند؛ سامانه مقصد/CDN مسئول صدور و بررسی امضای دسترسی است؛ TARA مجوز دسترسی صادر نمی‌کند |
| لینک کوتاه محتوای آموزشی/Download | لینک به CDN با URL امضاشده کوتاه‌مدت؛ هشدار: اگر Signed URL در مقصدِ لینک کوتاه باشد و لینک طولانی‌مدت باشد، عملاً دسترسی تمدید می‌شود؛ بنابراین برای محتوای خصوصی باید مقصد یک Endpoint واسط AuthZ یا Signed URL با انقضای هم‌زمان باشد |
| عدم دور زدن Auth | مستندسازی صریح: URL کوتاه به‌تنهایی مجوز نیست؛ تست امنیتی که لینک بدون AuthZ مقصد کار نکند |
| CDN Local FS | طبق محدودیت موجود TARA: CDN روی Local FS بدون همسانی فایل Scale-out ممنوع؛ لینک‌های CDN باید به URL معتبر و در دسترس اشاره کنند |

## ۶. SDK و نمونه استفاده (پیشنهادی)

- SDK نازک (C#/.NET در L4، و در صورت نیاز JavaScript) روی REST API با:
  - مدیریت Token/API Key، Timeout، Retry امن فقط برای عملیات Idempotent (Create با `Idempotency-Key`)، Circuit Breaker، لاگ بدون Secret.
- نمونه ایجاد لینک (cURL):

```bash
curl -X POST "https://tara.example.ir/api/v1/environments/{envId}/links" \
  -H "Authorization: Bearer $TARA_TOKEN" \
  -H "Idempotency-Key: $(uuidgen)" \
  -H "Content-Type: application/json" \
  -d '{
    "title": "دعوت‌نامه جلسه",
    "domainId": "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
    "destinationUrl": "https://lms.example.ir/join/abc",
    "validUntilUtc": "2026-12-31T23:59:59Z"
  }'
```

- **Integration Mock:** برای RASA/JAM/LMS/TMS/RAAVI/CDN در نبود دسترسی واقعی، Mock Contract (WireMock/Stub در تست) تولید می‌شود؛ اما وضعیت Integration «Mocked» ثبت می‌شود نه «Completed» تا تست E2E واقعی انجام شود.

## ۷. امنیت یکپارچه‌سازی

- IP Restriction برای Consumerهای سازمانی (اختیاری؛ در صورت نیاز به NAT مشترک، CIDR دقیق).
- همه فراخوانی‌ها HTTPS؛ عدم ارسال Token در Query String.
- Webhook Secret قابل چرخش؛ امضای HMAC؛ عدم اعتماد به Payload بدون امضا.
- SSRF Guard یکسان برای Webhook و Health Probe (کنترل DNS Rebinding و IPهای ممنوع).
- Audit همه فراخوانی‌های مدیریتی؛ Correlation ID مشترک بین سامانه‌ها (هدر `X-Correlation-Id`).
- Event Payload حداقلی و بدون PII/Secret.

## ۸. تست‌های یکپارچه‌سازی

1. Contract Test برای همه Endpointهای مصرف‌شده توسط سامانه‌ها.
2. Mock RASA: قطع TARA Link باعث توقف ارسال پیام نمی‌شود (Timeout/Circuit Breaker).
3. تست Webhook: امضای صحیح، Timestamp کهنه، تکرار Event، Retry، DLQ، Retry دستی.
4. تست SSRF Webhook/Health با آدرس‌های Loopback/Metadata/Private و DNS Rebinding.
5. تست API Consumer: Scope، Expiry، Revoke، Rotation، IP Restriction، Rate Limit.
6. تست E2E با حداقل یک سامانه واقعی در دسترس (در L4) و ثبت شواهد.
