# Product Backlog — TARA Link

> نسخه: L0 / 2026-12-27  
> وضعیت همه آیتم‌های L1 تا L4: **Not Started** (هیچ کدی نوشته نشده)  
> آیتم‌های L0: **Done (Docs only)**  
> برآوردها مقدماتی بر حسب نفر-روز هستند و تعهد ظرفیت یا زمان‌بندی نیستند. هر آیتم با یک شناسه ثابت و Dependencyهای Completed اجرا می‌شود.

## خلاصه فازها

| فاز | تعداد آیتم | برآورد مقدماتی (نفر-روز) | وضعیت |
| --- | --- | --- | --- |
| L0 | 10 | 3 | Done (Docs) |
| L1 | 20 | 31 | Not Started |
| L2 | 16 | 27 | Not Started |
| L3 | 14 | 29 | Not Started |
| L4 | 18 | 67 | Done (local) / Staging & Production Pending (see L4 Scope Extension) |

---

## L0 — Discovery & Architecture Design

### LINK-L0-001 — ارزیابی معماری فعلی TARA
- **Phase:** L0 | **Priority:** P0 | **Estimate:** 0.5d | **Status:** Done (2026-12-27)
- **Description:** بررسی ۳۰ قابلیت موجود با شواهد کد و تعیین وضعیت Implemented/Partial/Missing/Reusable/Needs Extension.
- **Dependencies:** —
- **Existing Components:** کل Repository، `docs/Markdown/*`، `docs/ADR/*`
- **Acceptance Criteria:** سند `CURRENT_ARCHITECTURE_ASSESSMENT.md` با شواهد دقیق و بدون ادعای نادرست.
- **Test Scenarios:** بازبینی نمونه‌ای فایل‌های ارجاع‌شده.
- **Security Considerations:** عدم ثبت Secret از Configها در سند.

### LINK-L0-002 — Gap Analysis
- **Phase:** L0 | **Priority:** P0 | **Estimate:** 0.25d | **Status:** Done
- **Description:** شناسایی شکاف‌ها، درجه اهمیت، فاز و راهکار؛ ثبت تناقض‌ها/تصمیم‌های باز.
- **Dependencies:** LINK-L0-001
- **Existing Components:** Assessment
- **Acceptance Criteria:** `GAP_ANALYSIS.md` با GAP-01..30 و D-01..09.
- **Test Scenarios:** تطبیق هر Gap با Backlog.
- **Security Considerations:** برجسته‌سازی GAP-08 (Redaction Audit) و D-01.

### LINK-L0-003 — معماری و ADRها
- **Phase:** L0 | **Priority:** P0 | **Estimate:** 0.5d | **Status:** Done
- **Description:** SAD، Component Diagram، ADR-LINK-01..12.
- **Dependencies:** LINK-L0-001, 002
- **Existing Components:** ADRهای موجود P0/P1
- **Acceptance Criteria:** تصمیم ساختار پروژه‌ها، Snapshot، Resolver، Slug، حساس‌ها، Analytics، RBAC/API، Routing، بسته‌ها، Webhook، Domain/Certificate مستند.
- **Test Scenarios:** مرور انسانی معماری.
- **Security Considerations:** عدم ذخیره Secret در Snapshot/Export.

### LINK-L0-004 — مدل داده و ERD
- **Phase:** L0 | **Priority:** P0 | **Estimate:** 0.25d | **Status:** Done
- **Description:** مدل Schema `links`، کلیدها، ایندکس‌ها، Retention، رشد داده.
- **Dependencies:** LINK-L0-003
- **Existing Components:** `TaraDbContext`، `docs/Markdown/04_Data_Model.md`
- **Acceptance Criteria:** `DATA_MODEL.md` با ERD Mermaid و جداول L1-L4.
- **Test Scenarios:** بازبینی Unique/Filtered Index و FKها پیش از Migration.
- **Security Considerations:** PasswordHash/SecretReference جدا از Snapshot؛ Redaction.

### LINK-L0-005 — API Contract و OpenAPI
- **Phase:** L0 | **Priority:** P0 | **Estimate:** 0.25d | **Status:** Done
- **Description:** قرارداد REST با Environment Scope، Problem Details، Idempotency، Concurrency و OpenAPI MVP.
- **Dependencies:** LINK-L0-003
- **Existing Components:** Controllerهای موجود، `ApiRoutes`، `management-openapi.v1.json`
- **Acceptance Criteria:** `API_CONTRACT.md` + `openapi.yaml` معتبر (YAML Parse شد).
- **Test Scenarios:** اعتبارسنجی YAML؛ مرور نگاشت مسیرها.
- **Security Considerations:** عدم افشای جزئیات در خطا؛ جداسازی Public Redirect.

### LINK-L0-006 — Threat Model و Permission Matrix
- **Phase:** L0 | **Priority:** P0 | **Estimate:** 0.25d | **Status:** Done
- **Description:** T-01..T-30، کنترل‌ها، تست‌ها؛ Permission Catalog و ماتریس نقش‌ها.
- **Dependencies:** LINK-L0-003, 005
- **Existing Components:** `docs/Security/TARA-Threat-Model.md`, `TaraRoles.cs`
- **Acceptance Criteria:** `SECURITY_THREAT_MODEL.md` و `PERMISSION_MATRIX.md`.
- **Test Scenarios:** نگاشت هر تهدید به تست TC.
- **Security Considerations:** پوشش Redaction، SSRF، Single-Use و Tenant Isolation.

### LINK-L0-007 — Integration Design
- **Phase:** L0 | **Priority:** P0 | **Estimate:** 0.25d | **Status:** Done
- **Description:** Event Envelope، Webhook، API Consumer، RASA/JAM/LMS/TMS/RAAVI/CDN.
- **Dependencies:** LINK-L0-003, 006
- **Existing Components:** Outbox، RabbitMQ Publisher، IntegrationContracts
- **Acceptance Criteria:** `INTEGRATION_GUIDE.md`.
- **Test Scenarios:** مرور Contract با مالک سامانه‌ها در L4.
- **Security Considerations:** HMAC، Replay، SSRF، عدم دور زدن AuthZ مقصد.

### LINK-L0-008 — Test Plan و Acceptance Criteria
- **Phase:** L0 | **Priority:** P0 | **Estimate:** 0.25d | **Status:** Done
- **Description:** طرح آزمون، سناریوها، Baseline واقعی، معیارهای L1-L4.
- **Dependencies:** LINK-L0-002
- **Existing Components:** `docs/Markdown/06_Test_Plan.md`، تست‌های موجود
- **Acceptance Criteria:** `TEST_PLAN.md` و `ACCEPTANCE_CRITERIA.md` با نتایج واقعی Baseline.
- **Test Scenarios:** اجرای Build/Test Baseline (انجام‌شده؛ ۱ شکست از پیش موجود مستند شد).
- **Security Considerations:** Fixture بدون Secret.

### LINK-L0-009 — Backlog، WBS، Roadmap و Implementation Plan
- **Phase:** L0 | **Priority:** P0 | **Estimate:** 0.5d | **Status:** Done
- **Description:** برنامه اجرایی کوچک و قابل آزمون برای L1-L4.
- **Dependencies:** LINK-L0-001..008
- **Existing Components:** `docs/Development/P*-progress.md`
- **Acceptance Criteria:** `PRODUCT_BACKLOG.md`, `WBS.md`, `ROADMAP.md`, `IMPLEMENTATION_PLAN.md`.
- **Test Scenarios:** بازبینی وابستگی‌ها و ترتیب.
- **Security Considerations:** Feature Flag، تأیید تصمیم‌های باز پیش از کد.

### LINK-L0-010 — تأیید فاز L0 و تصمیم‌های باز
- **Phase:** L0 | **Priority:** P0 | **Estimate:** — | **Status:** Pending User Approval
- **Description:** دریافت تأیید مالک برای شروع L1 و تصمیم‌های D-01..D-09.
- **Dependencies:** LINK-L0-001..009
- **Existing Components:** —
- **Acceptance Criteria:** تأیید کتبی کاربر/مالک؛ ثبت تصمیم‌ها.
- **Test Scenarios:** —
- **Security Considerations:** D-01 (Redis در Hot Path) و D-05 (رمز حساس) قبل از L2.

---

## L1 — URL Shortener MVP

### LINK-L1-001 — Feature Flag و اسکلت ماژول
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 1d | **Status:** Not Started
- **Description:** افزودن Flagهای `Tara:Link:Enabled` (Management) و `Tara:Link:ResolverEnabled` (Proxy) با پیش‌فرض false در Production؛ ساخت پوشه‌های Module، ثبت DI، Filter خاموش‌سازی و Routeهای پایه؛ افزودن پروژه `TARA.LinkResolver` به Solution.
- **Dependencies:** LINK-L0-010
- **Existing Components:** `TaraAuthExtensions`، `Program.cs` دو Host، `ApiRoutes`، `SandboxConfiguration`
- **Acceptance Criteria:** با Flag خاموش هیچ رفتاری تغییر نمی‌کند؛ APIهای Link 404/503 سیاست‌شده؛ Console منو را نمی‌بیند؛ Build/Regression سبز.
- **Test Scenarios:** تست Flag خاموش Management/Proxy؛ تست فعال‌سازی در Development؛ Regression تست‌های موجود.
- **Security Considerations:** پیش‌فرض خاموش در Production؛ عدم افشای Endpoint خاموش به‌صورت غیرضروری.

### LINK-L1-002 — Schema و Migration پایه Link
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 2d | **Status:** Not Started
- **Description:** ایجاد Schema `links` و جداول L1: `LinkEnvironmentSettings`, `LinkDomains`, `LinkDomainVerifications`, `Links`, `LinkDestinations`, `LinkCategories`, `LinkTags`, `LinkTagMappings`, `LinkIdempotencyKeys`, `LinkTenantPolicies` (ستون‌های پایه), `LinkClickEvents` (پایه), `LinkDailyStatistics` (پایه)؛ FK/Index/Unique/Filtered Index/RowVersion.
- **Dependencies:** LINK-L1-001
- **Existing Components:** `TaraDbContext`، `TARA.Persistence/Migrations`، `DatabaseInitializer`
- **Acceptance Criteria:** Migration روی SQL Server 2022 اعمال می‌شود؛ جداول موجود تغییری نمی‌کنند؛ EF Model Snapshot به‌روز؛ تست Migration/Unique Index.
- **Test Scenarios:** Apply روی DB خالی و DB دارای data؛ تست Unique Slug تکراری؛ تست FK/Delete behavior؛ تست RowVersion.
- **Security Considerations:** دسترسی Migration با حساب Deployment؛ بدون داده حساس در Seed؛ Review ایندکس‌ها برای Performance.

### LINK-L1-003 — قواعد مشترک Slug/URL/Query در TARA.Common
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 1.5d | **Status:** Not Started
- **Description:** پیاده‌سازی Validatorهای خالص: نرمال‌سازی Host، اعتبارسنجی Scheme/UserInfo/Control Chars/Host/IP ممنوع، Slug Normalize/Validate/Reserved، CSPRNG Generator، Query Policy Builder/Validator، Loop Detection، Header Sanitizer.
- **Dependencies:** LINK-L1-001
- **Existing Components:** `DestinationAddressRules` (الگو)، `TARA.Common`
- **Acceptance Criteria:** Unit Test کامل برای موفق/نامعتبر/مرزی؛ استفاده مشترک در دو Plane؛ بدون وابستگی EF/ASP.NET.
- **Test Scenarios:** TC-03, 21, 24, 25؛ URL Parsing Ambiguity؛ IDN/Punycode؛ IPv4/IPv6/Private/Metadata.
- **Security Considerations:** منبع واحد Validation برای جلوگیری از اختلاف Control/Data Plane؛ عدم Regex با Backtracking خطرناک.

### LINK-L1-004 — API مدیریت دامنه‌ها
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 2d | **Status:** Not Started
- **Description:** CRUD دامنه، Default Environment/Tenant، یکتایی Host، اختصاص Tenant، فعال/غیرفعال، شمارش لینک، محافظت حذف دارای لینک، ETag/Concurrency.
- **Dependencies:** LINK-L1-002, 003
- **Existing Components:** `EnvironmentsController` (الگو)، `GatewayTenantsController`، `AuditLoggingMiddleware`، `GatewayControllerScope`
- **Acceptance Criteria:** AC-L1-15؛ 409 تکراری/حذف ممنوع؛ Default یکتا؛ Tenant Isolation؛ Audit.
- **Test Scenarios:** TC-26, 27, 28, 16؛ ایجاد تکراری؛ حذف با لینک؛ تغییر Default.
- **Security Considerations:** فقط Permission دامنه؛ اعتبارسنجی Host برای جلوگیری از Header/Host Injection؛ عدم ثبت Certificate Private Key.

### LINK-L1-005 — تأیید دامنه (DNS TXT / Admin) و متادیتای سلامت
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 2d | **Status:** Not Started
- **Description:** تولید Challenge TXT، بررسی DNS محدود و امن، تأیید Admin با Evidence، ثبت History/Verification، نمایش وضعیت DNS/Health/گواهی (Thumbprint/Expiry)؛ بدون ACME.
- **Dependencies:** LINK-L1-004
- **Existing Components:** `TaraTelemetry`، `HttpClientFactory`، `NodeMtls` (فقط الگوی Certificate metadata)
- **Acceptance Criteria:** Pending→Verified؛ Attempt ناموفق/Expired؛ تأیید Admin فقط با Permission؛ Audit.
- **Test Scenarios:** TC-26؛ DNS Timeout/NXDOMAIN؛ Challenge منقضی؛ AdminApproval بدون Evidence ممنوع.
- **Security Considerations:** محدودیت Timeout/اندازه DNS؛ عدم Resolve دلخواه به IP حساس؛ Evidence بدون Secret.

### LINK-L1-006 — CRUD لینک، Slug Generator، Collision، Idempotency و Concurrency
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 2.5d | **Status:** Not Started
- **Description:** Create/Get/Update/Delete/List/Duplicate؛ تولید خودکار Slug با Retry؛ Custom Slug؛ جست‌وجو/فیلتر/مرتب‌سازی/Pagination؛ Idempotency-Key؛ ETag/If-Match؛ رعایت Tenant/Category/Tag؛ Audit.
- **Dependencies:** LINK-L1-002, 003, 004
- **Existing Components:** `RouteService`/`ClusterService` (الگو)، `ConfigurationPortabilityController`، `ProblemDetails`
- **Acceptance Criteria:** AC-L1-01, 03, 05, 06, 17, 18؛ تست هم‌زمانی Slug؛ 409/412/428؛ پاسخ Problem Details.
- **Test Scenarios:** TC-01..06, 18, 19, 20؛ Collision هم‌زمان Generated/Custom؛ Update استیل.
- **Security Considerations:** DTO جدا، Whitelist، Tenant Scope، Validation URL، Redaction Audit، Rate Limit ساخت (پایه).

### LINK-L1-007 — چرخه عمر لینک (Enable/Disable/Delete/Restore/Duplicate/Bulk)
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 1.5d | **Status:** Not Started
- **Description:** فعال/غیرفعال، Soft Delete/Restore تا Retention، Duplicate، Bulk Enable/Disable (سقف ۱۰۰), اعتبار زمانی و Reason؛ Audit/Outbox رویدادها.
- **Dependencies:** LINK-L1-006
- **Existing Components:** `OutboxWriter`، `AuditLoggingMiddleware`، `ActivityLoggingMiddleware`
- **Acceptance Criteria:** AC-L1-04, 15؛ Tombstone Slug؛ Bulk نتیجه per-item؛ رویدادهای Outbox.
- **Test Scenarios:** TC-08, 09, 11, 21؛ Bulk با ID ناموجود/Tenant دیگر؛ Restore بعد از Retention رد.
- **Security Considerations:** Permissionهای جدا؛ عدم افشای وجود ID در Tenant دیگر؛ Audit Outcome.

