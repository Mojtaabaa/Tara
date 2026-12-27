# عیب‌یابی (Troubleshooting) — TARA Link

> نسخه: L0 / 2026-12-27 — سناریوهای پیش‌بینی‌شده برای L1+؛ پس از پیاده‌سازی با خطاهای واقعی به‌روز می‌شود.

## ۱. لینک کوتاه Redirect نمی‌شود (404)

| علت احتمالی | بررسی | راه‌حل |
| --- | --- | --- |
| Flag خاموش است | مقدار `Tara:Link:ResolverEnabled` در Proxy | فعال‌سازی طبق فرآیند مجاز (نه در Production بدون پذیرش) |
| Host در Snapshot نیست | Host نرمال‌شده در `links.json` و تطابق با Host درخواست؛ Binding IIS/VIP | ثبت/تأیید دامنه و Publish؛ بررسی Forwarded Headers معتبر |
| دامنه Pending/Disabled است | `VerificationStatus`/`Enabled` دامنه | تأیید TXT/Admin، فعال‌سازی، Publish |
| لینک حذف/مقصد نبوده یا Snapshot قدیمی است | وضعیت لینک در Management و Version LKG در Node | Publish و بررسی Watcher/Readiness |
| Path چند Segment یا Reserved است | Path درخواست | استفاده از `https://{domain}/{slug}` تک‌Segment |
| Slug اشتباه Case | تطبیق Case-Insensitive است؛ بررسی فاصله/کاراکتر اضافه | اصلاح URL |

## ۲. لینک کوتاه 410 برمی‌گرداند (غیرفعال/منقضی)

- `IsEnabled=false` یا `ValidUntilUtc` گذشته است یا دامنه/لینک Quarantine شده است. وضعیت لینک و Policy دامنه را بررسی کنید؛ برای تمدید `ValidUntilUtc` را ویرایش و Publish کنید.
- اگر Policy مقصد دامنه `404` تنظیم شده باشد، کد 404 دیده می‌شود نه 410.

## ۳. درخواست به مسیرهای TARA دچار اختلال شده است

- بررسی کنید Host آن Route به اشتباه به‌عنوان LinkDomain ثبت نشده باشد؛ Publish Validation باید تعارض را رد کند.
- مسیرهای داخلی `/health`, `/metrics`, `/ops`, `/api` هرگز نباید Slug شوند؛ اگر چنین شد، باگ Resolver است و باید گزارش/رفع شود.
- بررسی Config `ResolverEnabled` و Snapshot؛ در اضطرار Flag را خاموش کنید (Rollback سریع).

## ۴. Publish تغییرات Link اعمال نمی‌شود

| بررسی | راه‌حل |
| --- | --- |
| خطای Validation (تعارض Host/Policy/داده نامعتبر) | رفع خطاهای Plan/Validate |
| Maintenance Window فعال است | پایان یا حذف Window طبق فرآیند |
| Production Approval لازم است | دریافت Approval و ارسال هدر `X-Tara-Approval-Id` |
| فایل `links.json` نوشته نشده/Checksum خطا | بررسی Log Management API و دسترسی پوشه LKG؛ ACL و فضای دیسک |
| Node فایل را بارگذاری نکرده | بررسی Watcher، Readiness، نسخه LKG در `/health/details`؛ بررسی ACL/File Lock |
| Node قدیمی/ناسازگار | Rolling Upgrade به نسخه سازگار؛ Publish روی Nodeهای سازگار |

## ۵. Redirect پشت Rate Limit است (429)

- بررسی آستانه Domain/Environment و Cookie/Header/قانون Rate Limit؛ بررسی Bot/Abuse.
- در L2 بررسی سلامت Redis؛ در صورت Fail-Closed خطای 503/429 ممکن است دیده شود.
- پاسخ `Retry-After` را محترم بشمارید؛ برای مشتریان مجاز در صورت وجود Policy، Allowlist یا Limit بالاتر تعریف کنید (با Audit).

