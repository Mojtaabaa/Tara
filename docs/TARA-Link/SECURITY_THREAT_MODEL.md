# مدل تهدید امنیتی (Security Threat Model) — TARA Link

> نسخه: L0 / 2026-12-27 — وضعیت: طراحی و برنامه‌ریزی‌شده  
> مبنای مدل موجود: `docs/Security/TARA-Threat-Model.md` و `docs/Markdown/03_SAD.md`  
> روش: تحلیل دارایی‌ها، مرزهای اعتماد، STRIDE + تهدیدهای اختصاصی URL Shortener و کنترل‌های الزامی

## ۱. دارایی‌ها و مرزهای اعتماد

### دارایی‌ها
- یکپارچگی مقصد لینک‌ها و تنظیمات مسیریابی (جلوگیری از تغییر غیرمجاز مقصد).
- محرمانگی رمز لینک‌ها، Secret Webhook، API Keyها، Tokenها و داده‌های Tenant.
- دسترس‌پذیری Resolver و صحت پاسخ‌های Redirect.
- اعتبار دامنه‌های سازمانی و جلوگیری از Domain Hijacking.
- یکپارچگی Audit و رویدادها؛ صحت Analytics و شمارنده‌های مصرف.
- حریم خصوصی بازدیدکنندگان (IP، Query String، UTM، Device Fingerprint).

### مرزهای اعتماد
1. **Public Edge:** مرورگر/بازدیدکننده → IIS/VIP → Proxy.Host. هیچ ورودی این مرز قابل اعتماد نیست.
2. **Management Network:** کنسول/API → Management API؛ فقط شبکه مدیریت، JWT/OIDC/mTLS.
3. **Data Plane ↔ Control Plane:** دریافت Snapshot/LKG، Heartbeat/ACK؛ Data Plane هرگز به SQL متصل نمی‌شود.
4. **Control Plane → SQL:** فقط شبکه مدیریت؛ حساب حداقلی؛ Backup رمزگذاری‌شده.
5. **Control Plane ↔ Redis/RabbitMQ:** شبکه داخلی/TLS؛ داده‌های حساس فقط در Redis با ACL/رمزگذاری شبکه.
6. **Data Plane → Backendهای مقصد:** Redirect هیچ اتصال خروجی ایجاد نمی‌کند؛ فقط Health/Webhook در Control Plane/Health Worker با کنترل SSRF.
7. **سامانه‌های یکپارچه (RASA/JAM/LMS/TMS/RAAVI/CDN):** ترافیک API با Scope محدود و بدون اعتماد ضمنی به Header.

## ۲. جدول تهدیدها و کنترل‌ها

