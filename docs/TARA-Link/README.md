# ماژول مدیریت لینک تارا (TARA Link)

> وضعیت این بسته مستندات: **Phase L1 — URL Shortener MVP (کد و تست‌های خودکار پیاده‌سازی شد؛ برخی اعتبارسنجی‌های عملیاتی Pending است)**  
> تاریخ: 2026-12-27  
> شاخه/کامیت مبنا: `main` / `c9b8354` (به‌همراه تغییرات L1 در working tree که هنوز Commit نشده‌اند)  
> وضعیت پیاده‌سازی: **L1 پیاده‌سازی و با تست خودکار تأیید شد؛ L2 تا L4 هنوز آغاز نشده‌اند.** جزئیات واقعی و موارد Pending در `PHASE_L1_REPORT.md` آمده است. مستندات طراحی L0 حفظ شده و بخش‌های پیاده‌سازی‌شده در گزارش‌ها و CHANGELOG به‌روز شده‌اند.

## هدف و جایگاه

«مدیریت هوشمند لینک‌ها» یک ماژول از سامانه TARA است؛ نه محصول یا میکروسرویس مستقل. این ماژول روی همان Solution، معماری Control Plane / Data Plane، YARP، ASP.NET Core 10، EF Core 10 + SQL Server 2022، Vue 3 + Vuetify 3 (قالب Materialize Admin) و زیرساخت‌های احراز هویت، Audit، Outbox، Snapshot/LKG و Telemetry موجود ساخته می‌شود.

دامنه محصول در چهار فاز:

| فاز | نام | خروجی اصلی |
| --- | --- | --- |
| L0 | شناخت و طراحی معماری | مستندات حاضر، Gap Analysis، ERD، API Contract، Threat Model، Backlog، WBS، Test Plan |
| L1 | URL Shortener MVP | دامنه‌ها، لینک کوتاه، Resolver در Data Plane، پنل و API مدیریت، گزارش پایه |
| L2 | Advanced Link Management | QR Code، لینک‌های کنترل‌شده، Analytics کامل، Bulk/Import/Export، Cache/Performance |
| L3 | Smart Link Routing | چند مقصد، قوانین مسیریابی، الگوریتم‌های انتخاب، A/B، Health/Failover |
| L4 | Enterprise Link Platform | سیاست‌ها و Quota چند‌مستأجری، Webhook و رویدادها، API Consumer، کمپین، Integration واقعی |

## فهرست مستندات

