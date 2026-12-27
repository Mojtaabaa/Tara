# ADR-LINK-03: Resolver در Data Plane، مالکیت Host/Slug و معناشناسی Redirect

## Status
Proposed

## Context
لینک کوتاه باید در سریع‌ترین مسیر و بدون وابستگی به Control Plane/SQL پاسخ دهد. TARA Proxy با YARP و Pipeline مشخص کار می‌کند و قابلیت‌های موجود آن (ReverseProxy، Gateway، Health، Balancing) نباید دچار تغییر غیرضروری شوند. Redirect با Reverse Proxy متفاوت است و نباید درخواست به مقصد Proxy شود.

## Decision
- `LinkResolverMiddleware` در `TARA.Proxy.Host` قبل از `MapReverseProxy` ثبت می‌شود (پس از RequestLimits/Correlation/Guards و پیش از YARP).
- Resolver فقط برای Hostهایی فعال می‌شود که در `links.json` به‌عنوان LinkDomain ثبت شده‌اند؛ برای Host ناشناخته درخواست بدون تغییر به Pipeline موجود YARP می‌رود.
- برای Host ثبت‌شده: فقط `GET`/`HEAD`؛ Path باید تک‌Segment و غیررزرو باشد؛ Prefixهای `/health`, `/metrics`, `/ops`, `/api`, `/__tara`, `/_debug`, `/.well-known`, `/favicon.ico`, `/robots.txt` هرگز Slug نیستند.
- تعارض Host بین LinkDomain و YARP Route در Publish Validation رد می‌شود.
- پاسخ موفق به‌صورت Redirect با `Location` امن است (نه Proxy):
  - پیش‌فرض `302 Found` با `Cache-Control: no-store`.
  - `301/308` فقط برای لینک Static/Permanent با تأیید صریح، بدون کنترل زمانی/مصرف/رمز و غیرقابل ویرایش.
  - `303 See Other` برای POST تأیید لینک‌های حساس (L2).
- کدهای خطا: 404 ناموجود، 410 غیرفعال/منقضی (قابل تنظیم 404)، 405 Method، 429 Rate Limit، 503 زیرساخت/Snapshot نامعتبر. صفحات خطا برند FA/EN و بدون افشای داخلی با CSP سخت‌گیرانه.
- Resolver هیچ اتصال خروجی به مقصد ایجاد نمی‌کند.

## Consequences
- مسیرهای موجود TARA بدون تغییر باقی می‌مانند و تست Regression الزامی است.
- به‌دلیل Host اختصاصی، دامنه‌های کوتاه باید در IIS/VIP به Proxy.Host متصل شوند.
- `HEAD` مصرف نمی‌کند؛ `Location` باید با Sanitizer/Encoding ساخته شود تا Header Injection/Response Splitting رخ ندهد.
- عملیات احراز هویت Gateway برای مسیرهای Link اجرا نمی‌شود (Redirect عمومی است)؛ Rate Limit مخصوص Resolver اعمال می‌شود.

## References
`TARA.Proxy.Host/Program.cs`, `GatewayEdgeMiddleware.cs`, `docs/Markdown/03_SAD.md`