| شناسه | تهدید | مسیر/سناریو | کنترل الزامی | فاز | تست |
| --- | --- | --- | --- | --- | --- |
| T-01 | Open Redirect Abuse / Phishing | ساخت لینک با مقصد مخرب یا تغییر مقصد توسط کاربر غیرمجاز | فقط کاربر مجاز (Permission) می‌تواند لینک بسازد/تغییر دهد؛ Anonymous Create خاموش؛ Domain Allow/Blocklist، URL Blocklist، Quarantine، Report Abuse، Audit؛ 301/308 فقط با تأیید صریح | L1/L2 | ایجاد توسط کاربر فاقد Permission → 403؛ URL ممنوع → 422؛ Blocklist |
| T-02 | SSRF از طریق مقصد/Health/Webhook/QR Logo | مقصد به `127.0.0.1`، `169.254.169.254`، شبکه خصوصی یا DNS Rebinding اشاره کند | در ایجاد/ویرایش اعتبارسنجی Scheme/Host؛ Resolve DNS و بررسی همه IPها؛ ممنوعیت Loopback/Link-Local/Metadata/Private به‌جز Allowlist صریح Tenant؛ در Probe/Webhook اعتبارسنجی مجدد در زمان اتصال (Connect Callback/Socket)؛ محدودیت Redirect≤3، Timeout، حداکثر Response Size؛ عدم Probe مقصد خارجی بدون تأیید | L1/L2/L3/L4 | تست SSRF به Metadata/Localhost/IPv6/Decimal IP/DNS Rebinding |
| T-03 | XSS در صفحه خطا/پنل | Title/Description/Slug/URL مخرب در HTML رندر شود | Encode در UI/Vue؛ صفحه خطای Resolver بدون درج ورودی خام؛ CSP سخت‌گیرانه روی پاسخ‌های Resolver؛ Slug Regex سخت | L1 | Payloadهای XSS در Title/Slug/Destination → خروجی Encode |
| T-04 | SQL Injection | فیلتر/مرتب‌سازی/جست‌وجو با ورودی کاربر | EF Core Parameterized؛ Whitelist ستون‌های Sort؛ بدون Raw SQL با ورودی کاربر؛ تست منفی | L1 | ورودی‌های `' OR 1=1` در فیلتر/Sort |
| T-05 | CSRF | فرم‌های حساس (تأیید لینک رمزدار) یا API با Cookie | Console از JWT Bearer استفاده می‌کند؛ فرم عمومی تأیید دارای Antiforgery/Token یک‌بارمصرف؛ OIDC Handoff Cookie با SameSite/HttpOnly؛ APIهای Cookie-based (در صورت افزودن) CSRF Token | L1/L2 | درخواست Cross-Site بدون Token → 403 |
| T-06 | Header Injection / Response Splitting | ورود CR/LF یا کاراکتر کنترل در Destination/Query Param/Slug برای تزریق `Location` | Reject کاراکتر کنترل/CR/LF در URL/Slug/پارامتر؛ ساخت `Location` با UriBuilder/Encoding؛ تست هدر خروجی | L1 | `%0d%0aSet-Cookie` در Query/Slug |
| T-07 | Host Header Injection | مهاجم `Host` جعلی برای دسترسی به لینک Tenant دیگر یا Cache Poisoning | نگاشت Host فقط از Snapshot معتبر و نرمال‌شده؛ عدم اعتماد به `X-Forwarded-Host` مگر از Proxy مورد اعتماد با تنظیم موجود؛ Unknown Host → عبور/404 نه Redirect؛ Cache Key شامل Host | L1 | Host جعلی/Tenant دیگر → 404؛ Cache Poisoning |
| T-08 | Redirect Loop | Destination به همان Short URL/Slug اشاره کند | بررسی در Create/Update؛ بررسی Runtime خودارجاعی؛ محدودیت زنجیره در صورت پشتیبانی | L1 | Loop self/چرخه دو لینکی |
| T-09 | Slug Enumeration / Brute Force | حدس Slugهای کوتاه یا اسکن دامنه | CSPRNG طول حداقل ۸ با Alphabet ۳۲تایی؛ Rate Limit Redirect؛ عدم افشای تفاوت 404/410 در صورت Policy؛ پایش نرخ خطا | L1/L2 | اسکن حجمی → 429؛ اندازه Keyspace |
| T-10 | Bot Abuse / DDoS | درخواست انبوه به Redirect یا API | Rate Limit چندلایه (Domain/IP/Visitor/User/Tenant)، Concurrency Limit، Request Limits موجود، Queue Analytics محدود، عدم پردازش سنگین در Resolver | L1/L2 | Load/Stress + Rate Limit 429 |
| T-11 | Race Condition در Single-Use/Limited | درخواست‌های هم‌زمان از چند Node از سقف عبور کنند | شمارنده اتمیک Redis Lua + Fail-Closed؛ عدم اتکا به آمار غیرهمزمان؛ Interstitial برای مصرف؛ Reconciliation | L2 | ۱۰۰ درخواست هم‌زمان روی Single-Use → فقط ۱ موفق |
| T-12 | Tenant Isolation Bypass / IDOR | تغییر `linkId`/`domainId` یا Header/Tenant Claim برای دسترسی به Tenant دیگر | اعمال Tenant Scope در همه Queryها؛ بررسی مالکیت Domain/Category/Tag/Link؛ تست منفی؛ TenantId در Cache Key/Event/Job؛ عدم اعتماد به Tenant Header دلخواه بدون Claim | L1 | تست دو Tenant با ID یکدیگر → 404/403 |
| T-13 | Mass Assignment / Privilege Escalation | ارسال فیلدهای سیاست/وضعیت/TenantId غیرمجاز در Body | DTO جداگانه برای Create/Update؛ Whitelist فیلدها؛ فقط Admin می‌تواند TenantId عوض کند؛ اعتبارسنجی نقش در Backend نه UI | L1 | ارسال `isEnabled`/`tenantId` توسط Viewer/TenantOperator |
| T-14 | Cache Poisoning / Stale Sensitive Cache | Cache پاسخ عمومی برای لینک حساس یا کلید بدون Host/Tenant | Cache فقط برای لینک‌های غیرحساس مجاز؛ کلید شامل Environment/Host/Slug/Version؛ `no-store` برای حساس/خطا؛ Negative Cache کوتاه؛ Invalidation پس از Publish | L1/L2 | تست تغییر مقصد و حساس‌ها |
| T-15 | DNS Rebinding | دامنه مقصد ابتدا IP مجاز و سپس IP خصوصی برگرداند | بررسی در زمان اتصال (نه فقط Resolve اولیه) در Probe/Webhook؛ اتصال به IP تأییدشده با Host Header اصلی یا محدودیت Policy؛ عدم Active Probe پیش‌فرض | L3/L4 | تست DNS Rebinding با شبیه‌ساز |
| T-16 | Webhook Replay / Forgery | ارسال دوباره Payload با امضا یا جعل Source | HMAC-SHA256 روی `timestamp + body`؛ پنجره زمانی (مثلاً ۵ دقیقه)؛ EventId/Nonce؛ Idempotency در Receiver مستند؛ Secret چرخشی؛ تأیید TLS؛ عدم ارسال به آدرس‌های داخلی بدون Allowlist | L4 | Replay قدیمی → رد؛ امضای غلط → رد |
| T-17 | Spreadsheet Formula Injection | سلول CSV/Excel با `=CMD(...)` یا `+`/`-`/`@` | پیشوند امن/Quote در Export؛ هشدار در Import؛ محتوای فایل در Log نه؛ تست سلول‌های خطرناک | L2 | Export مقدار `=1+1` → خنثی |
| T-18 | Malicious URL Abuse (Domain Blocklist) | استفاده از سرویس برای فیشینگ/بدافزار | Domain/URL Blocklist، Quarantine، Abuse Report، غیرفعال‌سازی فوری + Invalidation حداکثر تا SLO، Audit، امکان الزام Admin برای Domain جدید؛ اتصال به سرویس خارجی فقط با مجوز | L1/L2 | لینک Quarantined → 410/403؛ Blocklist |
| T-19 | Secret Leakage | Password/Webhook Secret/API Key در Log، Audit، Snapshot، Export یا خطا | عدم ذخیره Plain؛ Redaction در ActivityLogging برای مسیرهای Link/Webhook؛ Snapshot فقط Metadata/Verifier Reference؛ Export/Import بدون Secret؛ پوشش تست‌ها | L1/L2/L4 | جست‌وجوی Secret در Log/Audit/Export → نبود |
| T-20 | Activity Log Body Capture Leak | Middleware موجود بدنه Write را ذخیره می‌کند | افزودن Redaction صریح برای `password`, `secret`, `token`, `destinationUrl` حساس در `ActivityLoggingMiddleware` پیش از L2 | L1/L2 | تست ذخیره Audit برای رمز لینک |
| T-21 | Unsafe Redirect to Non-HTTP Scheme | `javascript:`/`data:` در Destination | Whitelist فقط `http`/`https` در Domain/Common و Resolver؛ تست | L1 | Schemeهای ممنوع → 422/400 |
| T-22 | Credential in URL / URL Parsing Ambiguity | `http://user:pass@host`، Unicode، Backslash، Host مبهم، Trailing Dot، Port نامعتبر | Reject UserInfo؛ نرمال‌سازی Host/IDN؛ رد Backslash/کنترل؛ اعتبارسنجی پورت؛ تست‌های Ambiguity (پارسر .NET در برابر مرورگر) | L1 | مجموعه تست URL Ambiguity |
| T-23 | Rate Limit Bypass / Redis Outage | دور زدن Limit با IP جعلی یا قطع Redis | استخراج IP معتبر از Connection/Forwarded معتبر؛ کلید شامل Domain/IP؛ سیاست صریح Fail-Open/Closed؛ Fail-Closed برای حساس‌ها | L1/L2 | تست قطع Redis و X-Forwarded جعلی |
| T-24 | Unauthorized Publish/Rollback | تغییر تنظیمات یا فعال‌سازی نسخه قدیمی مخرب | Policy Admin + Approval Production موجود + Maintenance Window + Audit؛ Link Publish از همان مسیر | L1 | Viewer/ TenantOperator نمی‌تواند Publish کند |
| T-25 | Supply Chain / Package Risk | بسته QR/Excel آسیب‌پذیر یا ناشناخته | درخواست تأیید بسته، Pin نسخه، Lock File، Vulnerability Scan CI، بررسی لایسنس | L1/L2 | CI Vulnerability Scan |
| T-26 | DoS via QR/Export/Import بزرگ | درخواست QR با اندازه عظیم یا فایل چند صد مگابایتی | محدودیت ابعاد QR/رنگ/لوگو؛ محدودیت حجم و ردیف Import؛ Job پس‌زمینه؛ Timeout؛ Rate Limit | L2 | درخواست بزرگ → 400/413 |
| T-27 | Privacy Leak در Analytics | ذخیره IP کامل، Query String، Token یا PII | عدم ذخیره IP کامل؛ VisitorKey با HMAC روزانه؛ حذف Query/Token؛ Retention؛ مستندسازی حریم خصوصی | L1/L2 | بازرسی رکورد ذخیره‌شده |
| T-28 | Snapshot Tampering | دستکاری فایل `links.json` روی دیسک Node | ACL محدود پوشه LKG به حساب سرویس؛ Checksum/SHA256 داخلی و مقایسه؛ File Watcher فقط فایل معتبر؛ هشدار در Checksum نامعتبر | L1 | تست Checksum نامعتبر → نسخه قبلی حفظ |
| T-29 | Cross-Tenant Analytics/Export | گزارش یا Export شامل داده Tenant دیگر | Filter اجباری TenantId در Query/Report/Export/Job؛ تست منفی | L1+ | دو Tenant در گزارش/Export |
| T-30 | Misconfigured Feature Flag / Default On | فعال شدن ناخواسته ماژول در Production | پیش‌فرض `false` در Production config؛ تست Startup؛ مستندسازی Runbook | L1 | تست Config پیش‌فرض |

