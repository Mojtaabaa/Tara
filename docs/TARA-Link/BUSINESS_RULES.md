# قواعد کسب‌وکار (Business Rules) — TARA Link

> نسخه: L0 — قواعد زیر «طراحی‌شده» هستند و پس از پیاده‌سازی هر فاز باید با تست و کد هم‌راستا شوند.

## ۱. شناسه و Slug

| شناسه | قاعده | مقدار پیش‌فرض |
| --- | --- | --- |
| BR-SLUG-01 | Slug در محدوده هر Domain یکتاست و یگانگی با Unique Constraint دیتابیس تضمین می‌شود | Filtered/Full Unique Index روی `(DomainId, SlugNormalized)` |
| BR-SLUG-02 | مولد خودکار از CSPRNG (`RandomNumberGenerator`) استفاده می‌کند؛ هیچ ترتیب ترتیبی یا Predicable نیست | طول پیش‌فرض ۸، قابل تنظیم ۸ تا ۱۶، Alphabet امن URL با ۳۲ کاراکتر (`a-z` بدون حروف مبهم + `2-9` یا مجموعه مصوب) |
| BR-SLUG-03 | Slugهای خودکار فقط حروف کوچک و ارقام دارند؛ طول‌ها در `LinkEnvironmentSettings` قابل تنظیم با Min ≤ Default ≤ Max | Min=8, Max=16 |
| BR-SLUG-04 | Custom Slug: ۳ تا ۶۴ کاراکتر ASCII، شروع/پایان با حرف یا رقم، فقط `a-z0-9_-`، نرمال‌سازی به Lowercase | Regex: `^[a-z0-9](?:[a-z0-9_-]{1,62}[a-z0-9])?$` |
| BR-SLUG-05 | تطبیق Slug **Case-Insensitive** است؛ مقدار نمایشی/ذخیره‌شده نرمال‌شده (Lowercase) است تا ابهام و تفاوت Case در دامنه‌های مختلف رخ ندهد | `SlugNormalized = ToLowerInvariant` |
| BR-SLUG-06 | Reserved Slugها ممنوع‌اند (پیش‌فرض: `api`, `admin`, `health`, `metrics`, `ops`, `auth`, `login`, `logout`, `static`, `assets`, `favicon.ico`, `robots.txt`, `sitemap.xml`, `_debug`, `__tara`) و فهرست از Config/Settings قابل افزودن است | فهرست بالا + پیشوندهای رزرو |
| BR-SLUG-07 | Slug نمی‌تواند شامل کاراکتر کنترلی، Space، `%`, `/`, `\`, `?`, `#`, `.`, `..`, Unicode کنترل، CR/LF، Null یا توالی مبهم مسیر باشد | Validation در Domain/Common |
| BR-SLUG-08 | Collision در ایجاد خودکار: حداکثر ۵ تلاش مجدد با CSPRNG؛ در صورت ادامه خطا 503/409 بدون افشای جزئیات | Retry 5 |
| BR-SLUG-09 | Collision در ایجاد هم‌زمان: درج در DB با Unique Constraint برنده را تعیین می‌کند؛ بازنده برای Generated تلاش مجدد و برای Custom `409 Conflict` می‌گیرد | Transaction/Constraint |
| BR-SLUG-10 | Slug حذف‌شده Soft-Delete به‌صورت Tombstone باقی می‌ماند و فوراً قابل استفاده مجدد نیست؛ آزادسازی فقط با Purge صریح پس از Retention/فرآیند مدیریتی مجاز است | `DeletedUtc` + Unique Index روی همه ردیف‌های غیر Purge‌شده |
| BR-SLUG-11 | استفاده از شناسه ترتیبی (1,2,3) به‌عنوان Slug عمومی ممنوع است؛ Custom Slug فقط با مجوز `links.create`/`links.update` | Validation/Policy |
| BR-SLUG-12 | Slug فقط روی همان Domain یکتاست؛ همان Slug روی Domain دیگر مجاز است (در صورت رعایت Tenant Isolation) | Unique `(DomainId, SlugNormalized)` |

## ۲. دامنه‌ها