### LINK-L1-008 — دسته‌بندی و تگ‌ها
- **Phase:** L1 | **Priority:** P1 | **Estimate:** 1d | **Status:** Not Started
- **Description:** CRUD Category/Tag، Mapping به لینک، فیلتر بر اساس Category/Tag، یکتایی نام در Environment/Tenant.
- **Dependencies:** LINK-L1-002, 006
- **Existing Components:** الگوی CRUD موجود
- **Acceptance Criteria:** ایجاد/ویرایش/حذف منطقی؛ Unique Name؛ فیلتر لینک؛ Tenant Scope.
- **Test Scenarios:** نام تکراری؛ حذف Category دارای لینک (سیاست SetNull/Block)؛ فیلتر ترکیبی.
- **Security Considerations:** Tenant Isolation؛ عدم XSS در نام/رنگ.

### LINK-L1-009 — سیاست Query String و مقصد (Backend)
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 2d | **Status:** Not Started
- **Description:** ذخیره/بازیابی Query Policy، اعتبارسنجی پارامترها/UTM/ثابت/AllowList، اولویت، ساخت URL نهایی در Resolver (منطق مشترک)، جلوگیری از Header Injection/Loop.
- **Dependencies:** LINK-L1-003, 006
- **Existing Components:** `DestinationAddressRules`، `BusinessRules` سند
- **Acceptance Criteria:** AC-L1-16؛ پیش‌فرض عدم انتقال Query؛ Priority دقیق؛ URL معتبر.
- **Test Scenarios:** TC-21, 24, 25؛ پارامتر تکراری/خالی/Encode؛ UTM Override.
- **Security Considerations:** Whitelist پارامترها، حذف CR/LF، عدم انتقال Query حساس، Allowlist دامنه داخلی.

### LINK-L1-010 — کامپایلر و Writer Snapshot لینک در Control Plane
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 2d | **Status:** Not Started
- **Description:** `LinkSnapshotCompiler` و `LinkLkgWriter` (فایل `links.json` با Version/Sha256/SchemaVersion) و اتصال به `SnapshotPublishService` در Publish/Rollback؛ Validation تعارض Host با Route/Cluster موجود؛ Outbox Configuration event.
- **Dependencies:** LINK-L1-002, 007
- **Existing Components:** `SnapshotPublishService`، `GatewaySnapshotCompiler`، `GatewayLkgWriter`، `LkgSnapshotWriter`، `SnapshotPublishPlanner`
- **Acceptance Criteria:** Snapshot immutable/Canonical؛ `links.json` اتمیک؛ Rollback هم‌نسخه؛ خطای Validation برای تعارض Host؛ بدون تغییر YARP.
- **Test Scenarios:** TC-10, 12, 13؛ Host مشترک با Route؛ Snapshot با/بدون لینک؛ Rollback.
- **Security Considerations:** عدم ورود Hash رمز/Secret به Snapshot؛ Checksum؛ ACL مسیر LKG.

### LINK-L1-011 — کتابخانه Data Plane (`TARA.LinkResolver`) و یکپارچگی Pipeline
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 2.5d | **Status:** Not Started
- **Description:** پروژه Class Library (`TARA.LinkResolver`) با `LinkResolverPolicyProvider` (بارگذاری اتمیک، Checksum، Watcher، Immutable Lookup)، `LinkResolverMiddleware` قبل از YARP، مسیرهای رزرو، Host گزینشی، فقط GET/HEAD، عدم تداخل با YARP، Readiness.
- **Dependencies:** LINK-L1-003, 010
- **Existing Components:** `TARA.Runtime.Configuration` (الگوی `LkgSnapshotLoader` و `TaraGatewayPolicyProvider`)، `Proxy.Host/Program.cs`، `ProxyReadinessHealthCheck`
- **Acceptance Criteria:** AC-L1-02, 09؛ Unknown Host عبور کامل؛ Links فقط روی Host ثبت‌شده؛ Checksum نامعتبر = نسخه قبلی/Fail Closed؛ Build Proxy بدون EF.
- **Test Scenarios:** TC-07..14, 32, 33؛ Host مشترک ممنوع؛ Reserved Path؛ Method غیرمجاز؛ Restart.
- **Security Considerations:** بدون SQL/Control Plane در Hot Path؛ Receptor فایل با ACL؛ عدم Cache Poisoning؛ Header امنیتی پاسخ.

### LINK-L1-012 — معناشناسی Redirect، کدهای وضعیت و صفحات خطای برند
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 1.5d | **Status:** Not Started
- **Description:** پیاده‌سازی پاسخ‌های 302 پیش‌فرض/301/303/307/308 با قواعد مجاز، 404/410/429/503/405/400؛ صفحات HTML برند FA/EN با تشخیص زبان؛ هدرهای Cache امن؛ `Location` امن.
- **Dependencies:** LINK-L1-011
- **Existing Components:** Brand assets در `src/TARA.Console/public/branding`؛ `GatewayEdgeMiddleware` (الگوی Header)
- **Acceptance Criteria:** AC-L1-02, 04, 17؛ صفحه خطا بدون افشای داخلی؛ 301/308 فقط برای Static مجاز.
- **Test Scenarios:** TC-07..09, 22, 23, 29؛ Accept-Language؛ Cache-Control؛ Header Injection.
- **Security Considerations:** CSP، عدم XSS، عدم افشای Stack Trace؛ عدم Redirect با Method اشتباه.

### LINK-L1-013 — خط لوله رویداد و Analytics پایه
- **Phase:** L1 | **Priority:** P1 | **Estimate:** 2.5d | **Status:** Not Started
- **Description:** `ILinkEventSink` با Bounded Channel در Data Plane؛ Dispatcher غیرهمزمان؛ Ingestion Endpoint داخلی در Management API (با Auth سرویس/Node)؛ ذخیره `LinkClickEvents` با EventId/Redaction؛ Rollup پایه روزانه؛ به‌روزرسانی TotalClicks؛ APIهای Analytics پایه.
- **Dependencies:** LINK-L1-011, LINK-L1-006
- **Existing Components:** `TaraAnalyticsCollector`/`TaraAnalyticsMiddleware`، `CorrelationIdMiddleware`، `AnalyticsController` (فقط الگو)
- **Acceptance Criteria:** AC-L1-11؛ Drop Policy + متریک؛ Redirect بدون بلاک؛ Dedup؛ داده بدون IP/Query حساس؛ گزارش با داده آزمون تطبیق.
- **Test Scenarios:** TC-42 (پایه), 43؛ Buffer پر؛ قطع Control Plane؛ Ingestion تکراری.
- **Security Considerations:** حریم خصوصی (VisitorKey HMAC روزانه)، عدم ثبت Query/Token، Auth Ingestion، Rate/Size Limit.

### LINK-L1-014 — Permissionها، RBAC، Tenant Isolation و Redaction Audit
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 2d | **Status:** Not Started
- **Description:** Permission Catalog و Claimها، Policyهای Link، Fallback نقش‌های موجود، `LinkRequestContext` و فیلتر اجباری Tenant در همه Queryها؛ افزودن Redaction فیلدهای حساس در ActivityLogging؛ Audit رویدادهای حساس.
- **Dependencies:** LINK-L1-001, 004, 006
- **Existing Components:** `TaraAuthExtensions`، `JwtTokenService`، `OidcRoleMapper`، `AuditLoggingMiddleware`، `ActivityLoggingMiddleware`، `GatewayControllerScope`
- **Acceptance Criteria:** AC-L1-07, 08؛ Viewer فقط خواندن؛ TenantOperator محدود؛ Admin کامل؛ هیچ Secret در Audit/Activity.
- **Test Scenarios:** TC-15..17؛ تست دو Tenant روی همه Resourceها؛ تست Redaction.
- **Security Considerations:** Deny-by-default، عدم اعتماد به UI، عدم افشای وجود Resource، Backward Compatibility توکن‌های قدیمی.

### LINK-L1-015 — Frontend: اسکلت ماژول، Route، منو، i18n
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 1.5d | **Status:** Not Started
- **Description:** افزودن Routeهای Link در Console، منوی Permission/Flag Aware، کلیدهای `fa.json`/`en.json`، Breadcrumb، اتصال API با `useApi`، نمایش Flag خاموش.
- **Dependencies:** LINK-L1-001, 014
- **Existing Components:** `navigation/vertical`, `composables/useTaraNavItems.ts`, `locales/fa.json|en.json`, `stores/auth.ts`, `useApi`
- **Acceptance Criteria:** منوی Link برای Admin/مجاز دیده می‌شود؛ Flag خاموش = مخفی؛ FA/EN/RTL/LTR/Dark/Light سالم؛ URL و Slug با `dir=ltr`.
- **Test Scenarios:** TC-66 (پایه)؛ تغییر زبان بدون Reload غیرضروری؛ نقش‌های مختلف.
- **Security Considerations:** فقط UX؛ Backend منبع کنترل؛ عدم ذخیره Token در LocalStorage ناامن طبق الگوی موجود.

### LINK-L1-016 — Frontend: صفحات MVP
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 4d | **Status:** Not Started
- **Description:** صفحات داشبورد لینک، لیست (ستون‌های عنوان/لینک کوتاه/مقصد/دامنه/وضعیت/کلیک/ایجاد/انقضا/ایجادکننده/عملیات؛ فیلتر/صفحه‌بندی/عملیات گروهی)، ایجاد (ساده/پیشرفته)، ویرایش، جزئیات، دامنه‌ها، دسته‌ها، تنظیمات؛ Loading/Empty/Error/Toast/Confirm.
- **Dependencies:** LINK-L1-015, LINK-L1-004..013
- **Existing Components:** `TaraPageCard`, `TaraPagination`, `TaraDialog`, `TaraEmptyState`, `TaraBtn*`, `TaraField*`, `useTaraResponsiveTable`, `useTaraFieldRules`, Vuetify Data Table/Form
- **Acceptance Criteria:** AC-L1-20؛ همه فرم‌ها Validation سمت سرور را نمایش می‌دهند؛ Copy سریع؛ RTL/LTR؛ Responsive؛ بدون Mock در Production.
- **Test Scenarios:** TC-66؛ ایجاد/ویرایش/غیرفعال/حذف/بازیابی؛ خطای 409/412/403؛ زبان و تم.
- **Security Considerations:** عدم رندر HTML خام از عنوان/توضیح؛ عدم نمایش Secret؛ CSRF از طریق JWT؛ ماسک اطلاعات حساس.

### LINK-L1-017 — Observability، Metrics و Health
- **Phase:** L1 | **Priority:** P1 | **Estimate:** 1.5d | **Status:** Not Started
- **Description:** Meter `TARA.Link` و متریک‌های پایه (requests/redirects/errors/duration/cache/expired/rate-limit/queue/drop)؛ `/health/details` داخلی؛ بررسی `links.json` در readiness؛ مستند PRTG.
- **Dependencies:** LINK-L1-011, LINK-L1-013
- **Existing Components:** `TARA.Telemetry`, `TaraMeters`, `ProxyReadinessHealthCheck`, `CorrelationIdMiddleware`, `MapTaraMetrics`
- **Acceptance Criteria:** متریک‌ها در `/metrics` دیده می‌شوند؛ Labelها محدود؛ readiness در نبود Snapshot معتبر 503؛ details نیازمند Auth و بدون Secret.
- **Test Scenarios:** Collect متریک؛ Snapshot نامعتبر → readiness Unhealthy؛ Label Cardinality Review.
- **Security Considerations:** عدم Label پرکاردینالیتی/حساس؛ محافظت `/metrics` Management API.

### LINK-L1-018 — استقرار، Migration و مستندات نصب/بهره‌برداری
- **Phase:** L1 | **Priority:** P1 | **Estimate:** 1.5d | **Status:** Not Started
- **Description:** به‌روزرسانی `DEPLOYMENT_GUIDE`, `OPERATIONS_RUNBOOK`, Runbook دامنه/HTTPS، تنظیمات Sandbox و اسکریپت‌های نصب/ارتقا برای Flag و Binding؛ Update Changelog؛ راهنمای استفاده.
- **Dependencies:** LINK-L1-004..017
- **Existing Components:** `deployment/WindowsService/*`, `deployment/Package/*`, `sandbox/*`, `docs/Development/*`
- **Acceptance Criteria:** نصب/Upgrade/Rollback مستند و قابل تکرار؛ Flag پیش‌فرض خاموش؛ هیچ Secret در Config Sample.
- **Test Scenarios:** Dry-run اسکریپت‌ها در Lab؛ ارتقا روی نسخه قبل؛ Rollback.
- **Security Considerations:** ACL مسیر LKG و Config؛ عدم چاپ Secret در خروجی اسکریپت.

### LINK-L1-019 — تست‌های خودکار L1
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 3d | **Status:** Not Started
- **Description:** Unit/Integration/API/Proxy/Security/Tenant/Concurrency/Regression برای L1؛ رفع Baseline OpenAPI (`D-08`) در صورت تأیید.
- **Dependencies:** LINK-L1-002..017
- **Existing Components:** `tests/TARA.UnitTests`, `tests/TARA.Proxy.IntegrationTests`, `ManagementApiFactory`
- **Acceptance Criteria:** همه تست‌های TCهای L1 پوشش داده شوند؛ CI سبز (پس از رفع Baseline)؛ گزارش واقعی.
- **Test Scenarios:** TC-01..34 (L1) و 67؛ تست‌های منفی Permission/Tenant/URL.
- **Security Considerations:** Fixture بدون Secret واقعی؛ تست‌های Redaction؛ تست Feature Flag خاموش.

### LINK-L1-020 — پذیرش L1، Performance Smoke، Regression و گزارش فاز
- **Phase:** L1 | **Priority:** P0 | **Estimate:** 1d | **Status:** Not Started
- **Description:** اجرای Regression کامل، Smoke 100 RPS، Security Review، مستندسازی نتایج و گزارش پایان فاز طبق قالب استاندارد؛ آمادگی L2.
- **Dependencies:** LINK-L1-019
- **Existing Components:** CI، اسکریپت‌های Smoke موجود، قالب گزارش فاز
- **Acceptance Criteria:** همه ACهای L1 قابل اثبات؛ هیچ Regression حل‌نشده؛ گزارش واقعی.
- **Test Scenarios:** اجرای کامل AC-L1-01..20.
- **Security Considerations:** Security Sign-off پیش از فعال‌سازی Flag در محیط پایلوت.

---

## L2 — Advanced Link Management

> **وضعیت برنامه‌ریزی:** تمام Work Itemهای L2 «Not Started» هستند. شروع پیاده‌سازی L2 فقط پس از ایجاد Git Checkpoint مستقل و قابل بازیابی MVP و تأیید صریح مالک پروژه مجاز است. تصمیم‌های پایه: `L2_DECISION_REVIEW.md` (D-01, D-04, D-05, D-06, D-10). هیچ قابلیت L2 نباید بدون تکمیل و پذیرش خود وارد نسخه قابل انتشار MVP شود. شناسه‌های قبلی `LINK-L2-001..016` حفظ شده‌اند و برای پوشش کامل قابلیت‌های الزامی L2، سه آیتم `LINK-L2-017..019` افزوده شده است.