## ۳. کنترل‌های امنیتی پایه (Baseline)

- **TLS:** گواهی معتبر در لایه ورودی؛ عدم غیرفعال‌سازی اعتبارسنجی گواهی در کد (قاعده AGENTS).
- **Security Headers روی پاسخ Resolver:** `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Content-Security-Policy: default-src 'none'; style-src 'self'; img-src 'self' data:; form-action 'self'; frame-ancestors 'none'`, `Cache-Control` مناسب. HSTS در IIS/لایه TLS.
- **CORS:** Resolver عمومی CORS ندارد؛ Management API از Policy موجود؛ Originهای غیرمجاز رد.
- **Authentication:** هیچ Anonymous Create/Management؛ ورود با JWT/OIDC؛ API Consumer L4 با Scope.
- **Rate Limiting:** API مدیریت و Redirect؛ پاسخ 429 + Retry-After.
- **Password Hashing:** PBKDF2-SHA256 با Salt یکتا و Iteration بالا (پیشنهاد ≥ 210,000 برای L2؛ Argon2id فقط با تأیید بسته جدید).
- **Secret Rotation:** کلیدهای JWT/API Key/Webhook Secret/Redis با فرآیند چرخش و Audit؛ Webhook Secret قابل چرخش با پنجره هم‌پذیری.
- **Logging:** بدون Query String کامل، بدون Body حساس، بدون IP کامل در Analytics Link؛ Correlation ID برای ردیابی.
- **Backup:** SQL Backup رمزگذاری‌شده؛ فایل‌های LKG شامل داده محرمانه نیستند (Commit نشوند).
- **Dependencies:** بسته جدید فقط با ADR/تأیید؛ Scan آسیب‌پذیری در CI.

