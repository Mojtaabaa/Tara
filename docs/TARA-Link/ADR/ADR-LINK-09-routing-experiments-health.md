# ADR-LINK-09: Rule Engine Declarative، الگوریتم‌های انتخاب، A/B و Health

## Status
Accepted (implemented at L3 Development scope; see ADR-LINK-14-l3-routing-implementation.md)

## Context
L3 نیازمند چند مقصد، قوانین شرطی AND/OR/NOT، توزیع وزن، A/B و Failover است. Rule Engine نباید کد دلخواه اجرا کند و Header/Query کاربر نباید مبنای اعطای دسترسی امنیتی باشد. TARA از قبل الگوریتم‌های Balancing (Weighted Round Robin، Consistent Hash، Ip Hash، Weighted Least Requests، Adaptive) و Health (Probe، Circuit، Outlier) دارد اما آن‌ها برای Forward به Backend هستند، نه Redirect و مقصد خارجی.

## Decision
- قوانین به‌صورت AST داده‌ای (JSON Schema-Validated) با AND/OR/NOT/Group، فیلدها/عملگرهای Whitelist و اولویت قطعی (`Priority` صعودی سپس `Id`) ذخیره و در Publish به Snapshot کامپایل می‌شوند؛ در Data Plane Evaluator محدود و بدون Dynamic Code اجرا می‌شود.
- الگوریتم‌ها در `TARA.LinkResolver` مستقل پیاده‌سازی می‌شوند (Priority، Weighted Random، Weighted Round Robin، Stable/Consistent Hash، Percentage Split، Time-based، Manual)؛ ایده‌های `TARA.Balancing` الگو هستند اما Policyهای YARP برای Redirect استفاده نمی‌شوند.
- Stable Assignment و Experiment Assignment از Hash(VisitorKey + Experiment/Link + Salt) استفاده می‌کنند؛ Weighted Random با RNG مناسب آماری تست می‌شود.
- Health مقصد: از الگو/کامپوننت‌های Probe/Hysteresis/Circuit موجود الهام گرفته و برای LinkDestination توسعه داده می‌شود (نه موتور موازی کامل). Probe Worker در L3 با تصمیم معماری (Node Agent یا Control Plane) تعیین می‌شود؛ نتیجه در Snapshot/Health Status به Data Plane می‌رسد. Passive Health از موفقیت Redirect نتیجه نمی‌گیرد.
- Active Health Check برای مقصد خارجی پیش‌فرض غیرفعال و فقط با Policy/تأیید Admin فعال است؛ کنترل SSRF/DNS Rebinding در زمان اتصال، محدودیت Redirect/Timeout/Response Size اجباری است.
- اگر همه مقصدها ناسالم باشند: Fallback سالم در صورت وجود، وگرنه `503` Fail-Closed.
- Conversion فقط از Conversion Event معتبر با Auth/Scope محاسبه می‌شود؛ کلیک به‌عنوان Conversion گزارش نمی‌شود.

## Consequences
- Rule Engine قابل Audit، تست و Deterministic است.
- نیازمند تست‌های آماری، SSRF و Failover؛ پیچیدگی Snapshot L3 افزایش می‌یابد و Validation باید قوی باشد.
- تصمیم Probe Worker و Policy مقصد خارجی در ابتدای L3 ثبت می‌شود.

## References
`TARA.Balancing/*`, `TARA.Health/*`, `GAP-18`, `GAP-19`, `BUSINESS_RULES.md` بخش ۹