| شناسه | قاعده |
| --- | --- |
| BR-DOM-01 | Host دامنه نرمال‌سازی می‌شود (Lowercase، حذف نقطه انتهایی، IDN → Punycode) و در هر Environment یکتاست؛ ثبت تکراری `409`. |
| BR-DOM-02 | هر دامنه متعلق به یک Tenant است و فقط در همان Environment قابل استفاده است؛ Cross-Environment/Tenant ممنوع. |
| BR-DOM-03 | در هر Environment یک دامنه پیش‌فرض و برای هر Tenant می‌توان یک دامنه پیش‌فرض تعیین کرد؛ Default باید `Enabled=true` و `Verified=true` باشد. |
| BR-DOM-04 | دامنه در وضعیت `PendingVerification` نباید لینک عمومی سرویس دهد؛ Resolver برای آن 404/503 سیاست‌شده برمی‌گرداند (پیش‌فرض 404). |
| BR-DOM-05 | تأیید مالکیت با DNS TXT (`_tara-link.{host}` یا رکورد مصوب) یا تأیید صریح Admin مجاز (برای دامنه‌های داخلی سازمانی) انجام می‌شود؛ هر تأیید در `LinkDomainVerifications` با Actor/Evidence ثبت می‌شود. |
| BR-DOM-06 | غیرفعال‌سازی دامنه باعث توقف سرویس لینک‌های آن می‌شود ولی داده‌ها حذف نمی‌شوند؛ فعال‌سازی مجدد پس از تأیید معتبر مجاز است. |
| BR-DOM-07 | حذف دامنه دارای لینک فعال/غیرحذف‌شده ممنوع است (`409`) مگر پس از انتقال لینک‌ها به دامنه دیگر یا غیرفعال‌سازی/حذف منطقی همه لینک‌ها طبق فرآیند مشخص. |
| BR-DOM-08 | HTTPS و گواهی با ابزار موجود (IIS/Windows Certificate Store) مدیریت می‌شود؛ TARA فقط Thumbprint/Expiry/Health را نگه می‌دارد و Private Key را ذخیره نمی‌کند. |
| BR-DOM-09 | تعداد لینک‌های هر دامنه در API و پنل نمایش داده می‌شود (شامل تفکیک فعال/غیرفعال/منقضی). |
| BR-DOM-10 | دامنه پیش‌فرض جدید باید بدون لینک باشد یا Migration صریح لینک‌ها انجام شود؛ تغییر Default باعث تغییر URL لینک‌های موجود نمی‌شود. |

## ۳. چرخه عمر لینک

| شناسه | قاعده |
| --- | --- |
| BR-LINK-01 | ایجاد لینک نیازمند دامنه تأییدشده و فعال در همان Environment/Tenant است. |
| BR-LINK-02 | لینک با شناسه یکتا `Guid`، `EnvironmentId`، `TenantId`، `DomainId`، Slug و حداقل یک مقصد معتبر ساخته می‌شود. |
| BR-LINK-03 | تغییر مقصد/عنوان/توضیح/سیاست‌ها با Optimistic Concurrency (`RowVersion` + `If-Match`) انجام می‌شود؛ تعارض `412`، نبود هدر `428`. |
| BR-LINK-04 | فعال/غیرفعال‌سازی، حذف منطقی و بازیابی، عملیات گروهی و Duplicate همگی رویداد Audit/Activity و Outbox (در فاز مربوط) دارند. |
| BR-LINK-05 | حذف منطقی لینک باعث توقف فوری سرویس پس از انتشار Snapshot می‌شود؛ بازیابی فقط توسط Permission `links.restore` و فقط تا Retention مجاز است. |
| BR-LINK-06 | `ValidFromUtc`/`ValidUntilUtc` (UTC) اختیاری‌اند؛ در بازه نامعتبر یا `Until <= From` رد می‌شود؛ Outside بازه = پاسخ منقضی/غیرفعال. |
| BR-LINK-07 | لینک «دائمی» یعنی بدون `ValidUntilUtc`؛ لینک «موقت» دارای `ValidUntilUtc` است. حذف تاریخ انقضا فقط با Permission مناسب. |
| BR-LINK-08 | Duplicate لینک یک Slug جدید (خودکار یا Custom) و کپی سیاست‌ها/مقصد می‌سازد؛ Slug قبلی تغییر نمی‌کند. |
| BR-LINK-09 | عنوان/توضیحات Input کاربر هستند و در HTML باید Encode شوند؛ طول و کاراکترهای کنترلی محدود می‌شوند. |
| BR-LINK-10 | فیلترها حداقل: وضعیت، دامنه، دسته، تگ، Tenant، بازه تاریخ ایجاد/انقضا، جست‌وجو در عنوان/Slug/مقصد (با پارامترسازی). مرتب‌سازی پایدار و Pagination سمت سرور (حداکثر ۱۰۰ در هر صفحه؛ پیش‌فرض ۲۰/۵۰). |