## ۶. لینک‌های حساس (L2) 503 می‌دهند

- علت غالب: Redis در دسترس نیست یا Verifier/Policy معتبر نیست. این رفتار **Fail-Closed** است؛ Redis را بازیابی کنید.
- پس از بازیابی، Reconciliation بین Redis و `LinkUsageCounters` را بررسی کنید؛ اختلاف را با Alert/Job پیگیری کنید.
- رمز اشتباه ≠ 503: باید صفحه چالش/401-صفحه خطا باشد؛ بررسی Log برای Secret ممنوع است.

## ۷. Analytics یا داشبورد خالی/ناقص است

- بررسی Flag `Analytics:Enabled`، عمق صف و `events_dropped_total`.
- در L2 بررسی RabbitMQ/Consumer/DLQ؛ در L1 بررسی دسترسی Proxy به Ingestion Endpoint و Auth سرویس.
- بررسی `EventId` تکراری (Dedup) و بازه/فیلترهای گزارش؛ Region/Country فقط در صورت GeoIP فعال پر می‌شود.
- داده قدیمی‌تر از Retention باید حذف شده باشد؛ اگر نبود Job پاک‌سازی را بررسی کنید.

## ۸. خطای 409/412/428 در API

- `409`: Slug/Domain تکراری، حذف دامنه دارای لینک، یا Idempotency-Key با Payload متفاوت. پیام Problem Details را بررسی کنید.
- `412`: ETag قدیمی است؛ GET جدید و ارسال `If-Match` به‌روز.
- `428`: هدر `If-Match` (یا Approval در Publish Production) ارسال نشده است.

## ۹. خطای 403/401 در پنل یا API

- `401`: Token منقضی/نامعتبر یا هدر Authorization نادرست.
- `403`: Permission کافی نیست (`links.*`) یا Tenant Scope نامطابق؛ Claimهای Token/نقش را بررسی کنید؛ برای `TenantOperator` تطابق `tara_tenant` با منبع.
- برای Viewer همه Writeها باید 403 باشند؛ اگر منو دیده می‌شود ولی API 403 می‌دهد، Cache UI/Config را بررسی کنید (کنترل واقعی Backend است).

## ۱۰. Import/Export یا QR خطا می‌دهد (L2)

- حجم/تعداد ردیف بیش از Limit → 400/413؛ فایل را تقسیم کنید.
- خطای Template/فرمت → Error Report Job را بررسی کنید؛ فایل خالی/Encoded نامعتبر را اصلاح کنید.
- QR Decode نمی‌شود → ECC/اندازه/حاشیه/لوگوی بیش از حد بزرگ؛ با Template پیش‌فرض تست کنید.
- خروجی CSV/Excel مشکل امنیتی دارد → بررسی Sanitize Formula و ارتقای نسخه.

## ۱۱. Webhook تحویل نمی‌شود (L4)

- بررسی Subscription Enabled، Event انتخابی، Delivery History و Attempts/NextAttempt.
- بررسی امضای HMAC/Timestamp در گیرنده (اختلاف ساعت، Secret چرخیده).
- بررسی SSRF Guard (مقصد به IP خصوصی/Metadata می‌رود؟)، Timeout و SSL؛ Retry دستی و DLQ.
- بررسی Flag `Webhooks:Enabled` و Job Delivery.

## ۱۲. جمع‌آوری اطلاعات برای پشتیبانی

- Correlation ID/Trace ID از پاسخ/Problem Details.
- زمان UTC رخداد، Host/Path (بدون Query حساس)، نسخه Snapshot/links.json، وضعیت Flag.
- وضعیت `/health/details` (داخلی) و متریک‌های مرتبط.
- **هرگز** Secret، رمز لینک، Token، Connection String یا Query حساس را در تیکت/Log قرار ندهید.