## ۴. ماتریس Residual Risk و تصمیم‌های باز

| ریسک باقی‌مانده | دلیل | کاهش/تصمیم |
| --- | --- | --- |
| SSRF در Active Health Check خارجی | Probe از داخل شبکه انجام می‌شود | پیش‌فرض غیرفعال؛ فعال‌سازی per-destination با تأیید Admin و Allowlist؛ کنترل DNS Rebinding در زمان اتصال |
| از دست رفتن رویداد Analytics در Buffer پر | سیاست عدم بلاک Redirect | متریک Drop + هشدار؛ ظرفیت Buffer قابل تنظیم؛ در L2 RabbitMQ + Persistence بهبود می‌دهد |
| از دست رفتن شمارنده مصرف در خطای Redis | Redis حافظه‌ای است | AOF/High Availability برای Redis؛ Fail-Closed و Alert؛ Reconciliation با SQL؛ پذیرش ریسک مستند |
| Enumeration لینک‌های عمومی | ماهیت URL کوتاه | طول کافی + Rate Limit + عدم افشای Metadata |
| Bot Detection/GeoIP ناقص | تقریبی بودن | برچسب «تقریبی»؛ عدم تصمیم امنیتی قطعی بر اساس آن |
| رفع Baseline OpenAPI | تست از پیش ناموفق | رفع در اولین بسته L1 با تأیید (`D-08`) |

