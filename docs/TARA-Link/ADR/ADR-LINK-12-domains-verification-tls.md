# ADR-LINK-12: مدیریت دامنه، تأیید مالکیت و TLS با زیرساخت موجود

## Status
Proposed

## Context
TARA فعلاً مدیریت دامنه عمومی/گواهی ندارد؛ فقط gواهی mTLS نود و Thumbprint را نگه می‌دارد. الزام L1 شامل دامنه اختصاصی، Subdomain، تأیید TXT یا مدیر، HTTPS و نمایش سلامت/گواهی است، اما معماری موجود TLS را در IIS/VIP و Windows Service مدیریت می‌کند. ساخت ACME/Certificate Authority داخل TARA خارج از دامنه و پرریسک است.

## Decision
- دامنه‌ها در `links.LinkDomains` با Host نرمال‌شده و یکتا در Environment ذخیره می‌شوند؛ تخصیص Tenant، Default Environment/Tenant، Enabled، VerificationStatus، DnsStatus، HealthStatus و متادیتای Certificate (Thumbprint، ExpiresUtc) نگهداری می‌شود.
- تأیید مالکیت:
  - `DnsTxt`: تولید Challenge در `_tara-link.{host}` و بررسی محدود DNS با Timeout/اندازه کنترل‌شده؛ ثبت Verification History.
  - `AdminApproval`: برای دامنه‌های داخلی سازمانی با Permission `links.domains.verify` و Evidence/Actor در Audit.
- صدور/تمدید/نصب گواهی TLS با ابزارها و رویه‌های موجود عملیات (IIS/Windows Certificate Store) انجام می‌شود؛ TARA فقط وضعیت/انقضا را نمایش و هشدار می‌دهد و Private Key را ذخیره نمی‌کند.
- دامنه در وضعیت Pending/Disabled سرویس Redirect نمی‌دهد (پاسخ 404/503 سیاست‌شده).
- حذف دامنه دارای لینک غیرحذف‌شده ممنوع (`409`) مگر با انتقال/غیرفعال‌سازی/حذف منطقی طبق فرآیند.
- Binding دامنه‌های کوتاه در IIS/VIP و هدایت به Proxy.Host در Runbook/اسکریپت‌های Deployment مستند می‌شود؛ TLS validation هرگز در کد غیرفعال نمی‌شود.

## Consequences
- مسئولیت TLS بین TARA (کنترل/نمایش) و عملیات (اجرا/گواهی) شفاف می‌شود.
- تأیید TXT همان Host را Resolve می‌کند و نباید به SSRF/Resolver دلخواه تبدیل شود؛ فقط رکورد TXT دامنه ثبت‌شده بررسی می‌شود.
- نیازمند Runbook دامنه/گواهی و تست‌های Pending/Verified/Disabled/Delete Guard.

## References
`CURRENT_ARCHITECTURE_ASSESSMENT.md` #28، `GAP-04`، `BUSINESS_RULES.md` بخش ۲، `DEPLOYMENT_GUIDE.md`