| فایل | محتوا |
| --- | --- |
| [PHASE_L0_REPORT.md](PHASE_L0_REPORT.md) | گزارش پایان فاز L0 با قالب استاندارد |
| [PHASE_L1_REPORT.md](PHASE_L1_REPORT.md) | گزارش واقعی پیاده‌سازی L1، تست‌ها و موارد Pending |
| [DEPENDENCY_SECURITY_ASSESSMENT.md](DEPENDENCY_SECURITY_ASSESSMENT.md) | ارزیابی Advisoryهای Pkcs و OpenTelemetry و پیشنهاد ارتقا |
| [CURRENT_ARCHITECTURE_ASSESSMENT.md](CURRENT_ARCHITECTURE_ASSESSMENT.md) | ارزیابی واقعی ۳۰ قابلیت موجود TARA با شواهد کد |
| [GAP_ANALYSIS.md](GAP_ANALYSIS.md) | شکاف‌ها و نوع توسعه لازم |
| [PRD.md](PRD.md) | نیازمندی محصول و دامنه فازها |
| [SRS.md](SRS.md) | نیازمندی‌های نرم‌افزاری با شناسه ثابت |
| [SAD.md](SAD.md) | معماری نرم‌افزار، دیاگرام کامپوننت و جریان داده |
| [BUSINESS_RULES.md](BUSINESS_RULES.md) | قواعد Slug، دامنه، Redirect، Query String، مصرف و Retention |
| [DATA_MODEL.md](DATA_MODEL.md) | ERD و مدل داده پیشنهادی |
| [API_CONTRACT.md](API_CONTRACT.md) | قرارداد REST، خطاها، نسخه‌بندی، Idempotency |
| [openapi.yaml](openapi.yaml) | OpenAPI پیشنهادی MVP (L1) |
| [SECURITY_THREAT_MODEL.md](SECURITY_THREAT_MODEL.md) | مدل تهدید و کنترل‌های امنیتی |
| [PERMISSION_MATRIX.md](PERMISSION_MATRIX.md) | Permissionها، نقش‌ها و نگاشت به RBAC موجود |
| [INTEGRATION_GUIDE.md](INTEGRATION_GUIDE.md) | قرارداد یکپارچه‌سازی RASA/JAM/LMS/TMS/RAAVI/CDN، رویدادها و Webhook |
| [TEST_PLAN.md](TEST_PLAN.md) | طرح آزمون و نتایج Baseline |
| [ACCEPTANCE_CRITERIA.md](ACCEPTANCE_CRITERIA.md) | معیارهای پذیرش L1 تا L4 و روش اثبات |
| [PRODUCT_BACKLOG.md](PRODUCT_BACKLOG.md) | Product Backlog با شناسه‌های ثابت |
| [WBS.md](WBS.md) | ساختار شکست کار و وابستگی‌ها |
| [ROADMAP.md](ROADMAP.md) | نقشه راه، Gateها و Feature Flag |
| [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md) | برنامه اجرایی، تصمیم‌های باز و ریسک‌ها |
| [DEPLOYMENT_GUIDE.md](DEPLOYMENT_GUIDE.md) | پیش‌نیاز استقرار، تنظیمات و Rollback |
| [OPERATIONS_RUNBOOK.md](OPERATIONS_RUNBOOK.md) | بهره‌برداری، متریک‌ها، Health و بازیابی |
| [TROUBLESHOOTING.md](TROUBLESHOOTING.md) | عیب‌یابی خطاهای رایج |
| [CHANGELOG.md](CHANGELOG.md) | تغییرات مستندات و کد ماژول |
| [ADR/](ADR/) | تصمیم‌های معماری `ADR-LINK-01` تا `ADR-LINK-12` |

## قواعد ثابت پروژه

- نسخه .NET 10، YARP 2.3.0، EF Core 10 + SQL Server 2022، Vue 3 + Vuetify 3 حفظ می‌شود.
- Data Plane در مسیر عادی Redirect به SQL Server، Control Plane، Redis، RabbitMQ یا LLM وابسته نمی‌شود؛ تنها استثنای پیشنهادی (نیازمند تأیید) استفاده Fail-Closed از Redis برای لینک‌های حساس و مصرف اتمیک است (`ADR-LINK-05`).
- Snapshot منتشرشده Immutable است؛ هر Node نسخه معتبر را اتمیک اعمال می‌کند و LKG را نگه می‌دارد.
- Feature Flag ماژول `Tara:Link:Enabled` در Production به‌صورت پیش‌فرض `false` است.
- هیچ Secret، رمز، Token یا Query String حساس در کد، Log، Snapshot، Export یا Fixture قرار نمی‌گیرد.
- تغییرات API موجود یا Schema موجود به‌صورت Breaking انجام نمی‌شود؛ همه چیز Additive و با Migration قابل Rollback برنامه‌ریزی شده است.
- هر آیتم Backlog فقط با شناسه ثابت، تست و گزارش نتیجه واقعی Completed محسوب می‌شود.

## وضعیت فاز L0

- تحلیل Repository انجام شد؛ لینک شواهد در `CURRENT_ARCHITECTURE_ASSESSMENT.md` آمده است.
- Baseline Build/Test در تاریخ 2026-12-27 اجرا و نتیجه واقعی در `TEST_PLAN.md` ثبت شد؛ یک تست از پیش ناموفق (اختلاف نسخه OpenAPI) وجود دارد و به L0 مربوط نیست.
- تصمیم‌های باز نیازمند تأیید در `IMPLEMENTATION_PLAN.md` بخش «تصمیم‌های باز» فهرست شده‌اند.
- **شروع پیاده‌سازی L1 منتظر تأیید مالک محصول است.**