### LINK-L2-001 — QR Code Generation (PNG/SVG)
- **Phase:** L2 | **Priority:** P0 | **Estimate:** 2d | **Status:** Completed — QR PNG/SVG (automated + ZXing decode tests)
- **Description:** پیکربندی QR و تولید PNG/SVG (اندازه، حاشیه، رنگ، ECC، شفافیت) با محتوای Short URL؛ Feature Flag پیش‌فرض خاموش `Tara:Link:Qr:Enabled=false`.
- **Dependencies:** LINK-L1-020, Git Checkpoint MVP, D-04 package approval (`QRCoder` بررسی/تأیید شود)
- **Existing Components:** L1 Link CRUD، `LinkContracts`، `TaraPageCard`/UI
- **Acceptance Criteria:** تولید QR معتبر برای لینک فعال/غیرفعال طبق سیاست؛ Decode با ZXing موفق؛ تغییر Destination پس از Publish در QR منعکس شود؛ ورودی‌های نامعتبر رد شوند.
- **Security Requirements:** محدودیت ابعاد/زمان/حافظه؛ عدم Fetch لوگو از URL دلخواه (SSRF)؛ عدم ذخیره Secret؛ مجوز `links.qrcode.generate`؛ خروجی فقط برای Tenant/Domain مجاز.
- **Test Scenarios:** TC-35؛ PNG/SVG decode؛ ECC/اندازه/رنگ نامعتبر؛ لینک حذف‌شده/Tenant دیگر؛ Rate/Resource limit.

### LINK-L2-002 — QR Customization, Logo, Template و Bulk QR ZIP
- **Phase:** L2 | **Priority:** P1 | **Estimate:** 2d | **Status:** Completed — QR customization/logo/templates/bulk ZIP
- **Description:** درج لوگو، Template، Bulk QR generation و دانلود ZIP با Job برای حجم بزرگ؛ محدودیت حجم/تعداد و Progress.
- **Dependencies:** LINK-L2-001, LINK-L2-009, D-04
- **Existing Components:** Background Job pattern، `System.IO.Compression`, L1 Link list/bulk
- **Acceptance Criteria:** QR با لوگو قابل اسکن؛ ZIP سالم و قابل پیگیری؛ Bulk با IDهای نامعتبر/Tenant دیگر رد یا گزارش شود؛ فایل‌های موقت پاک‌سازی شوند.
- **Security Requirements:** اعتبارسنجی نوع/اندازه لوگو، Zip Slip/Path Traversal، محدودیت Decompression/تعداد، مجوزها و Tenant Isolation، عدم ثبت محتوای فایل در Log.
- **Test Scenarios:** TC-36؛ لوگوی بزرگ/فرمت نامعتبر؛ Bulk با IDهای مخلوط Tenant؛ Job cancel/restart؛ Zip Bomb.

### LINK-L2-003 — Password-Protected Links
- **Phase:** L2 | **Priority:** P0 | **Estimate:** 2.5d | **Status:** Completed — Password-protected links (SQL hash, rate limit, revocation)
- **Description:** لینک محافظت‌شده با رمز؛ ذخیره Hash در SQL Server (D-05)، صفحه چالش FA/EN، POST تأیید با Antiforgery/Rate Limit، صدور Grant کوتاه‌عمر در صورت نیاز؛ بدون رمز خام در Snapshot/Log/Analytics.
- **Dependencies:** LINK-L1-020, Git Checkpoint MVP, D-01, D-05
- **Existing Components:** `LinkAccessPolicies`، Redis/infra pattern (فقط در صورت تأیید)، UI Components، `SensitiveDataRedactor`
- **Acceptance Criteria:** Hash فقط در SQL؛ رمز خام هرگز در Storage/Log/Snapshot/Response/Analytics نباشد؛ Verification Rate Limit داشته باشد؛ تغییر/حذف/Disable لینک باعث Revocation/Cache Invalidation شود؛ Fail-Closed در ابهام.
- **Security Requirements:** Random Salt، الگوریتم/پارامتر نسخه‌دار از زیرساخت امن موجود، مقایسه امن، Rate Limit/Brute-Force Lockout، Audit بدون Secret، عدم افشای وجود لینک، Redis فقط Cache کوتاه‌عمر و نه منبع دائمی Hash.
- **Test Scenarios:** TC-37/40؛ رمز اشتباه/درست؛ Brute-Force؛ تغییر رمز و Revocation؛ قطع Redis؛ HEAD/Prefetch مصرف نکند؛ بررسی عدم وجود رمز/Hash در Log/Snapshot/Analytics.

### LINK-L2-004 — Single-Use و Limited-Use با مصرف اتمیک
- **Phase:** L2 | **Priority:** P0 | **Estimate:** 3.5d | **Status:** Completed — Single/Limited-use atomic SQL consumption
- **Description:** سیاست SingleUse/MaxUses با **SQL Server به‌عنوان منبع حقیقت نهایی** و مصرف اتمیک (D-01)؛ Fail-Closed در عدم قطعیت؛ Redis اختیاری فقط برای هماهنگی/کش غیرقطعی و هرگز منبع قطعی مصرف نیست؛ Interstitial در صورت نیاز و رویداد `limit_reached`.
- **Dependencies:** LINK-L1-020, Git Checkpoint MVP, D-01 (ADR-LINK-05)؛ هماهنگی Redis اختیاری در LINK-L2-011 بدون وابستگی چرخه‌ای
- **Existing Components:** L1 `LinkUsageCounters` schema/قابلیت توسعه، Rate Limiter، Publish/LKG
- **Acceptance Criteria:** در رقابت هم‌زمان چند Node فقط یک مصرف موفق/یک Redirect برای Single-Use رخ دهد؛ Double-Spend غیرممکن؛ Failover/از دست رفتن Redis باعث استفاده مجدد نشود؛ HEAD/Bot طبق سیاست مصرف نکند؛ مسیر Redirect عادی بدون SQL/Redis اجباری بماند؛ مصرف ناشناخته/خطا Fail-Closed.
- **Security Requirements:** تراکنش/شرط اتمیک SQL با Idempotency Token، عدم اتکا به Redis INCR برای سقف سخت، Audit/Metrics، عدم Decrement کور، مدیریت Timeout و Retry، Tenant/Environment Isolation.
- **Test Scenarios:** TC-38/39/40؛ 100 درخواست هم‌زمان روی دو Node؛ Crash بعد از Commit قبل از Redirect؛ قطع/بازگشت Redis؛ Timeout/Retry با همان Token؛ Publish/Rollback تعاملی؛ Fail-Closed هنگام خطای DB/Redis.

### LINK-L2-005 — Advanced Access Policies (IP، کشور/Geo اختیاری، Device/UA، محدودیت‌ها)
- **Phase:** L2 | **Priority:** P1 | **Estimate:** 2.5d | **Status:** Completed — Access policies (CIDR/device/browser/OS/country/bot)
- **Description:** سیاست‌های دسترسی پیشرفته شامل IP Allow/Deny (CIDR IPv4/IPv6)، کشور با GeoIP اختیاری در صورت وجود منبع معتبر و آفلاین، Device/Browser/OS تقریبی، ترکیب شرایط و اولویت‌ها؛ اعمال در Snapshot/Resolver با سیاست Fail-Closed در ابهام.
- **Dependencies:** LINK-L2-003, LINK-L2-018 (برای GeoIP/Device taxonomy), LINK-L1-020
- **Existing Components:** `GatewayIpMatcher` (CIDR الگو)، `LinkUrlRules`، `TRUSTED_PROXY_GUIDE` برای Client IP
- **Acceptance Criteria:** قوانین در Publication بعدی در Snapshot اعمال شوند؛ CIDR IPv4/IPv6 درست؛ GeoIP/Device برچسب‌گذاری تقریبی و عدم تصمیم قطعی امنیتی صرفاً بر اساس UA/Geo؛ IP واقعی فقط از Trusted Proxy معتبر؛ Audit/Policy validation.
- **Security Requirements:** SSRF/Trusted Proxy header spoof prevention؛ عدم ارسال IP کاربر به سرویس آنلاین GeoIP؛ محدودیت اندازه CIDR/لیست؛ عدم لاگ IP خام؛ Permission برای ویرایش Policy؛ Fail-Closed در خطای GeoIP/Policy.
- **Test Scenarios:** IP در/خارج CIDR IPv4/IPv6؛ Proxy معتبر/جعلی؛ زمان/روز هفته؛ UA ناشناخته؛ کشور نامعتبر/منبع Geo موجود نباشد؛ ترکیب شرایط؛ Tenant Scope.

### LINK-L2-006 — RabbitMQ Analytics Transport & Ingestion Pipeline
- **Phase:** L2 | **Priority:** P0 | **Estimate:** 3d | **Status:** Completed (automated; real RabbitMQ broker lab pending LINK-OPS/staging)
- **Description:** استفاده از زیرساخت موجود RabbitMQ/Outbox/Event Management (D-06) برای انتقال غیرهمزمان Analytics: Batch Processing، Idempotency، Deduplication، Bounded Buffer، Backpressure، Retry/Backoff، Dead Letter Handling و Monitoring؛ حفظ HTTP Ingestion به‌عنوان Fallback/Flag تا اثبات مسیر RabbitMQ.
- **Dependencies:** LINK-L1-013, Git Checkpoint MVP, D-06
- **Existing Components:** `RabbitMqPublisher`, `OutboxDispatcher`, `LinkEventSink`, `AnalyticsRollupHostedService`, `LinkClickEvents` unique EventId
- **Acceptance Criteria:** اختلال/قطع RabbitMQ موجب توقف Redirect نشود؛ Bounded buffer و Drop Metrics کار کند؛ Dedup بر اساس EventId مؤثر؛ Retry/DLQ قابل مشاهده و Replay امن؛ Queue depth/dropped/latency متریک و Alert داشته باشند؛ Broker Auth/TLS.
- **Security Requirements:** عدم Payload حساس/Secret در Queue/DLQ/Log؛ TLS و کمترین دسترسی؛ Tenant/Environment scope در Consumer؛ محدودیت اندازه پیام/Preflight؛ Redaction.
- **Test Scenarios:** TC-40..42؛ قطع Broker در حین بار؛ Requeue/Retry؛ Duplicate delivery؛ Consumer crash/restart؛ DLQ replay؛ Backpressure/Buffer full؛ Regression Redirect.

### LINK-L2-007 — Advanced Analytics Engine، Daily/Hourly Rollups و Device/Bot Dimensions
- **Phase:** L2 | **Priority:** P0 | **Estimate:** 3.5d | **Status:** Completed — Advanced analytics/rollups/dimensions (real SQL Server 2022 staging pending)
- **Description:** موتور Analytics پیشرفته با Rollup ساعتی و روزانه، محاسبه P95/P99، Unique تقریبی VisitorKey، ابعاد Domain/Category/Country/Browser/OS/Device/Referrer/UTM/Bot، گزارش‌های بازه/مقایسه؛ پشتیبانی از Consumption خروجی Bot Detection (L2-018).
- **Dependencies:** LINK-L2-006, LINK-L2-018, LINK-OPS-002 (SQL واقعی Staging)
- **Existing Components:** `LinkDailyStatistics`, `LinkHourlyStatistics`, `LinkDailyBreakdowns` (L1 schema)، `LinkAnalyticsService`
- **Acceptance Criteria:** Rollup ساعتی/روزانه با داده خام نمونه مطابقت دارد؛ P95/P99 و Unique تقریبی مستند و قابل تکرار؛ Query Comparable/Date range؛ Tenant/Environment Filter در همه Queryها؛ Rollup Retry Idempotent.
- **Security Requirements:** عدم ذخیره IP/Query خام یا Secret؛ VisitorKey روزانه/چرخشی؛ Tenant Isolation؛ Retention/Legal policy؛ جلوگیری از Query سنگین/DoS با محدودیت بازه/Index.
- **Test Scenarios:** TC-43؛ داده مرزی نیمه‌شب/Timezone UTC؛ بازه خالی؛ Retry/Idempotency؛ داده Bot/Device/Geo؛ مقایسه با داده خام؛ بار Query هم‌زمان.

### LINK-L2-008 — Analytics Dashboard، Reports و CSV/Excel Export
- **Phase:** L2 | **Priority:** P1 | **Estimate:** 3d | **Status:** Completed — Analytics dashboard/reports + secure CSV/XLSX export
- **Description:** داشبورد و گزارش‌های تحلیلی کامل (کارت‌ها، نمودار روند/کشور/دستگاه/مرورگر/Bot، نرخ خطا، وضعیت Cache/Queue/Redis)، فیلترها، مقایسه بازه و Export CSV/Excel با ClosedXML پس از تأیید D-04.
- **Dependencies:** LINK-L2-007, LINK-L2-019, D-04 package approval
- **Existing Components:** Chart.js/ApexCharts، `downloadCsv`، Vuetify Data Table، `TaraPageCard`
- **Acceptance Criteria:** خروجی CSV/Excel با فیلترهای انتخاب‌شده منطبق؛ Formula Injection/Sanitization؛ فایل بزرگ با Job؛ Permission `links.analytics.export`؛ FA/EN/RTL/LTR/Dark/Light؛ Empty/Loading/Error states.
- **Security Requirements:** Tenant Isolation، Sanitize CSV/Excel (سلول‌های `= + - @` و Control chars)، عدم ثبت محتوا در Log، محدودیت اندازه/ردیف، لینک دانلود امن/Expiring، عدم افشای Secret.
- **Test Scenarios:** TC-46/66؛ Export با فیلتر Tenant؛ فایل بزرگ؛ سلول‌های مخرب؛ Permission Viewer؛ RTL/LTR.

### LINK-L2-009 — Bulk Operations، Bulk Link Generation، CSV/Excel Import/Export و Background Jobs
- **Phase:** L2 | **Priority:** P1 | **Estimate:** 4d | **Status:** Completed — Bulk operations, import/export jobs, error reports
- **Description:** Bulk Update/Delete، Bulk Link Generation، Import/Export CSV و Excel با Preview/Validation/Progress/Error Report/Duplicate Policy، Export Job، ذخیره امن فایل موقت، Job Status/Cancel.
- **Dependencies:** LINK-L2-006, LINK-L2-008, D-04 package approval, LINK-L2-010
- **Existing Components:** `BackgroundService` pattern، `ConfigurationPortabilityService` (الگوی Import/Export)، L1 Bulk enable/disable
- **Acceptance Criteria:** Import با Preview/Validation و Error Report؛ Duplicate Policy مشخص؛ Tenant دیگر آسیب نبیند؛ Job قابل پیگیری/Cancel؛ Export بزرگ بدون Timeout؛ فایل موقت پاک‌سازی شود.
- **Security Requirements:** محدودیت حجم/ردیف/پارامترها؛ عدم ذخیره محتوای فایل در Log؛ Path Traversal/نام فایل امن؛ Sanitize خروجی؛ Authorization و Tenant Scope در هر Job؛ عدم اجرای فایل/فرمول.
- **Test Scenarios:** TC-45/47؛ Duplicate Policy؛ فایل ناقص/بزرگ/کدگذاری متفاوت؛ Cancel و دو Job هم‌زمان؛ IDهای Tenant دیگر؛ Job Restart.