## ۴. URL مقصد و Query String

| شناسه | قاعده |
| --- | --- |
| BR-URL-01 | فقط URI مطلق `http` و `https` پذیرفته می‌شود؛ `javascript:`, `data:`, `file:`, `vbscript:`, `ftp:` و Schemeهای ناشناخته رد می‌شوند. |
| BR-URL-02 | `userinfo` (`user:pass@host`)، Fragment در صورت نیاز، کاراکترهای کنترلی، CR/LF، Null و طول بیش از حد (پیش‌فرض ۲۰۴۸/۴۰۹۶) رد می‌شوند. |
| BR-URL-03 | Host باید معتبر باشد؛ IP خصوصی/Loopback/Link-Local/Metadata (`169.254.169.254`, `::1`, `127.0.0.0/8`, `10/8`, `172.16/12`, `192.168/16`, `fc00::/7`, `fe80::/10`) به‌صورت پیش‌فرض برای لینک‌های عمومی ممنوع است؛ فقط با Policy داخلی Tenant و Allowlist دامنه/CIDR مجاز می‌شود. |
| BR-URL-04 | در ایجاد/ویرایش، Host و مسیر از نظر Redirect Loop بررسی می‌شود: مقصد نباید همان Short URL یا دامنه کوتاه با Slug معادل باشد. |
| BR-URL-05 | Query String ورودی به‌صورت پیش‌فرض **منتقل نمی‌شود**. حالت‌ها: `None` (پیش‌فرض)، `AllowList` (فقط پارامترهای مجاز)، `All` (نیازمند Policy صریح و تأیید)، به‌همراه Fixed Params و UTM. |
| BR-URL-06 | Query موجود در Destination حفظ می‌شود؛ پارامترهای Fixed و UTM طبق Priority روی آن اعمال می‌شوند؛ ورودی کاربر هرگز پارامتر Fixed را بازنویسی نمی‌کند. |
| BR-URL-07 | Priority تداخل: `Fixed > UTM (اگر UTM Override=true) > AllowList ورودی > پارامترهای اصلی Destination`؛ در حالت مساوی پارامتر Fixed برنده است. |
| BR-URL-08 | نام/مقدار پارامترها با URL Encoding صحیح تولید می‌شوند؛ Header Injection/CRLF و Response Splitting در `Location` ممنوع و با Sanitizer بررسی می‌شود. |
| BR-URL-09 | UTM Parameters (`utm_source`, `utm_medium`, `utm_campaign`, `utm_term`, `utm_content`) از تنظیمات لینک/کمپین تولید یا Tag می‌شوند؛ مقادیر Sensitive در Log/Analytics ذخیره نمی‌شوند. |
| BR-URL-10 | لینک داخلی سازمانی می‌تواند با Policy Tenant به دامنه‌ها/شبکه‌های خصوصی مجاز محدود شود؛ این مجوز در Audit ثبت می‌شود. |

## ۵. رفتار Resolver و کدهای پاسخ

| وضعیت | HTTP | توضیح |
| --- | --- | --- |
| لینک یافت نشد / Slug نامعتبر | `404 Not Found` | صفحه برند FA/EN؛ بدون افشای وجود/عدم وجود Tenant |
| لینک غیرفعال | `410 Gone` پیش‌فرض (قابل تنظیم به 404 طبق Policy) | پاسخ برند |
| لینک منقضی | `410 Gone` پیش‌فرض (یا 404 طبق Policy) | پاسخ برند |
| خارج از بازه زمانی | `410` (یا `403` طبق Policy صریح) | پیش‌فرض 410 |
| Method غیر از GET/HEAD | `405 Method Not Allowed` + `Allow: GET, HEAD` | بدون پردازش |
| Rate Limit | `429 Too Many Requests` + `Retry-After` | پاسخ کوتاه برند |
| زیرساخت حیاتی در دسترس نیست (Snapshot معتبر نیست، Redis لینک حساس از دسترس خارج) | `503 Service Unavailable` | Fail Closed |
| درخواست نامعتبر (مثلاً Header/Path مشکل‌دار) | `400 Bad Request` | بدون جزئیات داخلی |
| ناسالم بودن همه مقصدها (L3 بدون Fallback) | `503 Service Unavailable` | Fail Closed |
| لینک موفق | `302 Found` پیش‌فرض؛ `301/303/307/308` طبق Policy | `Location` امن |