## ۵. چک‌لیست Security Review برای هر فاز

1. هر Endpoint جدید `[Authorize(Policy=...)]` و Tenant Scope دارد.
2. هیچ DTO به Entity متصل نیست و فیلدهای حساس Whitelist شده‌اند.
3. تست‌های منفی Permission/Tenant/Validation/Input Injection وجود دارند.
4. هیچ Secret در Snapshot/Log/Audit/Export/Fixture نیست.
5. Rate Limit و Size Limit اعمال شده است.
6. خروجی خطا Problem Details بدون Stack Trace/اطلاعات داخلی است.
7. SSRF/Redirect/Header Injection برای هر ورودی URL/Host/Header تست شده است.
8. Feature Flag پیش‌فرض خاموش و مسیر خاموش تست شده است.
9. Regression TARA موجود اجرا و نتیجه واقعی گزارش شده است.

## L2 Threat Model Addendum (2026-12-28)

| Threat | L2 Control / Evidence |
| --- | --- |
| Password hash/plaintext leakage in snapshot/log/analytics/response/export | Hash only in SQL (`PasswordHash`), excluded from snapshot/DTO/export/outbox; tests assert no hash/password in snapshot/responses/outbox; redaction middleware existing |
| Password brute force / credential stuffing | Per link+client rate limiter (local or Redis fail-closed), signed CSRF token, POST only, no query-string password, 429/401 responses; tests |
| Single/Limited use race / double spend / replay | SQL conditional atomic UPDATE + idempotency `UsageConsumptions` key, 20-way SQL tests; fail-closed on ambiguity; replay same signed token idempotent, new token hits limit; no decrement |
| Bot/prefetch/HEAD consuming sensitive links | GET interstitial, POST signed confirmation, HEAD/bot/prefetch blocked from consumption; tests |
| Access policy bypass / header spoofing / GeoIP fail-open | Proxy trusted proxy/fail-closed forwarding preserved; CIDR/device/browser/OS/country checks; missing GeoIP fails closed 503; tests |
| Redis outage / poisoning / normal-link dependency | Redis only when explicit distributed policy or cache enabled; normal links memory snapshot only; fail-closed rate limit (explicit fail-open only low-risk config), cache fallback with error metric; key includes env/scope/version |
| RabbitMQ outage / queue growth / poison message | Bounded channel + Wait/TryWrite drop metrics; publish retry + local fallback or dead letter; consumer retry/DLQ + SQL EventId dedup; redirect independent; tests with fake broker |
| Formula/CSV injection, malicious XLSX, zip traversal, oversized files | Import limits 2 MB/2000 rows/100 IDs, formulas rejected, password/secret columns rejected, export sanitizes leading `= + - @` and control chars, ZIP filenames sanitized, no user path writes; tests |
| Password/secret in bulk import payload | Password/secret columns rejected at preview/import; payload cleared after job; export excludes hash/password |
| SVG/logo/QR malicious input | SVG logo rejected; PNG parser max 256 KB/1024px/8-bit RGB/RGBA non-interlaced, decompression bound; QR only encodes short URL; tests |
| Internal resolver endpoint abuse | Requires `X-Tara-Link-Node-Key` fixed-time hash compare; missing config 503; feature flags gate; no user JWT needed on node link; notes for network restriction in staging |
| Management forwarded-header spoofing | Independent default-off `Tara:Management:ForwardedHeaders`, fail-closed if enabled without valid proxies/networks, policy tests; staging validation LINK-OPS-005 |
| Tenant/environment leakage via jobs/templates/analytics/abuse | Scoped queries by EnvironmentId/TenantId; tests for cross-environment/job/download isolation; cache key includes scope hash |
| Quarantined/blocked link publication | Blocklist checked on create/update; quarantined links excluded from snapshot compile; tests |
| Unbounded retention/DB growth | 90d raw/24m aggregate defaults, retention jobs roll up before purge, indexes added; staging DB growth validation pending |

