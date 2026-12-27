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

## L2 Implementation Update (2026-12-28) — Accepted for L2 Development

- **Status:** Accepted for L2 implementation (D-01).
- SQL Server is the sole authoritative store for password hashes and atomic Single-Use/Limited-Use consumption.
- Consumption uses a conditional SQL `UPDATE ... SET UsedCount = UsedCount + 1 WHERE ... UsedCount < UsageLimit` with idempotency key record `UsageConsumptions`; ambiguous/failed state is fail-closed and never retried as an automatic new consumption.
- Redis is optional for cache, distributed rate limiting and distributed security controls only. Ordinary links without an explicit distributed policy never call Redis. Redis failure is fail-closed by default; explicit fail-open requires both link policy `RateLimitFailOpen` and environment `Tara:Link:RateLimit:AllowFailOpen=true` and is rejected for security-sensitive controls.
- Password verification is PBKDF2-SHA256 with random salt and 210,000 iterations in SQL Server. Hash never enters snapshot, logs, analytics, cache, export or responses. Password changes update `PasswordUpdatedUtc`/snapshot epoch, invalidating existing grant cookies after publish.
- Password form and usage confirmation use signed, expiring CSRF tokens, POST-only forms, no-store responses, no query-string password, FA/EN/RTL/LTR error/forms. HEAD/prefetch/bot confirmation never consumes usage. Consumption is recorded before redirect; disconnect after commit does not re-enable reuse.
- Proxy resolver multi-node grant cookies are HMAC-signed with shared configured key (`Tara:Link:Security:GrantSigningKey`); production/staging must configure the secret via secret store.
- Evidence: `LinkSecurityService`, `LinkResolverMiddleware`, `LinkPasswordHasher`, SQL concurrency tests (20 concurrent consumption requests, exact limit, same-key idempotency), Proxy L2 tests.

## References (L2 additions)
`src/ControlPlane/TARA.Persistence/Links/LinkSecurityService.cs`, `LinkPasswordHasher.cs`, `LinkResolverMiddleware.cs`, `LinkL2SecurityTests.cs`, `LinkConcurrencyTests.cs`, `LinkL2ResolverProxyTests.cs`