قواعد تکمیلی:

- **BR-RES-01:** پیش‌فرض `302` است تا تغییر مقصد ممکن بماند؛ `301`/`308` فقط برای لینک‌های Static/Permanent با تأیید صریح و بدون محدودیت زمانی/مصرف/رمز و بدون امکان تغییر مقصد (یا با سیاست مستند Cache) استفاده می‌شود.
- **BR-RES-02:** `303 See Other` برای POST صفحه تأیید لینک‌های حساس (L2) و انتقال به GET مقصد استفاده می‌شود.
- **BR-RES-03:** `HEAD` برای لینک عادی همان Status/Headers را بدون Body برمی‌گرداند؛ برای لینک یک‌بارمصرف/محدود **مصرف نمی‌کند** و در L2 فقط Metadata/Cookie/Challenge برمی‌گرداند. Bot/Preview نباید مصرف را Trigger کند.
- **BR-RES-04:** برای لینک‌های حساس/قابل ویرایش/زمان‌دار/محدود: `Cache-Control: no-store` (یا `private, no-cache` حداقل)؛ فقط لینک Static 301/308 می‌تواند Cache شود.
- **BR-RES-05:** پاسخ‌های خطا برند TARA با زبان FA/EN (بر اساس `Accept-Language` یا تنظیم دامنه) هستند و هیچ Stack Trace/نام جدول/شناسه داخلی/نسخه دقیق را افشا نمی‌کنند.
- **BR-RES-06:** Host از `Host` Header (یا Forwarded Headers معتبر طبق Trusted Proxy موجود) استخراج می‌شود؛ Host ناشناخته = عبور به Pipeline YARP (نه Redirect).
- **BR-RES-07:** Query String حساس یا Token در Log/Event ذخیره نمی‌شود؛ Redirect با Header Injection غیرممکن است.

## ۶. کنترل‌های دسترسی (L2) و مصرف

| شناسه | قاعده |
| --- | --- |
| BR-ACC-01 | رمز لینک هرگز Plain Text ذخیره یا لاگ/Snapshot/Export نمی‌شود؛ Hash با PBKDF2-SHA256 (یا Argon2 در صورت تأیید بسته) با Salt یکتا و Iteration مصوب. |
| BR-ACC-02 | دریافت لینک رمزدار بدون رمز معتبر Redirect نمی‌شود؛ صفحه تأیید برند با Rate Limit و بدون افشای مقصد. |
| BR-ACC-03 | Single-Use و Limited-Use مصرف را **اتمیک** و در همه Nodeها با Redis Lua/Fail-Closed تضمین می‌کنند؛ افزایش غیرهمزمان آمار جایگزین آن نیست. |
| BR-ACC-04 | HEAD، Bot Preview و Prefetch مصرف‌کننده نیستند؛ مصرف فقط با تأیید کاربر (POST/Interstitial) انجام می‌شود. |
| BR-ACC-05 | مصرف در SQL برای Audit/Reconciliation ثبت می‌شود؛ اختلاف Redis/SQL با Job آشتی‌سازی و Alert بررسی می‌شود. |
| BR-ACC-06 | IP Allow/Deny با CIDR معتبر و IPv4/IPv6؛ کشور فقط با منبع GeoIP معتبر و به‌صورت تقریبی؛ Device/Browser از User-Agent تقریبی. |
| BR-ACC-07 | لینک‌های امنیتی در Cache عادی قرار نمی‌گیرند و در نبود Redis/Policy معتبر Fail-Closed (503) هستند. |
| BR-ACC-08 | محدوده زمانی و روزهای هفته بر اساس UTC یا Timezone Policy صریح ارزیابی می‌شود و در UI شفاف است. |

## ۷. Analytics و Retention