Residual risks and staging labs remain tracked in `PHASE_L2_REPORT.md` and `LINK-OPS-001..011`.

## L3 Threat Model Addendum (2026-12-28)

| Threat | L3 Control / Evidence |
| --- | --- |
| Health probe SSRF to loopback/private/RFC1918/CGNAT/link-local/metadata | Scheme http/https only, reject userinfo, block metadata hosts/IPs always, inspect all resolved IPv4/IPv6 addresses, explicit AllowPrivateNetwork + exact AllowedPrivateHosts required for private; `LinkL3HealthProbeTests` (eligible/blocked cases, metadata, mixed DNS, IPv6) |
| DNS rebinding between validation and connect | Resolve/validate once and connect via `SocketsHttpHandler.ConnectCallback` to the pinned IP only; no second lookup; policy service revalidation; unit tests |
| Redirect-based SSRF / response abuse | Auto-redirect disabled by default; opt-in redirects revalidated every hop ≤5; body stream capped MaxResponseSizeBytes; timeout; no decompression; header length cap; per-worker concurrency semaphore; tests include 200/503/oversized/timeout/loopback allowlist |
| Rule injection / ReDoS / dynamic code | Whitelist field/operator AST only; no regex operator/expression compiler; depth/condition limits; header access only from AllowedHeaders; malicious strings treated as data and matched literally; unit/API tests |
| Header spoofing to influence routing | Only allowlisted headers copied into routing context; direct client spoofing still subject to same allowlist policy; trusted networks explicit config; proxy tests verify disallowed header ignored |
| Cross-tenant/environment routing data access | Every service scopes links/destinations/rules/experiments/policies by EnvironmentId (+TenantId when tenant-scoped); cross-env destination lookup returns 404; viewer/cross-tenant negative API tests |
| Routing/config concurrency races / lost updates | RowVersion ETag + If-Match (428/412) on updates/deletes; DB unique indexes; concurrency exceptions mapped; tests cover ETag required/stale/updated |
| Experiment conversion fraud / replay / duplicate counting | Visitor assignment hash check; explicit variant mismatch 400; idempotency key unique per environment + duplicate replay 200; conversion blocked Draft/RolledBack; raw visitor key never stored (SHA-256 only); tests |
| Privacy leakage via traces/analytics/simulator | Traces contain only IDs/reason/version/ms/outcome/correlation; simulator read-only; no query/header/UA/secrets; policy snapshot excludes secrets; existing redaction preserved |
| Misconfigured/broken routing causing unsafe redirect | Snapshot compiler validates targets/rules/experiment variants/health policy references; invalid snapshot rejected; resolver keeps LKG; destination URL validation/no self-redirect; fail-closed 503 when no eligible destination; proxy/API tests |
| Feature exposure before readiness | L3 flags default off; controller feature gates and capabilities; Authorization policies per action; UI permission-aware; feature-disabled tests |
| Probe worker resource exhaustion | Bounded concurrency, timeout, max response size, candidate cap, per-probe policy validation; worker only runs when flags enabled |