### LINK-L2-010 — امنیت Bulk/Import/Export و Package Gate
- **Phase:** L2 | **Priority:** P0 | **Estimate:** 1d | **Status:** Completed — Bulk/Import/Export security + D-04 package gate/review
- **Description:** نهایی‌سازی محافظت‌های Spreadsheet/CSV/Excel و بسته‌های L2 (QRCoder/ZXing.Net/ClosedXML) شامل License/Security/Dependency/Version/.NET 10/Maintenance Review، تست‌ها و CI Scan.
- **Dependencies:** LINK-L2-008, LINK-L2-009, D-04
- **Existing Components:** `SECURITY_THREAT_MODEL.md` T-17/T-26، CI Dependency Scan
- **Acceptance Criteria:** بررسی مجوز/نسخه/وابستگی‌ها/نگهداشت مستند؛ Vulnerability Scan پاک؛ تست‌های Formula/Zip Bomb/UTF-8؛ Package Pin در `Directory.Packages.props`.
- **Security Requirements:** عدم استفاده از نسخه بدون نگهداشت؛ حداکثر Decompression؛ عدم فعال‌سازی Macro/External Link در Excel؛ Redaction.
- **Test Scenarios:** Payloadهای Formula/CSV Injection؛ Zip Bomb؛ CSV Encoding؛ Excel مخرب؛ Dependency Scan.

### LINK-L2-011 — Redis Integration، Cache و Distributed Rate Limiting
- **Phase:** L2 | **Priority:** P0 | **Estimate:** 3d | **Status:** Completed (automated; real Redis failover lab pending staging)
- **Description:** یکپارچگی Redis برای Cache اختیاری Snapshot/Policy، Distributed Rate Limiting و کنترل‌های توزیع‌شده (D-01)؛ Cache درون‌حافظه Immutable پیش‌فرض، Negative Cache کوتاه، Stampede Protection، Invalidation پس از Publish، Hit/Miss Metrics؛ Redis هرگز تنها منبع Hash/Snapshot/Usage حساس نیست. مسیر Redirect عادی همچنان بدون SQL/Redis اجباری برای لینک‌های عادی.
- **Dependencies:** LINK-L1-011, LINK-L2-004, D-01, `L2_DECISION_REVIEW.md`
- **Existing Components:** `TaraProxyConfigProvider`, `InMemoryLinkRateLimiter`, `RedisGatewayRateLimiter` pattern، `StackExchange.Redis`
- **Acceptance Criteria:** Distributed Rate Limit در چند Node هماهنگ و Fail-Closed/سیاست مصوب در خطای Redis؛ Cache Hit Ratio اندازه‌گیری؛ تغییر Destination/Disable پس از Publish بلافاصله اعمال؛ حساس‌ها Cache نشوند؛ Redis failover باعث Reuse لینک Single-Use نشود؛ Invalidation تعریف‌شده.
- **Security Requirements:** Cache Key شامل Host/Environment/Tenant/Version؛ عدم Cache پاسخ حساس؛ حافظه/TTL محدود؛ TLS/Auth/ACL Redis؛ Secret Store؛ No Redis/SQL mandatory در Redirect عادی؛ Resilience و Monitoring؛ عدم Decrement/Eviction مسبب Reuse.
- **Test Scenarios:** TC-44؛ قطع/بازگشت Redis؛ هم‌زمانی Stampede؛ Cache Poisoning؛ چند Node Rate Limit؛ Failover Redis با Single-Use؛ Invalidation روی Publish؛ Benchmark بار.

### LINK-L2-012 — Performance، Load/Stress و Soak L2
- **Phase:** L2 | **Priority:** P0 | **Estimate:** 3d | **Status:** In Progress — local L2 500 RPS regression passed (P95 4.75 ms, 0 errors/dropped); staging HTTPS load/soak pending LINK-OPS-008/009
- **Description:** آزمون‌های ثابت‌نرخ و Soak مطابق `MVP_OPERATIONAL_BACKLOG`/`PERFORMANCE_TEST_REPORT` برای کد L2 روی محیط مجاز/Staging؛ پروفایل‌سازی Allocation/Lookup/GC/ThreadPool/Kestrel/Redis/Queue؛ بهینه‌سازی فقط پس از شناسایی گلوگاه واقعی. آزمون‌های Production Release در مسیر `LINK-OPS-008/009` جدا می‌مانند.
- **Dependencies:** LINK-L2-011, LINK-L2-006, LINK-OPS-008 (برای شواهد Staging)
- **Existing Components:** `scripts/Run-TaraLinkL1RateTest.ps1`، `link-constant-rate-client.mjs`، `Run-TaraLinkL1Soak.ps1`، k6 در صورت فراهم بودن
- **Acceptance Criteria:** پروفایل‌های 100/500/1000/2000/5000 RPS با Warmup/Steady/Cooldown و ثبت CPU/RAM/GC/ThreadPool/Network/Queue/Error؛ تحلیل گلوگاه مستند؛ بدون Regression نسبت به Baseline MVP؛ عدم تغییر Kestrel/Runtime بدون شاهد گلوگاه.
- **Security Requirements:** محیط و داده آزمون جدا/بدون Secret؛ بار روی مقصدهای مجاز؛ عدم افشای Endpoint داخلی؛ Fail-Closed حفظ شود.
- **Test Scenarios:** TC-48/49؛ Analytics on/off؛ Redis/SQL/RabbitMQ failover؛ Publish حین بار؛ دو Node/HTTPS (در Staging)؛ Soak 24h (در مسیر عملیاتی).

### LINK-L2-013 — Security L2: Blocklist، Quarantine، Abuse Reporting و ضد Brute-Force
- **Phase:** L2 | **Priority:** P1 | **Estimate:** 2d | **Status:** Completed — Blocklist, quarantine, abuse reporting; brute-force protection
- **Description:** Blocklist دامنه/URL، Quarantine، گزارش Abuse عمومی/مدیریتی با Rate Limit، غیرفعال‌سازی فوری lینک با SLO اعمال، محافظت Brute-Force رمز/Slug و Alert؛ هماهنگ با Bot Detection.
- **Dependencies:** LINK-L1-020, LINK-L2-003, LINK-L2-018
- **Existing Components:** `LinkSecurity` module، Audit، Rate Limiter، `LinkFeatureGate`
- **Acceptance Criteria:** لینک Quarantined سرویس ندهد؛ Blocklist در Create/Update اعمال شود؛ Abuse در Audit ثبت و پاسخ‌دهنده غیرمجاز اطلاعات نگیرد؛ SLO اعمال مستند؛ Brute-Force محدود/قفل شود.
- **Security Requirements:** Abuse Report Rate Limit/کپچا اختیاری، عدم افشای نتیجه به گزارش‌دهنده غیرمجاز، Audit/Redaction، Permissionهای Admin/Abuse، عدم Bypass با Host جعلی.
- **Test Scenarios:** TC-24/29 (L2)؛ ثبت Abuse؛ Quarantine/Publish؛ Blocklist URL/Redirect؛ Brute-Force رمز؛ Spoofed IP/Host.

### LINK-L2-014 — Frontend L2
- **Phase:** L2 | **Priority:** P1 | **Estimate:** 3d | **Status:** Completed — L2 Vue UI + Moderation; real Playwright browser E2E passed (3/3; FA/EN/RTL/LTR/dark/light/responsive)
- **Description:** فرم‌های QR/کنترل‌های دسترسی/رمز/Single-Limited/Scheduled، صفحه Analytics کامل و گزارش‌ها، Import Wizard، Bulk UI، وضعیت Redis/Cache/Queue، Permission-Aware UI.
- **Dependencies:** LINK-L2-001..013, LINK-L2-017..019
- **Existing Components:** Wizard/Stepper، Charts، `TaraPagination`، Vue 3/Vuetify/i18n
- **Acceptance Criteria:** تمام جریان‌های L2 با Loading/Empty/Error/Toast/Validation؛ FA/EN/RTL/LTR/Dark/Light؛ Responsive؛ Permission UI + Backend؛ عدم نمایش Secret/Query حساس.
- **Security Requirements:** عدم نمایش/لاگ Hash/Secret، Permission-Aware Controls، XSS/HTML sanitization، عدم ذخیره اطلاعات حساس در Local Storage، E2E واقعی.
- **Test Scenarios:** TC-66؛ فرم‌های QR/Policy/Password/Usage/Schedule؛ Import Preview/Progress؛ گزارش/Export؛ Viewer Denied؛ چهار حالت UI.

### LINK-L2-015 — Automated Tests L2
- **Phase:** L2 | **Priority:** P0 | **Estimate:** 3d | **Status:** Completed — automated tests + real L2 browser E2E (3/3); multi-node resolver/security re-review passed
- **Description:** تست‌های خودکار L2 شامل Unit/Integration/Concurrency/Failover/Security/QR Decode/Password/Usage/Import-Export/Analytics/Retention/Regression؛ استفاده از ZXing.Net در تست در صورت تأیید D-04.
- **Dependencies:** LINK-L2-001..014, LINK-L2-017..019, LINK-L2-010
- **Existing Components:** L1 تست‌ها، LocalDB/SQL Lab، Redis/RabbitMQ Lab در صورت وجود
- **Acceptance Criteria:** پوشش TCهای L2 و ACهای مربوط؛ تست‌های Concurrency/Failover قطعی و قابل تکرار؛ تست‌های امنیتی و Privacy؛ گزارش واقعی بدون ادعای آزمون اجرانشده.
- **Security Requirements:** Fixture/Logs بدون Secret؛ تست SSRF/Formula Injection/Tenant Isolation/Header Spoofing؛ عدم وابستگی تست به Production.
- **Test Scenarios:** TC-35..49, 67؛ Single-Use concurrent؛ Redis down؛ RabbitMQ down/DLQ؛ Password brute-force؛ Retention boundary؛ QR decode؛ Formula/CSV.

### LINK-L2-016 — L2 Acceptance، Security Review و Phase Report
- **Phase:** L2 | **Priority:** P0 | **Estimate:** 1.5d | **Status:** In Progress — L2 Development Gate passed (E2E 3/3, security re-review); staging/operational evidence pending
- **Description:** Regression کامل MVP + L2، Security Review، Load/Soak نهایی (هماهنگ با Operational Track)، مستندسازی، ADRها، Phase Report و تصمیم L3؛ هیچ قابلیت L3/L4 در این آیتم پیاده نشود.
- **Dependencies:** LINK-L2-015, Git Checkpoint MVP, تأیید شروع L2
- **Existing Components:** قالب گزارش فاز، `MVP_RELEASE_CHECKLIST`، `MVP_OPERATIONAL_BACKLOG`
- **Acceptance Criteria:** ACهای L2 قابل اثبات؛ هیچ Regression حل‌نشده؛ Security Sign-off؛ Feature Flagها پیش‌فرض خاموش؛ Rollback مستند؛ Operational Evidenceهای Staging به LINK-OPS ارجاع داده شود.
- **Security Requirements:** Sign-off امنیتی پیش از فعال‌سازی؛ بررسی Residual Risks؛ عدم ادغام L2 ناتمام در نسخه MVP.
- **Test Scenarios:** اجرای ACهای L2؛ Regression کامل؛ Security/Load/Soak طبق برنامه.

### LINK-L2-017 — Scheduled Links (زمان‌بندی شروع/پایان)
- **Phase:** L2 | **Priority:** P1 | **Estimate:** 1.5d | **Status:** Completed — Scheduled links + advanced expiration UI/API/resolver tests
- **Description:** زمان‌بندی شروع/پایان لینک (UTC و نمایش Timezone)، اعتبارسنجی بازه، اعمال در Snapshot/Resolver، رابط UI/API و Publish detection؛ تفکیک از `ValidFromUtc/ValidUntilUtc` موجود یا گسترش سازگار آن.
- **Dependencies:** LINK-L1-006, LINK-L1-010, LINK-L2-005
- **Existing Components:** `ValidFromUtc/ValidUntilUtc` L1، `LinkResolverMiddleware`، Publish/Snapshot
- **Acceptance Criteria:** قبل از شروع/بعد از پایان طبق سیاست 404/410 سرو شود؛ تغییر زمان‌بندی نیازمند Publish طبق مدل Snapshot باشد؛ Timezone/DST/UTC درست؛ بازه معکوس رد شود؛ Audit/UI.
- **Security Requirements:** عدم اتکا به ساعت مرورگر/کاربر؛ UTC سرور/Node سازگار؛ Tenant/Environment Isolation؛ Fail-Closed برای زمان نامعتبر؛ Permission Update.
- **Test Scenarios:** قبل/در/بعد بازه؛ مرز دقیق ثانیه/روز؛ DST/Timezone نمایش؛ ValidFrom>Until؛ Publish/Rollback؛ Unauthorized.

### LINK-L2-018 — Bot Detection، Device Analytics و GeoIP اختیاری
- **Phase:** L2 | **Priority:** P1 | **Estimate:** 2.5d | **Status:** Completed — Bot/device/browser/OS analytics + offline GeoIP (approved source required)
- **Description:** تشخیص Bot (UA/رفتار/الگوهای امن)، Analytics دستگاه/مرورگر/OS، GeoIP **فقط در صورت وجود منبع معتبر و آفلاین/مجاز**؛ طبقه‌بندی تقریبی و برچسب‌گذاری، Fail-Safe برای ناشناخته؛ عدم تصمیم امنیتی قطعی صرفاً بر پایه UA/Geo.
- **Dependencies:** LINK-L2-007, D-01/Data policy, تأیید منبع GeoIP (در صورت استفاده)؛ `TRUSTED_PROXY_GUIDE`
- **Existing Components:** `LinkClickEventDto` (IsBot/UA), Resolver Analytics pipeline، Trusted Proxy client IP
- **Acceptance Criteria:** Bot/Device/Geo تقریبی در Analytics با روش مستند؛ GeoIP اختیاری با دیسک/منبع مجاز و بدون ارسال IP به سرویس آنلاین؛ ناشناخته‌ها امن برچسب خورند؛ عدم شکست Redirect در نبود GeoIP/دیتابیس؛ متریک/گزارش.
- **Security Requirements:** عدم ذخیره IP خام/Geo حساس بیش از نیاز؛ Privacy/Retention؛ عدم Trust به Header غیرمعتبر؛ GeoIP فقط منبع تأییدشده با لایسنس؛ Bot Detection نباید به Bypass منجر شود؛ Fail-Closed سیاست‌های امنیتی.
- **Test Scenarios:** UAهای Bot/انسان/ناشناخته؛ Device/Browser/OS dimensions؛ GeoIP موجود/غایب/خراب؛ Proxy معتبر/جعلی؛ Tenant isolation؛ Retention/حذف داده.