## نگاشت به مستندات موجود TARA

- معماری پایه: `docs/Markdown/01_PRD.md` تا `07_Agentic_Coding.md` و `docs/ADR/`
- قرارداد API موجود: `docs/API/management-openapi.v1.json` و `docs/Contracts/openapi.yaml`
- مدل داده موجود: `docs/Markdown/04_Data_Model.md` و `src/ControlPlane/TARA.Persistence/TaraDbContext.cs`
- امنیت: `docs/Security/TARA-Threat-Model.md`
- قواعد کار Agent: `AGENTS.md` و `docs/Markdown/AGENTS.md`

## L4 Documents Index (2026-12-28)

- Phase report: [PHASE_L4_REPORT.md](PHASE_L4_REPORT.md); consolidated final report: [TARA_LINK_FINAL_DEVELOPMENT_REPORT.md](TARA_LINK_FINAL_DEVELOPMENT_REPORT.md).
- Plan/design: [L4_IMPLEMENTATION_PLAN.md](L4_IMPLEMENTATION_PLAN.md), [ENTERPRISE_INTEGRATION_DESIGN.md](ENTERPRISE_INTEGRATION_DESIGN.md), [ENTERPRISE_POLICY_DESIGN.md](ENTERPRISE_POLICY_DESIGN.md), [CAMPAIGN_MANAGEMENT_DESIGN.md](CAMPAIGN_MANAGEMENT_DESIGN.md), [CONVERSION_TRACKING_DESIGN.md](CONVERSION_TRACKING_DESIGN.md), [WEBHOOK_DESIGN.md](WEBHOOK_DESIGN.md), [SCHEDULED_REPORTING_DESIGN.md](SCHEDULED_REPORTING_DESIGN.md).
- Guides: [API_CONSUMER_GUIDE.md](API_CONSUMER_GUIDE.md), [EVENT_CATALOG.md](EVENT_CATALOG.md), [RASA_INTEGRATION_GUIDE.md](RASA_INTEGRATION_GUIDE.md), [SDK_DEVELOPER_GUIDE.md](SDK_DEVELOPER_GUIDE.md).
- Security/tests/release: [L4_SECURITY_REVIEW.md](L4_SECURITY_REVIEW.md), [L4_TEST_REPORT.md](L4_TEST_REPORT.md), [L4_RELEASE_CHECKLIST.md](L4_RELEASE_CHECKLIST.md).
- Decisions: ADR-LINK-15, ADR-LINK-16 in [ADR/](ADR/).

## RC.1 Staging Readiness Documents (2026-12-28)

- Freeze/integrity: [RC_FREEZE_REPORT.md](RC_FREEZE_REPORT.md), [TEST_STABILITY_REPORT.md](TEST_STABILITY_REPORT.md).
- Staging planning: [STAGING_ARCHITECTURE.md](STAGING_ARCHITECTURE.md), [STAGING_INFRASTRUCTURE_REQUIREMENTS.md](STAGING_INFRASTRUCTURE_REQUIREMENTS.md), [STAGING_DEPLOYMENT_RUNBOOK.md](STAGING_DEPLOYMENT_RUNBOOK.md), [STAGING_VALIDATION_PLAN.md](STAGING_VALIDATION_PLAN.md), [PERFORMANCE_QUALIFICATION_PLAN.md](PERFORMANCE_QUALIFICATION_PLAN.md), [PROPOSED_SLO.md](PROPOSED_SLO.md), [OPERATIONAL_ACCEPTANCE_CHECKLIST.md](OPERATIONAL_ACCEPTANCE_CHECKLIST.md), [ENTERPRISE_INTEGRATION_PILOT_PLAN.md](ENTERPRISE_INTEGRATION_PILOT_PLAN.md), [OWNER_APPROVAL_CHECKLIST.md](OWNER_APPROVAL_CHECKLIST.md).
- Controlled package verifier: scripts/Test-TaraLinkRcPackage.ps1 (read-only).
