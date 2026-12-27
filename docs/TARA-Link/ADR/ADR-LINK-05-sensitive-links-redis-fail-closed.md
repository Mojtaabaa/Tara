# ADR-LINK-05: لینک‌های حساس (رمز/مصرف محدود) با Redis و Fail-Closed

## Status
Proposed — **نیازمند تأیید صریح** (استثنای سیاست «No SQL/Redis/RabbitMQ in hot path»)

## Context
AGENTS.md می‌گوید SQL/Redis/RabbitMQ در مسیر درخواست ممنوع است مگر Quota توزیع‌شده مصوب P3. اما L2 نیاز دارد:
- لینک رمزدار بدون ذخیره رمز در Snapshot تأیید شود.
- Single-Use/Limited-Use در چند Node به‌صورت اتمیک مصرف شود.
- در نبود امکان تصمیم مطمئن، Fail-Closed باشد.

TARA از قبل الگوی `RedisGatewayRateLimiter` را با `FailClosedOnRedisError` دارد؛ اما Snapshot/LKG نباید Secret داشته باشد (`docs/Markdown/04_Data_Model.md`).

## Decision
- در Snapshot فقط Metadata سیاست (`RequiresPassword`, `SingleUse`, `MaxUses`) قرار می‌گیرد؛ Hash رمز و شمارنده مصرف در Snapshot/Export نیستند.
- Verifier رمز (PBKDF2-SHA256 با Salt/Iteration مصوب) در SQL ذخیره و برای Data Plane به Redis منتقل می‌شود (`tara:link:secret:{environmentId}:{linkId}`)؛ Resolver فقط با Redis معتبر این لینک‌ها را سرویس می‌دهد.
- مصرف Single/Limited با Lua اتمیک در Redis انجام می‌شود؛ نتیجه به‌صورت رویداد Idempotent برای `LinkUsageCounters` در SQL ارسال می‌شود.
- در قطع/خطای Redis یا نبود Verifier معتبر: پاسخ `503 Service Unavailable` (Fail-Closed). لینک‌های عادی بدون Redis و بدون وابستگی کار می‌کنند.
- `HEAD`، Preview و Bot برای این لینک‌ها مصرف نمی‌کنند؛ مصرف با صفحه تأیید و POST (Interstitial) انجام می‌شود؛ برای لینک رمزدار صفحه چالش با Rate Limit و Antiforgery.
- Redis باید Persistence (AOF) و دسترس‌پذیری مناسب داشته باشد؛ اختلاف با SQL با Job Reconciliation و Alert بررسی می‌شود.

## Consequences
- رعایت حریم Secret در Snapshot و Export حفظ می‌شود.
- قابلیت‌های حساس در زمان قطع Redis در دسترس نیستند (Fail-Closed)؛ این رفتار باید در Runbook و SLO مستند شود.
- نیاز به تأیید معماری/امنیت برای استفاده Redis در مسیر Redirect فقط برای این دسته لینک‌ها.
- اگر این ADR رد شود، Single-Use/Limited-Use چند‌Node بدون تغییر معماری قابل تضمین نیست و باید محدود به Node/مسیر دیگری شود که نیازمندی را برآورده نمی‌کند.

## References
`RedisGatewayRateLimiter.cs`, `AGENTS.md`, `GAP_ANALYSIS.md` D-01/D-05, `SECURITY_THREAT_MODEL.md` T-11/T-23