### LINK-L2-019 — Analytics Retention و Data Lifecycle (D-10)
- **Phase:** L2 | **Priority:** P0 | **Estimate:** 2d | **Status:** Completed — Retention defaults 90d raw / 24mo aggregates + cleanup/rollup
- **Description:** سیاست پیش‌فرض Raw Click Events = 90 روز و Aggregated Statistics = 24 ماه (قابل تنظیم و قابل تطبیق با حریم خصوصی)؛ Cleanup Job دسته‌ای، Index Strategy، Rollup پیش از Purge و مدیریت رشد پایگاه داده/Backup.
- **Dependencies:** LINK-L2-007, D-10, LINK-OPS-002 (SQL واقعی)
- **Existing Components:** `LinkAnalyticsRetentionHostedService` (L1)، `LinkClickEvents`، `LinkDailyStatistics`/`LinkHourlyStatistics`
- **Acceptance Criteria:** داده قدیمی‌تر از Retention خام حذف/تجمیع شود و داده جدید حفظ؛ Rollup قبل از Purge کامل؛ Job Idempotent/Restartable و قابل پایش؛ مقادیر قابل تنظیم با Validation؛ Tenant/Environment Scope؛ برآورد رشد DB و Backup/Restore.
- **Security Requirements:** عدم حذف داده Tenant دیگر؛ داده حساس/Secret در Log نباشد؛ حذف دسته‌ای بدون Lock Escalation؛ Audit؛ Privacy/Legal Hold/Export در صورت سیاست سازمان.
- **Test Scenarios:** مرز 90 روز/24 ماه؛ Job restart؛ Idempotency؛ Rollup در برابر Raw؛ Tenant Isolation؛ Config نامعتبر؛ رشد DB/Index در بار.

---

## L3 — Smart Link Routing

### LINK-L3-001 — مدل و API چند مقصد (Destination Management)
- **Phase:** L3 | **Priority:** P0 | **Estimate:** 2.5d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** CRUD مقصدها (Primary/Secondary/Fallback، Priority، Weight، Enabled، Schedule، HealthPolicy)، اعتبارسنجی وزن/اولویت، Unique Primary، ETag، Audit.
- **Dependencies:** LINK-L2-016
- **Existing Components:** `LinkDestinations` (L1 schema)، `ClusterService` (الگوی Validation)
- **Acceptance Criteria:** چند مقصد سالم؛ Primary یکتا؛ وزن/اولویت معتبر؛ Tenant Isolation.
- **Test Scenarios:** ورودی نامعتبر وزن/اولویت؛ حذف مقصد Primary؛ Tenant دیگر.
- **Security Considerations:** همان URL Validation/SSRF Policy؛ DTO Whitelist؛ Audit.

### LINK-L3-002 — مدل و API قوانین مسیریابی (Declarative)
- **Phase:** L3 | **Priority:** P0 | **Estimate:** 2.5d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** CRUD قوانین با Condition JSON (AND/OR/NOT/Group)، فیلدها/عملگرهای Whitelist، Priority/Enabled/Start/End/Target Destination، Validation و نسخه‌بندی Rule.
- **Dependencies:** LINK-L3-001
- **Existing Components:** `LinkRoutingRules`/`LinkRuleConditions` (L1 schema)
- **Acceptance Criteria:** Rule نامعتبر رد می‌شود؛ Priority قطعی؛ بدون اجرای کد؛ Tenant Isolation.
- **Test Scenarios:** ASTهای پیچیده؛ فیلد/عملگر غیرمجاز؛ Rule تکراری؛ زمان‌بندی.
- **Security Considerations:** عدم Dynamic Expression؛ محدودیت عمق/طول AST؛ عدم Header حساس به‌عنوان شرط آزاد.

### LINK-L3-003 — کامپایلر Rule و Evaluator در Data Plane
- **Phase:** L3 | **Priority:** P0 | **Estimate:** 3d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** کامپایل Rule/Destination/Experiment به Snapshot؛ Evaluator Declarative با ترتیب Deterministic، AND/OR/NOT، عملگرها، بدون Allocation غیرضروری؛ الگوریتم‌های Priority/Weighted Random/WRR/Stable Hash/Percentage/Time/Manual.
- **Dependencies:** LINK-L3-002, LINK-L1-010
- **Existing Components:** `TARA.LinkResolver`، `TARA.Balancing` (الگوهای Weighted/Consistent Hash، نه استفاده مستقیم)
- **Acceptance Criteria:** AC-L3-01, 02, 03, 13؛ Determinism و توزیع آماری.
- **Test Scenarios:** TC-50, 51, 52؛ Tie-break؛ وزن صفر؛ همه Ruleها خاموش.
- **Security Considerations:** Parser/Eval محدود؛ عدم ReDoS؛ Header فقط Allowlist؛ عدم Trust مطلق به Header/Query برای دسترسی.

### LINK-L3-004 — Rule Simulator و Preview
- **Phase:** L3 | **Priority:** P1 | **Estimate:** 1.5d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** Endpoint شبیه‌سازی با ورودی Mock (Country/UA/IP/Query/Time) و خروجی Rule/Destination انتخاب‌شده + Trace تصمیم؛ Preview در UI.
- **Dependencies:** LINK-L3-003
- **Existing Components:** `LinkResolveContext` مشترک
- **Acceptance Criteria:** نتیجه Simulator با اجرای واقعی برای ورودی یکسان مطابقت دارد؛ Trace بدون افشای اطلاعات حساس.
- **Test Scenarios:** TC-53؛ ورودی‌های مرزی؛ Rule غیرفعال.
- **Security Considerations:** Permission `links.routing.view`؛ ورودی Mock نامعتبر رد؛ Rate Limit.

### LINK-L3-005 — A/B Experiments و Conversion Event
- **Phase:** L3 | **Priority:** P0 | **Estimate:** 3d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** CRUD Experiment/Variant، Start/Pause/Complete/Rollback، تخصیص پایدار با Hash VisitorKey، گزارش Variant، Endpoint Conversion Event با Scope/اعتبار، عدم محاسبه Conversion از کلیک.
- **Dependencies:** LINK-L3-003
- **Existing Components:** `LinkExperiments`, `LinkExperimentVariants`, `LinkExperimentAssignments` (L1 schema)، Analytics
- **Acceptance Criteria:** AC-L3-10؛ تخصیص پایدار؛ کلیک ≠ Conversion؛ Rollback.
- **Test Scenarios:** TC-56؛ وزن نامعتبر؛ توقف/شروع مجدد؛ Conversion تکراری (Idempotent).
- **Security Considerations:** Visitor Assignment با Hash/Privacy؛ Conversion Endpoint Auth؛ Tenant Isolation.

### LINK-L3-006 — Health Check مقصد (بازاستفاده از الگوی TARA.Health)
- **Phase:** L3 | **Priority:** P0 | **Estimate:** 3d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** Active/Passive Health برای LinkDestination با Interval/Timeout/Threshold/Cooldown، Probe Worker (در Node یا Control Plane طبق تصمیم معماری)، SSRF/DNS Rebinding Guard، ثبت `LinkDestinationHealth`/History، پیش‌فرض غیرفعال برای مقصد خارجی.
- **Dependencies:** LINK-L3-001
- **Existing Components:** `TARA.Health` (Probe/Circuit/Outlier)، `NodeAgentHostedService`، `NodeDestinationHealthRecord`
- **Acceptance Criteria:** AC-L3-04, 05, 06, 12؛ مقصد ناسالم حذف؛ بازیابی کنترل‌شده؛ SSRF مسدود.
- **Test Scenarios:** TC-54, 55؛ Timeout/5xx؛ DNS Rebinding؛ Loopback/Metadata؛ Cooldown.
- **Security Considerations:** Connect-time IP Validation؛ عدم Follow Redirect بیش از حد؛ Response Size Limit؛ Policy صریح.

### LINK-L3-007 — Failover، Fallback و وضعیت همه ناسالم
- **Phase:** L3 | **Priority:** P0 | **Estimate:** 1.5d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** حذف مقصد ناسالم از انتخاب، Fallback Destination، رفتار 503 در نبود مقصد سالم، Passive Health محافظه‌کارانه (عدم نتیجه‌گیری از موفقیت Redirect)، Eventهای Unhealthy/Recovered.
- **Dependencies:** LINK-L3-006
- **Existing Components:** Outbox، `TaraHealthyOnlyDestinationsPolicy` (الگوی Fail Closed)
- **Acceptance Criteria:** AC-L3-04, 05, 12؛ Rollback/Recovery؛ رویدادها.
- **Test Scenarios:** TC-54؛ همه ناسالم+Fallback؛ همه ناسالم بدون Fallback → 503.
- **Security Considerations:** Fail Closed؛ عدم ارسال کاربر به مقصد ناسالم؛ Audit تغییر وضعیت.

### LINK-L3-008 — Snapshot Routing، Publish/Rollback و History
- **Phase:** L3 | **Priority:** P0 | **Estimate:** 1.5d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** کامپایل Destination/Rule/Experiment/Health به `links.json`، Validation تعارض/چرخه، Publish/Rollback بدون توقف سرویس، Routing History.
- **Dependencies:** LINK-L3-003, LINK-L3-007
- **Existing Components:** `LinkSnapshotCompiler`, `SnapshotPublishService`, `PublishController`
- **Acceptance Criteria:** AC-L3-07, 08, 09؛ تغییر Rule بدون Downtime؛ Rollback موفق.
- **Test Scenarios:** TC-57؛ Rule چرخه‌ای؛ Snapshot ناسازگار؛ Rollback.
- **Security Considerations:** عدم ورود Secret؛ Checksum؛ Approval/Snapshot امن.

### LINK-L3-009 — API و گزارش‌های Routing/Experiment
- **Phase:** L3 | **Priority:** P1 | **Estimate:** 1.5d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** API Routing Analytics/History/Experiment Report؛ فیلتر بازه/مقصد/Variant؛ خروجی گزارش.
- **Dependencies:** LINK-L3-005, LINK-L3-007
- **Existing Components:** Analytics Rollup، `AnalyticsController` (الگو)
- **Acceptance Criteria:** گزارش‌ها با داده آزمون تطبیق؛ Tenant Isolation.
- **Test Scenarios:** فیلتر Variant؛ بازه خالی؛ Export (در صورت وجود).
- **Security Considerations:** Permission analytics؛ عدم افشای Visitor خام.

### LINK-L3-010 — Frontend L3
- **Phase:** L3 | **Priority:** P1 | **Estimate:** 3.5d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** صفحات Smart Links، Destination Management، Routing Rules، Rule Builder (AND/OR/NOT/Group)، Rule Simulator، Experiments، Destination Health، Routing Analytics/History.
- **Dependencies:** LINK-L3-001..009
- **Existing Components:** Vuetify Forms/Dialogs/Stepper، Charts، `TaraPagination`
- **Acceptance Criteria:** AC-L3-11؛ FA/EN/RTL/LTR/Dark/Light؛ Validation و UX واضح.
- **Test Scenarios:** TC-66؛ ساخت Rule پیچیده؛ Simulator؛ Experiment Lifecycle.
- **Security Considerations:** نمایش URL با `dir=ltr`؛ عدم XSS؛ Permission UI.

### LINK-L3-011 — Observability و Alert مقصد/مسیریابی
- **Phase:** L3 | **Priority:** P1 | **Estimate:** 1d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** متریک `tara_link_destination_health` و رویدادهای Alert، Integration با Outbox/RASA/SLA موجود، Dashboard Health.
- **Dependencies:** LINK-L3-007
- **Existing Components:** `TaraMeters`, `TaraHealthMetricsPublisher`, `Outbox`
- **Acceptance Criteria:** متریک/Alert در تغییر وضعیت؛ بدون Label پرکاردینالیتی.
- **Test Scenarios:** Unhealthy→Recovered؛ Alert Dedup/Cooldown.
- **Security Considerations:** عدم جزئیات حساس در Alert عمومی.

### LINK-L3-012 — امنیت L3 و تست‌های SSRF/Tenant/Access
- **Phase:** L3 | **Priority:** P0 | **Estimate:** 1.5d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** تست‌های SSRF/DNS Rebinding/Rule Injection/Tenant Isolation روی Rule/Destination/Experiment/Health؛ Hardening.
- **Dependencies:** LINK-L3-001..007
- **Existing Components:** `SECURITY_THREAT_MODEL.md`
- **Acceptance Criteria:** همه تست‌های امنیتی L3 موفق؛ یافته Critical/High باز نباشد.
- **Test Scenarios:** TC-55؛ Rule با Header جعلی؛ دسترسی بین Tenant.
- **Security Considerations:** بازبینی امنیتی قبل از L4.

### LINK-L3-013 — تست‌های خودکار L3
- **Phase:** L3 | **Priority:** P0 | **Estimate:** 2d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** Unit/Statistical/Integration/Failover/Rollback/Security for L3.
- **Dependencies:** LINK-L3-001..012
- **Existing Components:** تست‌های L2
- **Acceptance Criteria:** TCهای L3 پوشش؛ گزارش واقعی.
- **Test Scenarios:** TC-50..57, 67.
- **Security Considerations:** Fixture بدون Secret؛ تست Deterministic.

### LINK-L3-014 — پذیرش L3 و گزارش فاز
- **Phase:** L3 | **Priority:** P0 | **Estimate:** 1d | **Status:** Done (L3 Development; staging evidence pending where applicable)
- **Description:** Regression، Security Review، گزارش فاز و آمادگی L4.
- **Dependencies:** LINK-L3-013
- **Existing Components:** قالب گزارش فاز
- **Acceptance Criteria:** AC-L3-01..14 قابل اثبات.
- **Test Scenarios:** اجرای ACهای L3.
- **Security Considerations:** Sign-off امنیتی.

---

## L4 — Enterprise Link Platform

### LINK-L4-001 — Tenant Policies و Quotas (API و Model)
- **Phase:** L4 | **Priority:** P0 | **Estimate:** 2.5d | **Status:** Done (Implemented / Automatically Tested / Locally Validated)
- **Description:** تکمیل `LinkTenantPolicies`، CRUD سیاست‌ها، Default Domain/Expiry، ServiceEnabled، Quotaها، Blocklist/Allowlist، Retention per Tenant.
- **Dependencies:** LINK-L3-014
- **Existing Components:** `TenantRecord`, `GatewayAdminService`, `LinkTenantPolicies` (L1 schema)
- **Acceptance Criteria:** AC-L4-01, 09؛ سیاست در Create/Resolver/API اعمال می‌شود؛ Tenant Isolation.
- **Test Scenarios:** تغییر Default؛ ServiceEnabled=false؛ Quota صفر؛ دسترسی Tenant دیگر.
- **Security Considerations:** Permission `links.tenants.manage`؛ عدم اعتماد به Tenant Header؛ Audit.

### LINK-L4-002 — اجرای اتمیک Quota و گزارش مصرف
- **Phase:** L4 | **Priority:** P0 | **Estimate:** 2.5d | **Status:** Done (Implemented / Automatically Tested; multi-node quota enforcement Pending)
- **Description:** شمارنده اتمیک Quota (لینک کل، ساخت در دقیقه، API، Analytics)، پاسخ 409/429 با Retry-After، گزارش مصرف per Tenant، رویداد `quota_exceeded`.
- **Dependencies:** LINK-L4-001, LINK-L2-004
- **Existing Components:** Redis Lua pattern، Rate Limiter، Outbox
- **Acceptance Criteria:** AC-L4-02؛ در هم‌زمانی دقیق؛ گزارش مصرف درست.
- **Test Scenarios:** TC-58؛ درخواست هم‌زمان؛ قطع Redis سیاست Fail-Closed.
- **Security Considerations:** عدم Bypass با چند Consumer؛ شمارنده مشترک؛ Audit.