| شناسه | قاعده |
| --- | --- |
| BR-ANA-01 | پردازش Analytics غیرهمزمان است؛ هیچ رویدادی Redirect را بلاک نمی‌کند؛ Buffer محدود با سیاست Drop مشخص و متریک `events_dropped_total`. |
| BR-ANA-02 | قطع RabbitMQ/Control Plane باعث توقف Redirect عادی نمی‌شود؛ رویدادهای از دست رفته در متریک گزارش می‌شوند. |
| BR-ANA-03 | IP کامل ذخیره نمی‌شود؛ Visitor تقریبی با HMAC روزانه و Salt چرخشی؛ بدون Fingerprint غیرضروری. |
| BR-ANA-04 | Query String، Token، Credential و PII در رویداد/Log ذخیره نمی‌شوند؛ UTM فقط در حد پارامترهای مجاز و غیرحساس. |
| BR-ANA-05 | هر رویداد `EventId` یکتا دارد؛ پردازش Duplicate با Dedup Idempotent حذف می‌شود. |
| BR-ANA-06 | Retention پیش‌فرض: Raw Events = 30 روز، روزانه = 13 ماه، ساعتی = 90 روز (قابل تنظیم per Tenant/Environment)؛ Job پاک‌سازی زمان‌بندی‌شده. |
| BR-ANA-07 | GeoIP/Device/Bot «تقریبی» برچسب می‌خورند و مبنای قطعی تصمیم امنیتی نیستند. |
| BR-ANA-08 | کلیک به‌تنهایی Conversion نیست؛ Conversion فقط از Conversion Event معتبر (L3/L4) محاسبه می‌شود. |

## ۸. Bulk، Import و Export (L2)

- حداکثر حجم فایل/تعداد ردیف Import (پیش‌فرض ۵۰٬۰۰۰ ردیف و ۱۰MB) قابل تنظیم؛ عبور از حد = 400/413.
- Duplicate Policy: `Skip`، `Overwrite` (فقط با مجوز)، `Error` (پیش‌فرض) — با گزارش ردیف/دلیل.
- Import در Background Job با Preview/Validation/Progress و گزارش خطا اجرا می‌شود.
- CSV/Excel Export: هر سلول متنی که با `=`, `+`, `-`, `@`, Tab یا CR شروع شود، با پیشوند امن (`'`) خنثی و با UTF-8 BOM/Content-Type مناسب تولید می‌شود (جلوگیری از Spreadsheet Formula Injection).
- Customer/Tenant Isolation در Export و Import اجباری است؛ هیچ ردیفی از Tenant دیگر خوانده یا نوشته نمی‌شود.
- فایل‌های موقت پس از Retention کوتاه پاک می‌شوند و در Log محتوای فایل ثبت نمی‌شود.

## ۹. Routing، Experiments و Health (L3)

- Ruleها Declarative و بدون اجرای کد هستند؛ Evaluation Order بر اساس Priority صعودی عددی و سپس Id پایدار (Tie-break قطعی).
- AND/OR/NOT و Group با Semantics مشخص؛ شرط نامعتبر کل Rule را نامعتبر می‌کند و Publish Validation خطا می‌دهد.
- Header/Query کاربر به‌تنهایی ملاک اعطای دسترسی امنیتی نیست؛ فقط برای انتخاب مقصد طبق Policy استفاده می‌شود.
- توزیع وزنی با مجموع وزن > 0؛ وزن‌ها در Snapshot نرمال می‌شوند؛ Weighted Random با RNG مناسب؛ Stable Assignment با Hash کلید (Visitor + ExperimentId + Salt).
- Health Check فقط برای مقصدهای دارای Policy فعال و پس از تأیید Admin مجاز است؛ مقصد خارجی به‌صورت پیش‌فرض Probe نمی‌شود.
- Passive Health از موفقیت Redirect نتیجه نمی‌گیرد که Backend سالم است؛ فقط Active Probe/Telemetry مستقل معتبر است.
- اگر همه مقصدها ناسالم باشند: اگر Fallback تعریف شده و سالم باشد استفاده؛ در غیر این صورت 503 Fail-Closed.
- مقصد ناسالم با Recovery Threshold و Cooldown بازمی‌گردد؛ تغییر وضعیت در History/Audit ثبت می‌شود.

## ۱۰. Tenant و Quota (L1 پایه / L4 کامل)