Residual staging validation (real outbound network, multi-node snapshot propagation, HTTPS load/soak, external probe targets) remains Pending under `LINK-OPS-001..011` and `PHASE_L3_REPORT.md`.

## L4 Addendum (2026-12-28) - L4 Threats and Controls

| Threat ID | Scenario | Control / Status |
| --- | --- | --- |
| T-L4-01 | Stolen/leaked API consumer key or key enumeration | One-time raw secret, SHA-256 hash storage, constant-time compare, prefix lookup, expiry/revocation/IP CIDR, rotation immediately invalidates old key; no key in logs/events. Tested. |
| T-L4-02 | Scope/tenant escape via API consumer | Middleware maps only configured permission claims; LinkControllerScope enforces environment claim and tenant scoping; negative tests + E2E tenant check. |
| T-L4-03 | Webhook SSRF / DNS rebinding / redirect abuse | Shared LinkAddressPolicy blocks metadata/private/loopback by default; private requires global+subscription+exact host allowlist; pinned IP connect; no auto-redirect; bounded size/time. Tested including loopback allowlist E2E. |
| T-L4-04 | Webhook secret exposure | AES-GCM encrypted at rest with required config key; returned once; rotation supported; redacted payload/events; no secret in DTO lists/logs. Tested. |
| T-L4-05 | Webhook replay/forgery/duplicate delivery | HMAC-SHA256 over timestamp.eventId.payload; headers documented; at-least-once semantics with receiver dedupe guidance; manual replay audited and creates new delivery. Tested signature verification. |
| T-L4-06 | Quota bypass/concurrency | Policy hooks fail closed with 409/429; process-local gate serializes create checks (tested); multi-node race is residual risk L4-SEC-01 Pending. |
| T-L4-07 | Conversion spam/PII leakage | Visitor key hashed only; per-visitor hourly cap; idempotency/external ID dedupe; events exclude visitor data; limits validated. |
| T-L4-08 | Report CSV/XLSX injection or unauthorized download | Existing spreadsheet cell sanitization; view/export permission split; download re-checks export permission; run content scoped by environment/tenant. |
| T-L4-09 | RASA misconfiguration/notification spoofing | Disabled by default; real adapter only with explicit config; test double clearly marked Simulated and never Sent; recipient refs only. Real RASA validation Pending (L4-SEC-05). |
| T-L4-10 | Automated action causing destructive loss | Automation never auto-purges; archive only when configured; quarantine gated by config; flags default off; expiry disable expected behavior; events/audit. |

Residual risks and required Production follow-up are detailed in `L4_SECURITY_REVIEW.md` (process-local gates/workers, key rotation drills, real RASA contract, DB uniqueness for conversions, independent pen test). Independent security sign-off remains Pending.

## RC Addendum (2026-12-28)

RC review closed High findings: SQL transactional quota locks (T-L4-06 multi-process race), atomic worker claims/leases/fencing (distributed worker integrity/duplicate corruption), tenant aggregate/inactive/automation isolation, shared SSRF protection for RASA HTTP adapter, webhook secret key-id ring rotation, test delivery race, fanout failure retry, API key prefix entropy, E2E isolation. Residual/Pending threats: global distributed rate limiting (per-node only), secret manager/key rotation drills, real RASA/RabbitMQ/external webhook/TLS egress, DB outage/clock skew/graceful shutdown under load, Staging multi-host, independent security review/pen test, accessibility audit. Details: `FINAL_SECURITY_REVIEW.md`, `KNOWN_LIMITATIONS.md`.