### LINK-L4-003 — Event Envelope، Outbox توسعه‌یافته و Inbox
- **Phase:** L4 | **Priority:** P0 | **Estimate:** 2.5d | **Status:** Done (Implemented / Automatically Tested; real RabbitMQ publish Pending)
- **Description:** پیاده‌سازی Envelope استاندارد `tara.link.*`، ثبت در Outbox در Transaction، Dispatcher با Retry/Backoff، Inbox/Dedup پایدار، DLQ برای Consumer، Event Catalog.
- **Dependencies:** LINK-L4-001
- **Existing Components:** `OutboxWriter`, `OutboxDispatcherHostedService`, `RabbitMqIntegrationBroker`, `IntegrationContracts`
- **Acceptance Criteria:** AC-L4-04؛ همه رویدادها با فیلدهای الزامی؛ Idempotent؛ بدون Secret.
- **Test Scenarios:** TC-60؛ Event تکراری؛ Broker قطع/بازگشت؛ DLQ.
- **Security Considerations:** Payload حداقلی؛ امضای Webhook جدا؛ Auth Broker.

### LINK-L4-004 — Webhook Subscription/Delivery
- **Phase:** L4 | **Priority:** P0 | **Estimate:** 3.5d | **Status:** Done (Implemented / Automatically Tested / Locally Validated loopback; external/staging Pending)
- **Description:** CRUD Subscription، انتخاب Event، Secret امن، Delivery با HMAC/Timestamp/Replay، Retry/Backoff، DLQ، History، Manual Retry، Test Webhook، Rate/Concurrency Limit.
- **Dependencies:** LINK-L4-003
- **Existing Components:** `SlaWebhookDelivery` (الگوی Delivery)، `HttpClientFactory`، Background Jobs
- **Acceptance Criteria:** AC-L4-05؛ Replay رد؛ Retry/DLQ/UI؛ Audit.
- **Test Scenarios:** TC-61، 55؛ امضای غلط؛ Timeout/5xx؛ Retry دستی.
- **Security Considerations:** SSRF Guard/DNS Rebinding، Secret فقط یک‌بار، HMAC Constant-Time، عدم Follow Redirect ناامن.

### LINK-L4-005 — API Consumer Management (Scope/Key/Rotation/Revoke)
- **Phase:** L4 | **Priority:** P0 | **Estimate:** 3d | **Status:** Done (Implemented / Automatically Tested / Locally Validated)
- **Description:** ثبت Consumer، Scopeها، API Key/OAuth، Rotation/Overlap، Expiry، IP Restriction، Revoke فوری، Quota/Usage Report، Audit؛ Authentication Handler برای Management API.
- **Dependencies:** LINK-L4-001
- **Existing Components:** `GatewayApiKeys`, `GatewayApiKeyHasher`, `JwtTokenService`, `TaraAuthExtensions`
- **Acceptance Criteria:** AC-L4-03, 11؛ Scope-only دسترسی؛ Revoke فوری؛ Audit.
- **Test Scenarios:** TC-62؛ کلید منقضی/باطل؛ Scope دیگر؛ Rotation؛ IP خارج محدوده.
- **Security Considerations:** Hash کلید، Salt، عدم نمایش مجدد، Constant-Time Compare، JWT/TLS.

### LINK-L4-006 — Campaign Management و UTM
- **Phase:** L4 | **Priority:** P1 | **Estimate:** 2d | **Status:** Done (Implemented / Automatically Tested / Locally Validated)
- **Description:** CRUD Campaign، Owner، UTM Generator، اتصال لینک‌ها، Start/End، Campaign Analytics/Compare/Export/Scheduled Report، اعلان RASA در صورت وجود.
- **Dependencies:** LINK-L4-003, LINK-L4-004
- **Existing Components:** `LinkCampaigns` (L1 schema)، Analytics
- **Acceptance Criteria:** AC-L4-10؛ UTM صحیح؛ مقایسه/Export؛ Scheduled Report.
- **Test Scenarios:** TC-63؛ بازه زمانی؛ Tenant دیگر؛ اعلان Mock.
- **Security Considerations:** Permission campaigns؛ عدم ثبت Query حساس؛ Tenant Isolation.

### LINK-L4-007 — Integration Contracts و Mock (RASA/JAM/LMS/TMS/RAAVI/CDN)
- **Phase:** L4 | **Priority:** P1 | **Estimate:** 2d | **Status:** Partial (RASA port + test double Implemented/Tested; JAM/LMS/TMS/RAAVI/CDN Pending)
- **Description:** نهایی‌سازی قرارداد REST/SDK نازک، Mock/Stub، تست‌های Contract، نمونه استفاده برای هر سامانه؛ ثبت صریح وضعیت Mocked/Verified.
- **Dependencies:** LINK-L4-003
- **Existing Components:** `INTEGRATION_GUIDE.md`, `IntegrationsController` (الگو)
- **Acceptance Criteria:** AC-L4-12؛ Mock کار می‌کند؛ مستندات SDK؛ بدون ادعای Completed برای اتصال آزمون‌نشده.
- **Test Scenarios:** TC-65؛ Contract Test؛ عدم وابستگی اجباری.
- **Security Considerations:** Timeout/Circuit Breaker در SDK؛ عدم ذخیره Secret در Mock.

### LINK-L4-008 — RASA Integration (واقعی یا Pending)
- **Phase:** L4 | **Priority:** P0 | **Estimate:** 2.5d | **Status:** Pending (RASA adapter + test double Implemented/Tested; real RASA delivery Pending)
- **Description:** پیاده‌سازی Adapter/Endpoint ایجاد لینک با `externalRefs` (NotificationId/MessageId/CampaignId)، رویداد کلیک/گزارش، تاریخ اعتبار؛ آزمون E2E با RASA در صورت دسترسی.
- **Dependencies:** LINK-L4-005, LINK-L4-007
- **Existing Components:** `IntegrationContracts`، Outbox
- **Acceptance Criteria:** AC-L4-06؛ اگر RASA در دسترس نبود، Mock + قرارداد Completed و اتصال واقعی Pending.
- **Test Scenarios:** TC-64 (در صورت دسترسی)، 65؛ قطع TARA Link و ارسال پیام.
- **Security Considerations:** Scope محدود، عدم قرار دادن Token در URL، Audit.

### LINK-L4-009 — RAAVI/CDN و لینک‌های اشتراک‌گذاری
- **Phase:** L4 | **Priority:** P1 | **Estimate:** 2d | **Status:** Pending (not implemented in this phase)
- **Description:** پشتیبانی لینک زمان‌دار/محدود برای اشتراک‌گذاری محتوا، اتصال به Authorization مقصد/Signed URL، مستندسازی عدم دور زدن AuthZ، نمونه و تست.
- **Dependencies:** LINK-L3-005, LINK-L4-007
- **Existing Components:** Access Policies L2، Campaign
- **Acceptance Criteria:** AC-L4-13؛ لینک کوتاه بدون AuthZ مقصد کار نمی‌کند؛ مستندات.
- **Test Scenarios:** لینک Download خصوصی بدون AuthZ؛ انقضای هم‌زمان.
- **Security Considerations:** هشدار عدم استفاده از Signed URL طولانی در مقصد؛ Audit؛ عدم ذخیره توکن در Analytics.

### LINK-L4-010 — JAM/LMS/TMS Integration Samples
- **Phase:** L4 | **Priority:** P1 | **Estimate:** 1.5d | **Status:** Pending (not implemented in this phase)
- **Description:** قرارداد و Sample برای ثبت‌نام، کلاس، دوره، آزمون، فرم و اطلاع‌رسانی؛ اتصال به Category/Campaign؛ Mock و در صورت دسترسی E2E.
- **Dependencies:** LINK-L4-007
- **Existing Components:** API L1/L2
- **Acceptance Criteria:** AC-L4-12؛ نمونه‌ها مستند؛ وضعیت هر سامانه شفاف.
- **Test Scenarios:** Mock سناریوهای LMS/TMS/JAM؛ ایجاد لینک با دسته/کمپین.
- **Security Considerations:** عدم ثبت PII/Token در Query؛ Permission.

### LINK-L4-011 — Frontend L4
- **Phase:** L4 | **Priority:** P1 | **Estimate:** 3.5d | **Status:** Done (Implemented / Locally Validated via Playwright E2E)
- **Description:** صفحات Campaigns، Integrations (API Consumers/Webhooks/Events)، Tenant Policies/Quotas، Security Policies/Blocklist/Abuse، History/Audit فیلترشده، Scheduled Reports.
- **Dependencies:** LINK-L4-001..010
- **Existing Components:** Components/Charts/Tables موجود
- **Acceptance Criteria:** AC-L4-09..11 UI؛ Permission/Flag Aware؛ FA/EN/RTL/LTR/Dark/Light.
- **Test Scenarios:** TC-66؛ مدیریت Scope/Webhook؛ گزارش مصرف.
- **Security Considerations:** نمایش Secret فقط یک‌بار؛ عدم نمایش Payload حساس؛ Permission Backend.

### LINK-L4-012 — Tenant Usage Reports و Service Status
- **Phase:** L4 | **Priority:** P1 | **Estimate:** 1.5d | **Status:** Done (Implemented / Automatically Tested / Locally Validated)
- **Description:** گزارش مصرف تفکیکی Tenant (لینک، API، Analytics، Quota)، وضعیت سرویس Link هر Tenant، Export.
- **Dependencies:** LINK-L4-002, LINK-L4-011
- **Existing Components:** Analytics/Redis counters
- **Acceptance Criteria:** AC-L4-07؛ تطابق با داده آزمون؛ Isolation.
- **Test Scenarios:** دو Tenant؛ Quota close؛ Export.
- **Security Considerations:** Tenant Scope اجباری؛ عدم افشای مصرف Tenant دیگر به Operator.

### LINK-L4-013 — امنیت L4 و تست‌های جامع
- **Phase:** L4 | **Priority:** P0 | **Estimate:** 2.5d | **Status:** Done (Implemented / Automatically Tested; independent security sign-off Pending)
- **Description:** تست‌های Webhook Replay/SSRF، API Key Lifecycle، Quota Concurrency، Event Contract، Tenant Isolation، Regression امنیتی.
- **Dependencies:** LINK-L4-001..012
- **Existing Components:** `SECURITY_THREAT_MODEL.md`
- **Acceptance Criteria:** AC-L4-01..14 امنیتی؛ یافته Critical/High باز نباشد.
- **Test Scenarios:** TC-55, 58..62.
- **Security Considerations:** عدم Fixture Secret واقعی؛ Redaction.

### LINK-L4-014 — Observability/PRTG/Runbook L4 و DR
- **Phase:** L4 | **Priority:** P1 | **Estimate:** 1.5d | **Status:** Partial (L4 hooks/docs; PRTG/DR/backup-restore/rotation drills Pending)
- **Description:** تکمیل متریک‌ها/Alertها/PRTG، Runbook Webhook/Queue/Tenant Quota، تست Backup/Restore/DR، Graceful Shutdown و Rolling Upgrade مستند.
- **Dependencies:** LINK-L4-013
- **Existing Components:** `docs/Development/P2-*`، `deployment/WindowsService/*`، Telemetry
- **Acceptance Criteria:** AC-L4-08, 14؛ Runbook آزموده؛ متریک‌ها مستند.
- **Test Scenarios:** Chaos SQL/Redis/RabbitMQ/Control Plane؛ Rolling Upgrade؛ Backup/Restore.
- **Security Considerations:** عدم جزئیات حساس در Health/Alerts؛ ACL.

### LINK-L4-015 — پذیرش L4، E2E واقعی و گزارش نهایی
- **Phase:** L4 | **Priority:** P0 | **Estimate:** 1.5d | **Status:** Done (local verification; staging/load/soak Pending)
- **Description:** Regression کامل، Load/Soak نهایی، Security Review، E2E با سامانه واقعی در دسترس، گزارش پایان فاز و Release Readiness.
- **Dependencies:** LINK-L4-014
- **Existing Components:** قالب گزارش فاز
- **Acceptance Criteria:** AC-L4-01..14 قابل اثبات؛ موارد Pending صریح ثبت شوند.
- **Test Scenarios:** اجرای همه ACهای L4 و Regression TARA.
- **Security Considerations:** Sign-off امنیتی قبل از فعال‌سازی Production.

---

## قواعد به‌روزرسانی Backlog

- وضعیت‌ها: `Not Started`, `In Progress`, `Blocked`, `Review`, `Done`, `Pending Approval`.
- هر آیتم در Commit/PR باید شناسه `LINK-...`، فایل‌های تغییریافته، تست‌های اجراشده و نتیجه واقعی را ثبت کند.
- آیتم بدون تست/شواهد `Done` نمی‌شود؛ تصمیم جدید معماری نیازمند ADR است.

## به‌روزرسانی وضعیت L1 (2026-12-27)

| Work Item | وضعیت | توضیح کوتاه / شاهد |
| --- | --- | --- |
| LINK-L1-001 | Done | Flagها، اسکلت، پروژه `TARA.LinkResolver` |
| LINK-L1-002 | Done | Migration `P10_LinkManagement` (Schema `links`) |
| LINK-L1-003 | Done | `TARA.Common/Links` + تست‌های Unit |
| LINK-L1-004 | Done | API و سرویس دامنه‌ها + تست‌ها |
| LINK-L1-005 | Done | تأیید TXT (Fake Resolver Test) و AdminApproval + متادیتای TLS |
| LINK-L1-006 | Done | CRUD/Slug/Idempotency/Concurrency/List + تست‌ها |
| LINK-L1-007 | Done | Lifecycle/Bulk/Delete/Restore/Purge/Duplicate + تست‌ها (Restore/Purge/Duplicate UI Pending) |
| LINK-L1-008 | Done | Category/Tag API + صفحات UI |
| LINK-L1-009 | Done | Query Policy/URL Rules مشترک + تست‌ها |
| LINK-L1-010 | Done | Snapshot Compiler/Writer، Publish/Rollback، تعارض Host |
| LINK-L1-011 | Done | کتابخانه Resolver، Provider/Watcher/Checksum، Middleware |
| LINK-L1-012 | Done | Redirect/Status/Error Pages/CSP/FA-EN |
| LINK-L1-013 | Done | Event Sink/Dispatcher/Ingestion/Dedup/Summary/Retention (HTTP Ingestion؛ RabbitMQ برای L2) |
| LINK-L1-014 | Done | Permission Claim/Policy/Tenant Scope/Redaction + تست‌ها |
| LINK-L1-015 | Done | منوی Link Permission/Flag-Aware + i18n |
| LINK-L1-016 | Done (Build) | صفحات MVP پیاده شد؛ E2E مرورگر Pending |
| LINK-L1-017 | جزئی | Metrics `TARA.Link` + `/health/details`؛ مستند PRTG نهایی و تست برداشت متریک Pending |
| LINK-L1-018 | جزئی | Config Sandbox و مستندات به‌روز؛ اسکریپت Binding دامنه/گواهی در Installer اضافه نشد |
| LINK-L1-019 | Done (خودکار) | Unit 141/141، Proxy 7/8 (1 Skip موجود)، Poc 3/5 (2 Skip موجود)؛ E2E/Load اختصاصی Pending |
| LINK-L1-020 | جزئی | Regression موفق و گزارش L1 ثبت شد؛ Performance Smoke/گواهی E2E Pending |

جزئیات در `PHASE_L1_REPORT.md`.

## L1.1 Hardening Work Items (2026-12-27)

Prior item IDs (`LINK-L1-001..020`) are unchanged. New L1.1 items use `LINK-L1-HARDEN-*` IDs.

