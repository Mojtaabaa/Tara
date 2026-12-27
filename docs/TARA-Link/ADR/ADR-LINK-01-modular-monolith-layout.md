# ADR-LINK-01: یکپارچگی ماژولار در Solution موجود (بدون میکروسرویس مستقل)

## Status
Proposed — تأیید در Gate L0

## Context
سند کارفرما کامپوننت‌های منطقی متعددی را پیشنهاد داده اما تأکید کرده نام‌ها الزام به ساخت Project جداگانه نیستند. TARA یک Modular Monolith در Control Plane و یک Data Plane مستقل دارد و از قبل Authentication، RBAC، Tenant، Audit، Snapshot/LKG، Outbox، Telemetry و Console را فراهم می‌کند. ساخت میکروسرویس یا پروژه‌های متعدد برای TARA Link باعث تکرار زیرساخت، افزایش پیچیدگی Deployment و شکستن یکپارچگی Tenant/Audit می‌شود.

## Decision
- تمام ماژول‌های سمت Control Plane به‌صورت Folder/Module در پروژه‌های موجود اضافه می‌شوند:
  - `TARA.Domain/Links`, `TARA.Application/Links`, `TARA.Persistence/Links`, `TARA.Management.API/Links` و Controllerها.
  - قراردادها در `TARA.Contracts/Links` و قواعد خالص مشترک در `TARA.Common/Links`.
- در Data Plane فقط **یک کتابخانه Class Library جدید** به نام `TARA.LinkResolver` اضافه می‌شود و به `TARA.Proxy.Host` ارجاع داده می‌شود؛ این پروژه Process/Service جدید نیست.
- کامپوننت‌های منطقی `TARA.LinkDomains`, `TARA.LinkSecurity`, `TARA.LinkQRCode`, `TARA.LinkRouting`, `TARA.LinkAnalytics`, `TARA.LinkIntegrations`, `TARA.LinkBackgroundJobs` به‌صورت Module/Namespace داخل پروژه‌های بالا پیاده‌سازی می‌شوند.
- تست‌ها در پروژه‌های تست موجود (`TARA.UnitTests`, `TARA.Proxy.IntegrationTests`) و در صورت نیاز ابزار E2E/Load در `scripts/` یا پروژه مجزا در L2 اضافه می‌شوند.

## Consequences
- حفظ یکپارچگی Deployment، Auth، Audit و Snapshot.
- Data Plane بدون ارجاع به EF Core/Control Plane باقی می‌ماند.
- مرزبندی Moduleها باید در Code Review و Namespaceها رعایت شود؛ در صورت رشد زیاد در آینده می‌توان بدون تغییر API آن‌ها را جدا کرد.
- یک پروژه جدید به Solution اضافه می‌شود (`TARA.LinkResolver`) و باید Lock File/CI آن به‌روز شود.

## References
SAD TARA Link، `TARA.slnx`، `AGENTS.md`، `docs/Markdown/07_Agentic_Coding.md`
