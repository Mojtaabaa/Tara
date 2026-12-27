# ADR-LINK-04: سیاست Slug، URL مقصد و Query String

## Status
Proposed

## Context
Slug باید در برابر Collision، Enumeration و ابهام مسیر مقاوم باشد. URL کوتاه باید از Redirect Loop، Header Injection، Scheme خطرناک و SSRF در ارزیابی/Health جلوگیری کند. Query String ورودی به‌صورت پیش‌فرض نباید منتقل شود مگر با سیاست صریح.

## Decision
- **Slug:** مولد CSPRNG با Alphabet امن ۳۲ کاراکتری، طول پیش‌فرض ۸ (قابل تنظیم ۸..۱۶)؛ تطبیق Case-Insensitive با ذخیره نرمال‌شده Lowercase؛ Custom Slug با Regex محدود ASCII lowercase/`-`/`_` (۳..۶۴)؛ فهرست Reserved به‌همراه پیشوندهای رزرو؛ یکتایی در سطح `(DomainId, Slug)` با Unique Constraint؛ Retry برای Collision Generated و 409 برای Custom؛ Tombstone حذف‌شده تا Purge صریح قابل استفاده مجدد نیست؛ ممنوعیت شناسه ترتیبی.
- **URL:** فقط `http`/`https`؛ بدون UserInfo؛ بدون کاراکتر کنترلی/CR/LF/NULL؛ طول محدود؛ Host IDN/Punycode نرمال؛ IPهای خصوصی/Loopback/Link-Local/Metadata به‌صورت پیش‌فرض ممنوع و فقط با Policy صریح Tenant (برای لینک سازمانی) مجاز؛ بررسی Loop self در Create/Update.
- **Query Policy:** حالت‌ها `None` (پیش‌فرض)، `AllowList`، `All` (فقط با Policy صریح)؛ به‌همراه `FixedParams` و `Utm` (با Override). Priority: `Fixed > UTM(override) > Allowed Incoming > Destination Query`. ورودی کاربر هرگز Fixed را بازنویسی نمی‌کند. ساخت `Location` با Encoding استاندارد و رد کاراکترهای کنترلی.
- منطق خالص در `TARA.Common/Links` مشترک بین Control Plane و Data Plane است تا رفتار Create با Resolve یکسان باشد.

## Consequences
- فضای Slug با ۳۲^۸ ≈ ۱.۱ تریلیون ترکیب برای طول ۸ کافی است.
- Case-Insensitive بودن از تفاوت رفتار SQL/مرورگر جلوگیری می‌کند اما Keyspace حروف بزرگ را حذف می‌کند.
- لینک‌های داخلی نیازمند تنظیم صریح Allowlist و Audit هستند.
- سیاست Query باید در UI به‌صورت ساده/پیشرفته قابل درک باشد و در Snapshot کامپایل شود.

## References
`BUSINESS_RULES.md` بخش ۱ و ۴، `SECURITY_THREAT_MODEL.md` T-06/T-08/T-21/T-22