| Work Item | Status | Description / Evidence |
| --- | --- | --- |
| LINK-L1-HARDEN-001 | Done | Frontend hardening: Restore/Purge/Duplicate/show-deleted filter, explicit confirmations (purge ack + permission), permission-aware controls, loading/error/validation/notices, auto reload, FA/EN × light/dark (RTL/LTR), responsive. Evidence: `E2E_TEST_REPORT.md`, screenshots. |
| LINK-L1-HARDEN-002 | Done | Real browser E2E harness and suite (`@playwright/test@1.66.1`, system Chrome 147 channel), real Management API/Proxy/Vite/destination processes, diagnostics, artifacts. 3/3 passed. |
| LINK-L1-HARDEN-003 | Done | Real SQL Server LocalDB concurrency tests (7 scenarios) + security IDOR/purge/spoofed-host/Node ETag regression tests. Evidence: `CONCURRENCY_TEST_REPORT.md`. |
| LINK-L1-HARDEN-004 | Done | Real multi-process HA lab with two Proxy Nodes + Node Agent + Management API + SQL LocalDB; publish/update/rollback, control-plane outage, node failure/restart, invalid snapshot rejection. Evidence: `HA_VALIDATION_REPORT.md`. |
| LINK-L1-HARDEN-005 | Done | DNS TXT resolver hardening (UDP timeout, TCP fallback, rcode/status, multiple/split TXT, TTL, IDN) and domain verification state machine hardening. Evidence: `DnsTxtResolverTests` 9/9 + DNS API tests. |
| LINK-L1-HARDEN-006 | Done | Authorized dependency upgrades: Pkcs 9.0.21 direct reference; OpenTelemetry 1.15.x family; restore/lock refresh/scan/tests. Residual test-only WebUtilities 2.3.0 documented. |
| LINK-L1-HARDEN-007 | Partial | Local bounded load scripts + profiles executed (c=50 23,524 req; c=100 31,813 req; 0 failures; ~1.57–1.59k req/s loopback). High-scale 500/1000 RPS and production-like load Pending (k6 not installed). Evidence: `PERFORMANCE_TEST_REPORT.md`. |
| LINK-L1-HARDEN-008 | Pending | Soak harness implemented (`Run-TaraLinkL1Soak.ps1`) and 30 s validation passed; 24 h soak execution Pending. Evidence: `SOAK_TEST_REPORT.md`. |
| LINK-L1-HARDEN-009 | Pending | Real production DNS TXT + TLS certificate/runbook validation; script `Validate-TaraLinkDnsTls.ps1` + runbook ready; no production DNS/TLS endpoint available in this environment. Evidence: `DNS_TLS_VALIDATION_REPORT.md`. |
| LINK-L1-HARDEN-010 | Done | Security revalidation after hardening; residual risks (per-node in-memory rate limiter, trusted-proxy client IP, test-only advisory, DNS client limitations) recorded for approval. Evidence: `SECURITY_REVALIDATION_REPORT.md`. |
| LINK-L1-HARDEN-011 | Done | Updated `DEPENDENCY_SECURITY_ASSESSMENT.md`, `ACCEPTANCE_CRITERIA.md`, `PRODUCT_BACKLOG.md`, `DEPLOYMENT_GUIDE.md`, `OPERATIONS_RUNBOOK.md`, `CHANGELOG.md`, `TEST_PLAN.md`. |
| LINK-L1-HARDEN-012 | Done | Release readiness consolidation: `PHASE_L1_1_REPORT.md`, `MVP_RELEASE_CHECKLIST.md`, evidence index; disposition Conditional QA/Pilot with Production gates Pending; awaiting approval. |

**Dependencies:** HARDEN-001..006/010/011/012 build on L1 baseline; HARDEN-007/008/009 require approved staging/pilot environment and time window; HARDEN-007 high-scale may require k6/approved load tooling; HARDEN-009 requires authoritative DNS control and TLS binding.
**Acceptance references:** AC-L1.1-01..12 in `ACCEPTANCE_CRITERIA.md`; detailed evidence in `PHASE_L1_1_REPORT.md`.
**Assumption:** Redis/RabbitMQ/LLM remain outside the L1 request hot path; no L2–L4 implementation is included.

## L1.2 Staging Readiness Work Items (2026-12-27)

Prior IDs (`LINK-L1-001..020`, `LINK-L1-HARDEN-001..012`) remain unchanged. New L1.2 items:

| Work Item | Status | Description / Evidence |
| --- | --- | --- |
| LINK-L1.2-001 | Done | Version/report/artifacts/git review and grouping; pre-commit review (`GIT_PRE_COMMIT_REVIEW.md`) |
| LINK-L1.2-002 | Done | Test project WebUtilities 2.3.0 remediation (`CVE-2026-118750`): obsolete `Microsoft.AspNetCore.Http` 2.3.0 removed, shared framework reference added; all-project vulnerability scan clean; lock refreshed |
| LINK-L1.2-003 | Done | Shared Trusted Proxy/Forwarded Headers policy: fail-closed default, KnownProxies/KnownNetworks/ForwardLimit/header toggles, sanitizer, 8 tests, guide (`TRUSTED_PROXY_GUIDE.md`) |
| LINK-L1.2-004 | Done | Rate Limiter policy documented (per-node in-memory retained; active-active/restart/per-node vs global/client IP/IIS/VIP/edge; distributed limiter not implemented; global requirement would be a Release Blocker with proposed design) |
| LINK-L1.2-005 | Done | Complete L1 OpenAPI request/response/error/status/ETag/pagination/idempotency contract for 30 Link operations (21 paths) + typed DTOs + operation transformer + 3 contract tests; snapshot re-exported |
| LINK-L1.2-006 | Done | Snapshot/Rollback security review: LKG checksum bug fixed (canonical ReverseProxy hash), immutable versioned `snapshot.vN.json`, manifest path validation, watcher directory creation, 5 loader tests, HA lab LKG load verified; monotonic PublishSequence proposed only (no schema change) |
| LINK-L1.2-007 | Done | Staging Deployment Plan with prerequisites/services/ports/firewall/DNS/IIS/TLS/accounts/config/migration/flags/health/monitoring/backup/rollback; required owner inputs listed (`STAGING_DEPLOYMENT_PLAN.md`) |
| LINK-L1.2-008 | Pending | Real staging DNS/TXT/TLS validation + real HTTPS short link tests; requires owner-provided domain/DNS/TLS/server access |
| LINK-L1.2-009 | Partial | Constant-arrival-rate tool + local profiles executed (100/500/1000/2000 RPS, 5000 saturation attempt, analytics on/off, 2-node, YARP baseline/with-link, mixed, publish during load) + analytics dispatcher throughput fix; official staging/HTTPS/multi-host profiles Pending (`PERFORMANCE_TEST_REPORT.md`) |
| LINK-L1.2-010 | Pending | 24 h soak execution in stable environment; enhanced soak harness validated 15 s only (`SOAK_TEST_REPORT.md`) |
| LINK-L1.2-011 | Done | L2 decision review proposals D-01/D-04/D-05/D-06/D-10 + single-use consistency analysis (`L2_DECISION_REVIEW.md`); no L2 code |
| LINK-L1.2-012 | Done | Phase L1.2 report, release checklist, dependency/security/acceptance/backlog/deployment/runbook updates |

**Dependencies:** LINK-L1.2-008/009/010 require staging environment details/access and approved maintenance window; LINK-L1.2-011 decisions require owner/architect/security approval; no Production changes or commits/pushes made.
**Acceptance references:** AC-L1.2-01..13 in `ACCEPTANCE_CRITERIA.md`; production gate table in `MVP_RELEASE_CHECKLIST.md`.


---

## L2 Implementation Status (2026-12-28)

- MVP Git Checkpoint: `09d8c0b591481003364f90a591eccf5956f6b6e0` on `feature/tara-link-mvp`.
- L2 implementation: `feature/tara-link-l2` (worktree `C:\Projects\Tara-link-l2`).
- Implemented all LINK-L2-001..019 at development scope; details/evidence: `PHASE_L2_REPORT.md`, `L2_PACKAGE_REVIEW.md`, `MVP_CHECKPOINT_REVIEW.md`.
- Staging/production evidence remains pending under `LINK-OPS-001..011`; L3 not started/awaiting owner approval.


## L3 Delivery Status (2026-12-28)

All `LINK-L3-001..014` implemented at L3 Development scope on `feature/tara-link-l3` (see `PHASE_L3_REPORT.md`, `SMART_ROUTING_DESIGN.md`, `ROUTING_RULES_CATALOG.md`, `DESTINATION_HEALTH_DESIGN.md`, `FAILOVER_STRATEGY.md`, `AB_TESTING_DESIGN.md`, ADR-LINK-14).

| ID | Delivery Status | Notes |
| --- | --- | --- |
| LINK-L3-001 | Done (Development) | Destination management API/service/UI, priority/weight/schedule/fallback/health policy, ETag/audit |
| LINK-L3-002 | Done (Development) | Declarative rule CRUD/reorder/validation, whitelist AST |
| LINK-L3-003 | Done (Development) | Shared rule/destination/algorithm/experiment engine in Contracts + Proxy integration |
| LINK-L3-004 | Done (Development) | Zero-side-effect simulator API + UI with decision/trace preview |
| LINK-L3-005 | Done (Development) | Experiments/variants/lifecycle, stable hash assignment, conversion events idempotent, honest analytics |
| LINK-L3-006 | Done (Development; real probe lab pending) | Health policies/state/history, SSRF-safe runner + worker, override/probe APIs; external probe staging validation pending |
| LINK-L3-007 | Done (Development; staging failover drill pending) | Health-aware failover, fallback-only-on-failover, fail-closed 503, outbox/events |
| LINK-L3-008 | Done (Development; staging LKG drill pending) | Snapshot compile/validate, legacy compatibility, publish/rollback integration, RoutingHistory |
| LINK-L3-009 | Done (Development) | Routing analytics/history/traces APIs with tenant isolation |
| LINK-L3-010 | Done (Development) | 7 Vue/Vuetify L3 pages + rule builder, FA/EN RTL/LTR dark/light responsive, permission-aware |
| LINK-L3-011 | Done (Development; alert delivery drill pending) | `tara_link_destination_health` gauge, outbox health events, health overview dashboard; staging alert delivery pending |
| LINK-L3-012 | Done (Development; final security sign-off pending) | SSRF/DNS pinning, rule injection/header/tenant/conversion/trace/privacy tests |
| LINK-L3-013 | Done (Development) | Unit 197 pass, Proxy 33 pass/1 skip, PoC 3 pass/2 skip, L3 E2E 2/2, L2 E2E 3/3 |
| LINK-L3-014 | Done (Development; L4 approval pending) | Regression, security review, phase report; L4 not started; Production not approved |

Operational validation `LINK-OPS-001..011` remains Pending and Production remains Not Approved; no L4 implementation.

## L4 Scope Extension (2026-12-28)

Extension IDs added for L4 delivery transparency (existing LINK-L4-001..015 retained):

### LINK-L4-016 - .NET and TypeScript SDKs + Developer Documentation
- **Phase:** L4 | **Priority:** P1 | **Status:** unknown
- **Deliverables:** `src/Sdk/TARA.Link.Client` (net10.0, DI, API key/bearer providers, ProblemDetails, safe retries, ETag/idempotency, README) + `LinkL4SdkTests` (3); `sdk/tara-link-js` (zero-dependency server-side TS SDK, tests 3, local dist ignored); `SDK_DEVELOPER_GUIDE.md`; `/links/developer-docs` page; OpenAPI export/snapshot.
- **Pending:** package publication approval, staging usage, broadening endpoint coverage.

### LINK-L4-017 - Scheduled Reports and Lifecycle Automation
- **Phase:** L4 | **Priority:** P1 | **Status:** unknown
- **Deliverables:** `LinkScheduledReportService` + `LinkScheduledReportHostedService` (Daily/Weekly/Monthly/Custom, timezone, Environment/Tenant/Campaign scope, CSV/XLSX, DownloadOnly/Rasa, runs/download, ETag/If-Match, permission split); `LinkAutomationService` + `LinkLifecycleAutomationHostedService` (expiry disable, expiring event once/hour via inbox, optional archive, policy violation detection/optional quarantine, report-only inactive links, no auto-purge); `SCHEDULED_REPORTING_DESIGN.md`; UI `/links/scheduled-reports` + dashboard automation action.
- **Pending:** report run retention/cleanup, object storage/streaming for large reports, multi-node automation claiming, real RASA/email report delivery, DR/soak validation.

### LINK-L4-018 - Notification Orchestration and RASA Boundary
- **Phase:** L4 | **Priority:** P0 | **Status:** unknown
- **Deliverables:** `ILinkRasaNotificationClient` port, `ConfigurableRasaNotificationClient`, honest test double (`Simulated`/`rasa-testdouble`), rules CRUD/dedup/cooldown/retries, history API/list, workers, UI rules/history, `RASA_INTEGRATION_GUIDE.md`, E2E asserts Simulated and never Sent.
- **Pending:** real RASA contract/endpoint/credentials/delivery E2E, provider callbacks, secret rotation drill.

### L4 Local Status Summary (2026-12-28)

**Implemented / Automatically Tested / Locally Validated (local evidence only):** LINK-L4-001, 002, 003, 004, 005, 006, 011, 012, 013, 015, 016, 017, 018 (with explicit limitations).
**Partial / Pending:** LINK-L4-007/008 (real RASA/external integrations Pending), LINK-L4-014 (PRTG/DR/backup-restore/rotation drills Pending), LINK-L4-009/010 (not implemented in this phase).
**Staging Validated:** No. **Production Ready:** No. **Operational blockers:** LINK-OPS-001..011 plus L4 ops items remain Pending. See `PHASE_L4_REPORT.md`, `L4_RELEASE_CHECKLIST.md` and `TARA_LINK_FINAL_DEVELOPMENT_REPORT.md`.

## RC-14 L4 Operational Readiness Backlog (2026-12-28)

Existing operational backlog items are preserved **Pending** (no real environment evidence; none closed by RC):
- **LINK-OPS-001** Staging Deployment; **LINK-OPS-002** SQL Server 2022 Migration Validation; **LINK-OPS-003** Real DNS TXT Validation; **LINK-OPS-004** Real TLS Validation; **LINK-OPS-005** Trusted Proxy Validation; **LINK-OPS-006** Backup and Restore Drill; **LINK-OPS-007** Real Multi-Node HA; **LINK-OPS-008** HTTPS Fixed-Rate Load Testing; **LINK-OPS-009** 24-Hour Soak Testing; **LINK-OPS-010** Production Rollback Drill; **LINK-OPS-011** Independent Security Review. All remain **Pending** (Release Blocking for Production). Detailed procedure/fields remain in `MVP_OPERATIONAL_BACKLOG.md` and `RELEASE_CANDIDATE_CHECKLIST.md`.

L4-specific operational items (Owner roles are proposed; assign named owner before Staging):

### LINK-L4-OPS-001 - Real RASA Integration
- **Priority:** P0 | **Owner:** Integration Lead + Security Engineer | **Dependencies:** LINK-OPS-001, LINK-OPS-004, signed-off RASA contract/credentials
- **Required Environment / Access:** Staging RASA endpoint, auth token/secret-store entry, network egress/allowlist, approved contract/sample payload, feature flags controlled by owner.
- **Procedure:** Confirm endpoint contract/auth (headers/payload/response/messageId/errors); configure `Tara:Integrations:Rasa:Enabled=true` + BaseUrl + ApiKey from secret store (+ explicit AllowPrivateNetwork/AllowedPrivateHosts only if approved); keep test double off; send test notification rules in staging; verify timeout/retry/dedup/status mapping; exercise provider failure and dead-letter; verify no secret in logs.
- **Acceptance Criteria:** Real RASA accepts request and returns messageId; notification records become `Sent`/`rasa-http`; failures map/retry bounded; dedup honored; no SSRF/secret leak; owner signs contract/delivery.
- **Required Evidence:** Redacted request/response, provider messageId, staging logs/audit, success/failure/timeout/dedup test outputs, config reference/secret-store proof.
- **Release Blocking:** Yes (if RASA notifications enabled for release; otherwise keep disabled/test double and document not enabled) | **Actual Status:** **Pending**