- هر درخواست Management API باید Environment و Tenant Scope معتبر داشته باشد؛ `Admin` همه Tenantها، سایر نقش‌ها فقط Tenant Claim خودشان.
- Quotaها (L4): سقف تعداد لینک، نرخ ساخت لینک در دقیقه، سقف درخواست API، سقف حجم Analytics؛ شمارش اتمیک و پاسخ 429/409 با پیام مناسب؛ عدم نقض در همزمانی.
- وضعیت سرویس Link برای Tenant (`ServiceEnabled`) در صورت غیرفعال بودن، API و Redirect آن Tenant را با 403/503 سیاست‌شده پاسخ می‌دهد.
- Default Domain و Default Expiration هر Tenant در سیاست Tenant قابل تنظیم و بر فرم/API اعمال می‌شود (در صورت نبود مقدار، Default Environment).

## ۱۱. Feature Flag و انتشار

- `Tara:Link:Enabled=false` در Production به‌معنای عدم سرویس‌دهی Management API/UI ماژول است؛ `Tara:Link:ResolverEnabled=false` یعنی Proxy هیچ Host را به‌عنوان LinkDomain تفسیر نمی‌کند.
- تغییر تنظیمات Link فقط از طریق Publish (Snapshots) به Data Plane می‌رسد؛ تغییر مستقیم فایل LKG روی Node در Production ممنوع است.
- Rollback با فعال‌سازی نسخه قبلی Configuration و بازنویسی `links.json` انجام می‌شود و Audit می‌شود.
- هر تغییر وضعیت لینک مخرب باید حداکثر تا زمان انتشار Snapshot (SLO قابل تنظیم ≤ 5 ثانیه در حالت Poll/FileWatcher؛ سقف حداکثر Cache/Snapshot قدیمی مستند شود) در همه Nodeها اعمال شود.

## ۱۲. جدول تصمیم‌های پیش‌فرض قابل تنظیم

| تنظیم | پیش‌فرض | دامنه |
| --- | --- | --- |
| SlugLength / Min / Max | 8 / 8 / 16 | Environment/Tenant |
| DefaultRedirectStatus | 302 | Environment/Tenant |
| ExpiredStatusCode | 410 (قابل تغییر به 404) | Environment/Tenant |
| IncomingQueryMode | None | Link |
| UnknownHostBehavior | PassThrough به YARP (نه Redirect) | Environment |
| Analytics Raw RetentionDays | 30 | Environment/Tenant |
| NegativeCacheSeconds | 10 | Environment |
| RateLimit Redirect | 600/min/IP/Domain (پیشنهادی) | Domain/Environment |

## L3 Business Rules Addendum (2026-12-28)

- **BR-L3-01 Destination invariants:** every link has 1–20 destinations; at least one enabled destination and at least one destination must remain; exactly one primary/default maintained; priority 0..1,000,000; weight 1..1,000,000; UTC validity window with End > Start; destination cannot redirect to its own short link; deleting last or referenced destination is rejected; remaining best destination inherits primary/default.
- **BR-L3-02 Routing policy:** supported algorithms only (FirstMatch/Priority/RoundRobin/WeightedRandom/WeightedRoundRobin/ConsistentHash/StableVisitor/Percentage/TimeBased/HealthAware/Manual); Manual requires an existing destination of the link; policy changes require If-Match and are audited.
- **BR-L3-03 Declarative rules:** rules are validated AST whitelist with max depth/conditions; no regex/dynamic code/unknown fields/operators/disallowed headers; order priority then id; first enabled in-schedule rule whose conditions match and whose target is eligible wins; rules precede experiments.
- **BR-L3-04 Eligibility/failover:** disabled/not-started/expired/invalid/health-excluded destinations are never selected; fallback destinations are used only when no primary candidate exists; no eligible destination is fail-closed 503 branded error; health unknown/stale is excluded when health-aware.
- **BR-L3-05 Health policy:** statuses Unknown/Healthy/Degraded/Unhealthy/Disabled; Degraded allowed only when RequireHealthy=false; stale after max(interval*3,30)s => Unknown; consecutive failure/recovery thresholds and cooldown govern transitions; probes are SSRF-safe, bounded and require explicit private host allowlist; health overrides are manual and audited.
- **BR-L3-06 Experiments:** Draft/Running/Paused/Stopped/Completed/RolledBack; at most one Running per link; ≥2 variants (2..10) with exactly one control, weights 1..1,000,000; start/resume blocked when schedule ended or another Running exists; winner selectable only after pause/stop; rollback clears winner; only Running or Completed-with-winner compiled into snapshot; rules take precedence when matched.
- **BR-L3-07 Conversions/analytics:** conversion needs event name + visitor key; assignment deterministic by VisitorKey hash; explicit variant must match assignment; idempotency key unique per environment (replay returns existing, reuse for another experiment/link 409); conversions blocked for Draft/RolledBack; analytics must not claim conversions when none recorded — display Not Available; no automatic winner/statistical claims.
- **BR-L3-08 Traces/audit/privacy:** routing metadata in click events/traces contains IDs, reason, policy version, outcome, ms, correlation only; no query values, headers, user agent or secrets; simulator writes nothing; all configuration mutations audited to RoutingHistory + outbox; ETag/If-Match concurrency enforced.
- **BR-L3-09 Feature flags/permissions:** L3 capability flags default off; all endpoints gate on flags plus `links.routing.view/manage/publish` / `links.analytics.view`; environment/tenant scoping enforced in services.