### LINK-L4-OPS-002 - Real RabbitMQ Integration
- **Priority:** P0 | **Owner:** DevOps/Platform Lead + Integration Lead | **Dependencies:** LINK-OPS-001, LINK-OPS-006/007, RabbitMQ service/credentials
- **Required Environment / Access:** Staging RabbitMQ virtual host/exchange/queue, credentials via secret store, management/observability access, approved broker topology.
- **Procedure:** Configure `Tara:Integrations:RabbitMq:Enabled=true` with secret-store credentials; enable outbox dispatcher; verify actual publish/publisher confirmation (if supported)/consumer delivery; inject duplicate delivery, consumer restart, broker outage/recovery, queue growth/backpressure, retry/DLQ; verify event ordering/idempotency and outbox SentUtc/attempts; no hot-path dependency.
- **Acceptance Criteria:** Events published/consumed with confirmations/retry/DLQ behavior documented; duplicate/restart/outage tests pass; outbox not lost/duplicated unscoped; no secret leak; redirects continue during broker outage.
- **Required Evidence:** Broker queue/exchange stats, published/consumed counts, outage/recovery logs, DLQ/retry evidence, config proof.
- **Release Blocking:** Yes (if RabbitMQ outbox mode enabled; local stub not accepted as real) | **Actual Status:** **Pending**

### LINK-L4-OPS-003 - Redis Failover Validation
- **Priority:** P1 | **Owner:** DevOps/Platform Lead + Security Engineer | **Dependencies:** LINK-OPS-001, LINK-OPS-007, approved Redis topology
- **Required Environment / Access:** Staging Redis (or approved HA Redis) with credentials, network access, failover capability.
- **Procedure:** Validate real connection/cache invalidation/expiry; if distributed rate limiter approved via ADR, implement/validate atomic operations/multi-node limits; simulate Redis unavailability/reconnection/failover; verify L2 sensitive-link fail-closed behavior and ordinary redirects unaffected; measure recovery.
- **Acceptance Criteria:** Redis outage does not stop ordinary redirects; sensitive links fail closed per ADR; reconnection/atomic ops/failover validated; distributed limiter behavior (if enabled) documented/approved.
- **Required Evidence:** Redis logs/metrics, failover timeline, redirect/sensitive-link behavior captures, load/rate test results.
- **Release Blocking:** Yes if Redis features/sensitive links or distributed limiter required for release | **Actual Status:** **Pending** (local Redis unavailable; distributed limiter not implemented)

### LINK-L4-OPS-004 - External Webhook Delivery
- **Priority:** P0 | **Owner:** Security Engineer + Integration Lead | **Dependencies:** LINK-OPS-001, LINK-OPS-004, approved external receiver endpoint/TLS cert/allowlist
- **Required Environment / Access:** External/staging HTTPS webhook receiver; DNS/TLS egress/firewall; subscription secret exchange; optional private-network policy approval.
- **Procedure:** Create subscription with HTTPS endpoint; verify TLS chain/host/expiry; verify HMAC signature/timestamp/dedupe in receiver; inject timeout/5xx/429/connection failure/DLQ/manual replay; rotate secret and verify old signature rejection; test SSRF rejection (loopback/private/metadata/redirect/DNS rebinding); verify no secret/payload sensitive data leak.
- **Acceptance Criteria:** All external deliveries signed/verified/deduped; retries/backoff/circuit/DLQ/replay behaved; secret rotation effective; SSRF blocked; audit/logs redacted.
- **Required Evidence:** Receiver logs/signature verification, delivery history/stats, failure/DLQ/replay evidence, rotation/SSRF captures.
- **Release Blocking:** Yes | **Actual Status:** **Pending** (local loopback E2E/lab only)

### LINK-L4-OPS-005 - Secret Manager Integration
- **Priority:** P0 | **Owner:** Security Engineer + DevOps | **Dependencies:** LINK-OPS-001, organizational secret store access/policy
- **Required Environment / Access:** Approved secret manager/vault, service identities/ACLs, config injection mechanism (env/override), staging hosts.
- **Procedure:** Store JWT signing key, DB/RabbitMQ/RASA credentials, Link node/ingest keys, `SecretEncryptionKey` ring, API consumer/RASA/webhook secrets in manager; inject at runtime without files/Git; verify rotation/ACL/audit/restart; verify no secret in logs/artifacts/exports/package.
- **Acceptance Criteria:** No real secret in repo/config files/package; services retrieve secrets from store at deploy/runtime; ACL/rotation/audit verified; restart works; secret scan clean.
- **Required Evidence:** Secret-store configuration/ACL screenshots/redacted audit, runtime proof (no plaintext), rotation/restart logs, scan results.
- **Release Blocking:** Yes | **Actual Status:** **Pending**

### LINK-L4-OPS-006 - Webhook Secret Rotation Drill
- **Priority:** P1 | **Owner:** Security Engineer + Operations | **Dependencies:** LINK-L4-OPS-004/005
- **Required Environment / Access:** Staging webhook subscription/receiver, secret store, key ring config, maintenance window.
- **Procedure:** Rotate subscription signing secret via API/UI; update receiver; verify old secret signatures rejected/new accepted; rotate `SecretEncryptionKey` using new KeyId + previous key ring across all nodes; execute `Reencrypt` maintenance procedure/verify stored secrets decrypt; verify restart across nodes.
- **Acceptance Criteria:** Subscription rotation immediate; key-ring rotation keeps existing ciphertext decryptable; no secret exposure; documented rollback.
- **Required Evidence:** Before/after signatures, decrypt/restart logs, key-ring/version config evidence, audit entries.
- **Release Blocking:** Yes for webhook production enablement | **Actual Status:** **Pending** (local key-ring unit test only)

### LINK-L4-OPS-007 - API Consumer Credential Rotation Drill
- **Priority:** P1 | **Owner:** Integration Lead + Security Engineer | **Dependencies:** LINK-OPS-001
- **Required Environment / Access:** Staging API consumer + secret manager + enterprise client test harness.
- **Procedure:** Create consumer with scoped permissions/CIDR/expiry; verify one-time secret; rotate via API/UI and update secret store/client; verify old key 401/new 200 immediately; deactivate/reactivate/revoke; verify usage/quota/audit; test expired/IP-denied requests.
- **Acceptance Criteria:** Old key invalid immediately; scoped access and environment/tenant isolation hold; revoke irreversible; no raw secret in logs/DB/events; audit/usage captured.
- **Required Evidence:** Redacted request statuses/timings, audit/usage, secret-store update proof, revocation output.
- **Release Blocking:** Yes for API consumer production enablement | **Actual Status:** **Pending** (local API/E2E rotation checks only)

### LINK-L4-OPS-008 - Scheduled Report Delivery
- **Priority:** P1 | **Owner:** Operations + Integration Lead | **Dependencies:** LINK-L4-OPS-001, LINK-L4-OPS-009
- **Required Environment / Access:** Staging scheduled report definitions, report recipients/notification path, object/DB storage validated, timezone/clock.
- **Procedure:** Create Daily/Weekly/Monthly/Custom reports for Environment/Tenant/Campaign scopes and CSV/XLSX; run scheduler and manual; verify content rows/sanitization/permissions/download; verify Rasa channel delivery via real notification path or simulate failure; verify worker lease renewal/restart recovery and report retention/cleanup behavior.
- **Acceptance Criteria:** Reports execute at schedule, content accurate/sanitized, permissions enforced, delivery/receipt verifiable, failure/retry/DLQ documented, no duplicate run corruption.
- **Required Evidence:** Run history/download samples, scheduler logs, delivery receipts, failure/restart evidence.
- **Release Blocking:** Yes if scheduled report delivery enabled | **Actual Status:** **Pending** (local CSV run/download + test double only)

### LINK-L4-OPS-009 - Notification Delivery
- **Priority:** P0 | **Owner:** Integration Lead + Operations | **Dependencies:** LINK-L4-OPS-001/005
- **Required Environment / Access:** Staging notification rules/recipients, real RASA/email/SMS channel destination, monitoring for failures.
- **Procedure:** Create rules for events/channels/severities; trigger events; verify real delivery status/provider message id; test dedup/cooldown/retries/timeout/dead-letter/provider failure; verify recipient refs resolved without raw PII leakage; verify Simulated only when test double (not Sent).
- **Acceptance Criteria:** Real deliveries succeed/tracked; failure/retry/DLQ bounded; dedup/cooldown correct; no false Sent from test double; secrets/PII redacted.
- **Required Evidence:** Notification history/provider receipts, failure/retry evidence, rule/event audit, redacted logs.
- **Release Blocking:** Yes if notifications enabled for release | **Actual Status:** **Pending** (local test double Simulated only)

### LINK-L4-OPS-010 - Multi-Node Worker Execution
- **Priority:** P0 | **Owner:** DevOps + Backend Lead | **Dependencies:** LINK-OPS-001/002/007, LINK-OPS-006/008
- **Required Environment / Access:** At least two Staging Management API hosts on separate VMs/machines sharing SQL Server 2022, optional broker/Redis, clock-sync monitoring, worker logs.
- **Procedure:** Deploy two+ hosts with workers enabled; run concurrent quota creates (links/domains/webhooks/consumer quota); trigger outbox/webhook/notification/report/bulk job/automation/probe workloads; inject process crash/restart/lease expiry/clock skew/DB outage/graceful shutdown; verify claim/fencing/lease renewal, no duplicate destructive effects, bounded retries, recovery; compare with local lab findings.
- **Acceptance Criteria:** No duplicate processing/corruption; quota boundaries hold across hosts; leases expire/renew/fence stale workers; crashes/shutdown recover; redirect hot path unaffected; metrics/logs evidence.
- **Required Evidence:** Multi-host topology/logs, claim/lease/DB snapshots, concurrent test outputs, outage/restart timelines.
- **Release Blocking:** Yes | **Actual Status:** **Pending** (local two-process SQL LocalDB lab 9/9 only; real multi-host Staging Pending)

### LINK-L4-OPS-011 - API Consumer Integration with Enterprise Systems
- **Priority:** P1 | **Owner:** Integration Lead + Security Engineer | **Dependencies:** LINK-L4-OPS-007, enterprise system test accounts/URLs (no changes to external systems)
- **Required Environment / Access:** Staging enterprise client system(s) with approved test credentials/network; API consumer scoped contracts.
- **Procedure:** Integrate at least the target enterprise system(s) (JAM/LMS/TMS/RAAVI/CDN or other approved) via .NET/TS SDK or REST using scoped API consumer; verify create/read/update/idempotency/Webhook/event handling/rate limits/error contract; document adapters/samples delivered vs Pending.
- **Acceptance Criteria:** Approved integration works against Staging with least scopes/IP/expiry/rotation; idempotency/webhook signature/error handling verified; no external system modified outside approved change.
- **Required Evidence:** Integration run logs, API audit/usage, contract/sample docs, redacted requests/responses, owner approval.
- **Release Blocking:** Yes if enterprise integration is in release scope; JAM/LMS/TMS/RAAVI/CDN adapters currently not implemented (LINK-L4-007/009/010 Pending) | **Actual Status:** **Pending**

### LINK-L4-OPS-012 - GeoIP Data Source Validation
- **Priority:** P2 | **Owner:** Backend Lead + Security/Privacy | **Dependencies:** LINK-OPS-001, approved GeoIP data source/license/update path
- **Required Environment / Access:** Staging GeoIP data/database/service, privacy review approval, network/update access.
- **Procedure:** Enable GeoIp feature with approved data source; validate country/region accuracy sample, license/update cadence, privacy minimisation/storage/retention, failure behavior (unknown country, missing DB), analytics/routing policy behavior, load impact; verify no raw IP leakage in logs/exports beyond existing policy.
- **Acceptance Criteria:** GeoIP results accurate for approved samples; license/update/privacy approved; failure degrades safely without redirect outage; no sensitive data leak.
- **Required Evidence:** Validation dataset/results, license/update evidence, privacy review, failure tests.
- **Release Blocking:** Yes only if GeoIP features enabled | **Actual Status:** **Pending** (GeoIP disabled locally)

### LINK-L4-OPS-013 - Disaster Recovery Validation
- **Priority:** P0 | **Owner:** Release Manager + DBA + DevOps | **Dependencies:** LINK-OPS-001/002/006/010, approved RPO/RTO/backup policy
- **Required Environment / Access:** Staging backup/restore path, SQL Server 2022 backups, LKG/snapshot backups, secret-store backup/recovery, infrastructure access.
- **Procedure:** Execute `DISASTER_RECOVERY_PLAN.md` scenarios: SQL backup restore to clean DB, Control Plane restore/flags rollback, Proxy LKG restore/republish, broker/Redis outage recovery, secret recovery/key ring, verify data/audit/duplicate precheck/health/smoke; measure RPO/RTO; record gaps.
- **Acceptance Criteria:** RPO/RTO approved metrics met; services/data/redirects/sensitive links restored per plan; no secret leak; rollback/DR repeatable; gaps tracked.
- **Required Evidence:** Backup/restore logs/timings, validation outputs, health/smoke evidence, RPO/RTO measurement, owner sign-off.
- **Release Blocking:** Yes | **Actual Status:** **Pending** (no DR drill executed)

## RC.1 Freeze & Staging Readiness Addendum (2026-12-28)

- Frozen baseline: TARA Link 1.0.0-rc.1, branch eature/tara-link-release-candidate at C:\Projects\Tara-link-rc, commit 7f393f1f8546648069f51827d81fe2def11b534d, package archive SHA-256 cafc31ba11c141e4dd3ecd7478505ed025c5f864f8cfc823901b6f247467a85b (integrity verified via scripts/Test-TaraLinkRcPackage.ps1). No source/package changes during freeze mission.
- Open findings for next RC (1.0.0-rc.2): RC1-TS-01 QR PNG scaling/decode edge case; RC1-TS-02 probe timeout test timing harness; RC1-TS-03 notification test terminal-state polling (see TEST_STABILITY_REPORT.md).
- All LINK-OPS-001..011 and LINK-L4-OPS-001..013 remain **Pending**; detailed execution/procedure/acceptance/evidence/rollback/blocking entries in OPERATIONAL_ACCEPTANCE_CHECKLIST.md; no item closed.
- Staging readiness docs prepared: RC_FREEZE_REPORT.md, TEST_STABILITY_REPORT.md, STAGING_ARCHITECTURE.md, STAGING_INFRASTRUCTURE_REQUIREMENTS.md, STAGING_DEPLOYMENT_RUNBOOK.md, STAGING_VALIDATION_PLAN.md, PERFORMANCE_QUALIFICATION_PLAN.md, PROPOSED_SLO.md, OPERATIONAL_ACCEPTANCE_CHECKLIST.md, ENTERPRISE_INTEGRATION_PILOT_PLAN.md, OWNER_APPROVAL_CHECKLIST.md. No Staging/Production deployment executed; owner approval pending.