## L4 Addendum (2026-12-28) - Enterprise Business Rules

| Rule | Statement |
| --- | --- |
| BR-L4-001 | Enterprise policies are defined per environment default and optional per-tenant override; effective limits are stricter (min), allowed domains/redirect codes/features intersect, blocked domains union, service enabled only when environment and tenant (if set) are enabled. |
| BR-L4-002 | Policy/quota violations return 409/429 with ProblemDetails and `Retry-After` where rate-limited; quota checks serialize within one process and are not claimed globally consistent across replicas. |
| BR-L4-003 | API consumer raw key is returned only once at creation/rotation; only SHA-256 hash is stored; rotation invalidates the previous key immediately; revocation is irreversible. |
| BR-L4-004 | Webhook signing secret is returned once, stored encrypted; deliveries are at-least-once, signed `sha256=HMAC_SHA256(secret, timestamp.eventId.payload)`, retried with bounded attempts/backoff/circuit breaker, dead-lettered, and manually replayable with audit. |
| BR-L4-005 | Private-network webhook delivery requires global `AllowPrivateNetworks=true`, subscription `allowPrivateNetwork=true` and exact `AllowedPrivateHosts`; metadata/loopback/private are blocked otherwise. |
| BR-L4-006 | Notifications use recipient references only; test-double deliveries are `Simulated` (`rasa-testdouble`); `Sent` is reserved for real adapter success. |
| BR-L4-007 | Goal conversions require link or campaign, store SHA-256 visitor hash only, dedupe by external conversion id/idempotency key, use last/first-click attribution in configured window, flag late conversions and limit per-visitor hourly rate. |
| BR-L4-008 | Conversion rate/analytics show `Not Available`/null when valid conversions or redirect denominator are unavailable; no fabricated metrics. |
| BR-L4-009 | Scheduled report creation/update/run/download requires `links.analytics.export`; view/list requires `links.analytics.view`; recipients 1-20 references; download enforces export permission. |
| BR-L4-010 | Lifecycle automation disables expired links, emits expiring events at most once per link/hour, optionally archives after configured days, detects policy violations and optionally quarantines; it never auto-purges/deletes links and does not auto-change campaign status. |
| BR-L4-011 | All L4 capabilities are default-off behind feature flags; disabling flags stops API/workers without altering legacy redirects. |

## RC Hardening Addendum (2026-12-28)

- Hard quotas (active links, custom domains, webhooks, monthly QR/exports, API consumer per-minute, links/minute, conversion anti-abuse) are evaluated/mutated inside SQL Server transactional application locks in relational deployments; conflict returns 409/429; process-local fallback not valid for multi-process production.
- Multi-node workers claim jobs atomically with leases; expired leases are reclaimable; stale worker results are rejected; external webhook/notification delivery remains at-least-once and receivers must deduplicate.
- Lifecycle automation is environment-scoped; tenant-scoped callers are forbidden; inactive links and dashboard/usage/analytics aggregates respect tenant access.
- Webhook secret key rotation supports key-id ring + previous keys; existing stored ciphertext remains decryptable across restart/key change when ring configured; rotate immediately for subscriptions.
- Global API `RequestsPerMinute` remains per-node rate limit; per-consumer policy quota is DB-serialized. Redis distributed limiter is not implemented/approved.
- RASA HTTP adapter rejects metadata/private networks unless explicitly configured/allowlisted; default remains Simulated test double. Real integrations/RASA/RabbitMQ/Redis/TLS remain Pending operational validation.