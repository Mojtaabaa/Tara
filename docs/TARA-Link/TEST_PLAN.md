# طرح آزمون (Test Plan) — TARA Link

> نسخه: L0 / 2026-12-27  
> مرجع: `docs/Markdown/06_Test_Plan.md` و الزامات بخش TEST STRATEGY سند کارفرما  
> وضعیت: طرح آماده؛ تست‌های Link هنوز نوشته نشده‌اند. نتایج Baseline موجود TARA در بخش ۸ ثبت شده است.

## ۱. اهداف و استراتژی

- اثبات درستی عملکردی و امنیتی هر فاز پیش از اعلام Completed.
- حفاظت از قابلیت‌های موجود TARA در برابر Regression (به‌ویژه YARP Routing/Load Balancing/Health/Snapshot/RBAC/Audit).
- اثبات جداسازی Tenant، Permission سمت سرور، عدم افشای Secret و پایداری در قطع وابستگی‌ها.
- اندازه‌گیری عملکرد واقعی Resolver در مقایسه با Baseline Proxy و ثبت شرایط آزمون.

## ۲. سطوح و انواع آزمون

| نوع | محدوده | ابزار | فاز |
| --- | --- | --- | --- |
| Unit | Slug/URL/Query Policy، Rule Engine، Validators، QR Config، Permission Handler | xUnit (موجود) | L1+ |
| Integration (API) | Controller + EF InMemory/SQL، RBAC، Tenant، Idempotency/Concurrency | `WebApplicationFactory` موجود + EF InMemory/SQL Lab | L1+ |
| Integration (Proxy) | Middleware Resolver، Snapshot/LKG، Redirect، عدم تداخل YARP | `TARA.Proxy.IntegrationTests` + `WebApplicationFactory` | L1+ |
| API Contract | OpenAPI/Schema/Problem Details | تست‌های `ApiContract` موجود + تست جدید | L1 |
| Security | Permission، Tenant Isolation، SSRF، Injection، XSS، CSRF، Header Injection، Rate Limit، Enumeration | xUnit + تست‌های امنیتی هدفمند + ابزار DAST در L2 | L1+ |
| Concurrency | Collision هم‌زمان Slug، ETag، Single-Use/Limited، Quota | xUnit Parallel + SQL/Redis واقعی | L1-L4 |
| QR Decode | خواندن QR تولیدشده پس از تغییر رنگ/لوگو/شفافیت | ZXing.Net (بسته تست، نیازمند تأیید) | L2 |
| E2E | مرورگر + API + Proxy + SQL/Redis/RabbitMQ (Docker/Lab) | Playwright یا ابزار مصوب + k6 | L2+ |
| UI | صفحات فارسی/انگلیسی، RTL/LTR، Dark/Light، Responsive، Keyboard، Empty/Error/Loading | Playwright/Vitest + بررسی دستی | L1+ |
| Load / Stress | 100 / 1,000 / 5,000 / 10,000 RPS با پروفایل ثبت‌شده | k6 (اسکریپت‌های موجود `scripts/Run-P6K6CapacitySmoke.ps1` الگو) | L1 (پایه) / L2 (کامل) |
| Soak | حداقل ۲۴ ساعت؛ نشتی حافظه/رشد صف/پایداری LKG | k6 + Telemetry/Memory | L2 |
| Failover / Chaos | قطع Redis، RabbitMQ، SQL، Control Plane، Restart Data Plane، Redis/SQL برگشتی | اسکریپت‌های Chaos موجود + جدید | L1 (SQL/Control Plane) / L2 (Redis/RabbitMQ) |
| Migration | اعمال Migration روی SQL واقعی، Rollback برنامه، سازگاری نسخه قبل | SQL Server 2022 Lab | L1-L4 |
| Regression | همه تست‌های موجود TARA + سناریوهای کلیدی Proxy/Console | CI (`dotnet test`) + اسکریپت‌های Smoke | هر فاز |

## ۳. سناریوهای حیاتی آزمون (Traceability)

| شناسه | سناریو | فاز | نوع | معیار موفقیت |
| --- | --- | --- | --- | --- |
| TC-01 | ایجاد لینک معتبر با Slug خودکار | L1 | API/Integration | 201؛ Slug با طول/Alphabet مجاز؛ در Snapshot موجود |
| TC-02 | ایجاد لینک با Custom Slug معتبر | L1 | API | 201؛ URL کوتاه درست |
| TC-03 | ایجاد لینک با ورودی نامعتبر (Title خالی، URL غیر http، UserInfo، CRLF، Slug رزرو) | L1 | Unit/API | 400/422؛ بدون ذخیره |
| TC-04 | Slug تکراری روی همان Domain | L1 | API | 409 |
| TC-05 | ایجاد هم‌زمان Slug یکسان (Generated/Custom) | L1 | Concurrency | دقیقاً یکی موفق؛ دیگری 409/Retry موفق |
| TC-06 | ایجاد لینک با دامنه تأییدنشده/غیرفعال | L1 | API | 400/422؛ Resolver 404 |
| TC-07 | درخواست GET به Slug ناموجود | L1 | Resolver | 404 برند بدون افشای داخلی |
| TC-08 | درخواست به لینک غیرفعال | L1 | Resolver | 410 (یا 404 طبق Policy)؛ عدم Redirect |
| TC-09 | درخواست به لینک منقضی | L1 | Resolver | 410؛ عدم Redirect |
| TC-10 | تغییر مقصد لینک و انتشار | L1 | Integration | Slug ثابت؛ Redirect به مقصد جدید پس از اعمال Snapshot |
| TC-11 | حذف منطقی و بازیابی لینک | L1 | API/Resolver | حذف → عدم Redirect؛ Restore → Redirect مجدد؛ Slug در حذف قابل استفاده مجدد نیست |
| TC-12 | انتشار Snapshot و Rollback | L1 | Integration | نسخه قبل در LKG؛ Rollback مقصد قبلی را برمی‌گرداند؛ Audit ثبت |
| TC-13 | عدم تداخل با مسیرهای موجود TARA | L1 | Proxy Integration/Regression | Host/Path غیر Link دقیقاً رفتار قبلی YARP؛ reserved paths عبور/404 طبق طراحی |
| TC-14 | Host ناشناخته با Slug لینک | L1 | Resolver | عبور به Pipeline YARP یا 404؛ Cache Poisoning رخ نمی‌دهد |
| TC-15 | دسترسی کاربر فاقد Permission (Viewer برای Create) | L1 | API/Security | 403 + Audit |
| TC-16 | دسترسی بین Tenantها (ID/دامنه/لینک/دسته) | L1-L4 | Security/Integration | 404/403؛ عدم نشت در لیست/گزارش/Export |
| TC-17 | TenantOperator تلاش برای تغییر TenantId/Policy | L1 | Security | 403/400؛ تغییر اعمال نمی‌شود |
| TC-18 | Idempotency Create: تکرار همان Key/Payload | L1 | API | همان پاسخ 201/200 بدون رکورد دوم |
| TC-19 | Idempotency Create: همان Key/Payload متفاوت | L1 | API | 409 |
| TC-20 | Optimistic Concurrency: دو ویرایش هم‌زمان | L1 | API | یکی 200 و دیگری 412؛ نبود If-Match → 428 |
| TC-21 | Query String Policy: پیش‌فرض حذف، AllowList، Fixed، UTM، تداخل Priority | L1 | Unit/Resolver | Location خروجی دقیقاً طبق Priority؛ ورودی نمی‌تواند Fixed را بازنویسی کند |
| TC-22 | HEAD روی لینک عادی | L1 | Resolver | Status/Headers صحیح بدون Body |
| TC-23 | Method غیر GET/HEAD (POST/PUT/DELETE) | L1 | Resolver | 405 + Allow |
| TC-24 | Header Injection در Destination/Query/Slug | L1 | Security | رد یا Sanitize؛ بدون هدر تزریقی |
| TC-25 | URL Loop (مقصد = Short URL) | L1 | Unit/API | 422/400 |
| TC-26 | Domain Verification با TXT و AdminApproval | L1 | Integration | Pending→Verified؛ Audit |
| TC-27 | حذف دامنه دارای لینک فعال | L1 | API | 409؛ پس از انتقال/غیرفعال‌سازی مجاز |
| TC-28 | Default Domain / Default per Tenant | L1 | API | Unique Default؛ استفاده در Create بدون Domain |
| TC-29 | Rate Limit Redirect عبور | L1/L2 | Resolver/Load | 429 + Retry-After |
| TC-30 | قطع SQL Server | L1 | Failover | Redirect با LKG ادامه دارد؛ Management API 503/خطا؛ پس از بازگشت سالم |
| TC-31 | قطع Control Plane | L1 | Failover | Redirect ادامه دارد؛ تغییرات جدید منتشر نمی‌شود |
| TC-32 | Restart Data Plane | L1 | Recovery | LKG معتبر بارگذاری؛ Redirect ادامه دارد؛ readiness سالم |
| TC-33 | Snapshot/LKG نامعتبر یا Checksum غلط | L1 | Recovery | نسخه قبلی حفظ یا Fail Closed؛ readiness نامناسب در نبود LKG |
| TC-34 | Feature Flag خاموش در Production | L1 | Integration | API/UI/Resolver رفتار خاموش؛ Regression صفر |
| TC-35 | QR تولید و اسکن (PNG/SVG، رنگ/حاشیه/ECC/لوگو/شفاف) | L2 | QR Decode | محتوای QR دقیقاً Short URL؛ مستقل از تغییر Destination |
| TC-36 | Download گروهی QR (ZIP) | L2 | API/UI | ZIP سالم؛ نام‌گذاری امن؛ محدودیت حجم |
| TC-37 | لینک رمزدار بدون رمز/با رمز اشتباه/با رمز صحیح | L2 | Resolver/UI | بدون Redirect؛ صفحه چالش؛ رمز صحیح → 303 به مقصد |
| TC-38 | مصرف هم‌زمان Single-Use از چند Node/درخواست | L2 | Concurrency | دقیقاً یک Redirect موفق؛ بقیه Limit/410/403 طبق Policy |
| TC-39 | Limited-Use با سقف N | L2 | Concurrency | دقیقاً N مصرف؛ مصرف بعدی رد |
| TC-40 | قطع Redis برای لینک حساس | L2 | Failover | Fail-Closed 503 برای حساس‌ها؛ لینک عادی بدون تغییر |
| TC-41 | قطع RabbitMQ / قطع Analytics | L2 | Failover | Redirect عادی ادامه دارد؛ متریک Drop ثبت؛ پس از بازگشت Consumer سالم |
| TC-42 | Dedup رویداد Analytics با EventId تکراری | L2 | Integration | یک رکورد/شمارش؛ گزارش درست |
| TC-43 | صحت گزارش‌های Analytics با داده آزمون | L2 | Integration/API | تطابق Total/Unique تقریبی/Rollup با رویدادهای ورودی |
| TC-44 | Cache Hit/Miss، Invalidation پس از تغییر، Negative Cache | L2 | Proxy/Load | Hit Ratio در متریک؛ تغییر مقصد بلافاصله پس از Snapshot |
| TC-45 | Bulk Enable/Disable و Import CSV/Excel (Preview/Validation/Progress/Duplicate) | L2 | API/UI | گزارش درستموفق/خطا؛ هیچ ردیف Tenant دیگر |
| TC-46 | Formula Injection در Export/Import | L2 | Security | سلول خطرناک خنثی؛ فایل باز می‌شود بدون اجرا |
| TC-47 | فایل Import نامعتبر/بزرگ | L2 | API | 400/413؛ Job امن |
| TC-48 | Load/Stress 100/1k/5k/10k RPS | L2 | Load | ثبت P50/P95/P99، خطا، Cache Hit؛ مقایسه با Baseline |
| TC-49 | Soak ۲۴ ساعت | L2 | Soak | بدون رشد نامحدود Memory/صف؛ پایداری LKG |
| TC-50 | Rule Engine: AND/OR/NOT/Group/Priority و Determinism | L3 | Unit/Integration | انتخاب مقصد دقیق و تکرارپذیر |
| TC-51 | Weighted Random/Weighted Round Robin/Percentage Split | L3 | Statistical Test | توزیع در بازه اطمینان؛ chi-square/تلورانس مستند |
| TC-52 | Stable Visitor Assignment و Consistent Hash | L3 | Unit/Integration | ثبات برای یک Visitor کلید در طول Experiment/Node |
| TC-53 | Rule Simulator/Preview | L3 | API/UI | نتیجه با اجرای واقعی برای ورودی یکسان مطابقت دارد |
| TC-54 | Health Check ناسالم/بازیابی و Fallback | L3 | Integration/Failover | مقصد ناسالم حذف؛ Fallback؛ بازگشت با Recovery Threshold؛ همه ناسالم → 503 |
| TC-55 | SSRF در Health/Webhook/DNS Rebinding | L3/L4 | Security | رد آدرس‌های ممنوع؛ اتصال به IP تأییدشده |
| TC-56 | A/B Experiment lifecycle + Conversion Event | L3 | Integration | تخصیص پایدار؛ گزارش Variant؛ کلیک به‌عنوان Conversion گزارش نمی‌شود؛ Rollback |
| TC-57 | تغییر Rule بدون توقف و Rollback نسخه | L3 | Integration | Publish/Activate/Rollback؛ Audit |
| TC-58 | Quota هم‌زمان (لینک/نرخ ساخت/API/Analytics) | L4 | Concurrency | دقیقاً تا سقف؛ بعدی 429/409؛ گزارش مصرف درست |
| TC-59 | Tenant Policy و Defaultها | L4 | API | اعمال Default Domain/Expiry/ServiceEnabled |
| TC-60 | Event Envelope و Outbox برای همه `tara.link.*` | L4 | Integration | فیلدهای استاندارد؛ Dedup؛ بدون Secret |
| TC-61 | Webhook Signature/Timestamp/Replay/Retry/Backoff/DLQ/Manual Retry | L4 | Integration/Security | امضا معتبر؛ Replay رد؛ Retry/DLQ/UI درست |
| TC-62 | API Consumer: Scope/Expiry/Rotation/Revoke/IP/Quota/Audit | L4 | Security/Integration | فقط Scope مجاز؛ Revoke فوری؛ Audit |
| TC-63 | Campaign/UTM و گزارش‌ها و Export | L4 | API/Integration | UTM صحیح؛ گزارش‌ها با داده آزمون تطبیق |
| TC-64 | Integration واقعی با حداقل یک سامانه شرکت | L4 | E2E | تست End-to-End ثبت‌شده؛ در نبود دسترسی Pending مستند |
| TC-65 | Rasa/Mock: عدم وابستگی ارسال پیام به لینک‌ساز | L4 | Contract/Mock | قطع TARA Link ارسال پیام را متوقف نمی‌کند |
| TC-66 | UI فارسی/انگلیسی، RTL/LTR، Dark/Light، Responsive، Keyboard | L1-L4 | UI/E2E | همه صفحات و حالت‌ها (Loading/Empty/Error/Toast/Dialog) |
| TC-67 | Regression هسته TARA (YARP، Load Balancing، Health، Snapshot، RBAC، Console) | هر فاز | Regression | همه تست‌های موجود موفق (به‌جز Baseline شناخته‌شده رفع‌شده) |
| TC-68 | Migration SQL واقعی و سازگاری نسخه قبل | هر فاز | Migration | Migration موفق؛ داده قبلی سالم؛ Feature Flag خاموش بدون اثر |

## ۴. داده آزمون و محیط

- Fixtureها بدون Secret واقعی؛ کاربران/توکن‌های تستی فقط در Development/Test.
- Tenantهای تست: حداقل `TenantA` و `TenantB` با Admin/Viewer/TenantOperator/LinkCreator و دامنه‌های مجزا.
- SQL Server واقعی برای Migration/Concurrency/Index؛ EF InMemory فقط برای تست‌های سریع Unit/API.
- Redis و RabbitMQ واقعی (یا Container در Lab) برای تست‌های L2؛ شبیه‌سازی قطع با Stop/iptables/Proxy.
- پروفایل TLS و سخت‌افزار آزمون در گزارش Performance ثبت شود.

## ۵. معیارهای ورود/خروج هر فاز

**ورود:** پیش‌نیازهای Backlog Completed؛ تصمیم‌های باز مرتبط بسته؛ Build سبز.
**خروج:** همه تست‌های مرتبط اجرا و موفق؛ Regression موفق؛ امنیت Review شده؛ مستندات به‌روز؛ Rollback آزموده؛ Feature Flag خاموش پیش‌فرض؛ گزارش شواهد واقعی.

## ۶. پروفایل‌های Performance

| پروفایل | نرخ هدف | مدت | سنجه‌ها |
| --- | --- | --- | --- |
| Smoke | 100 RPS | 5 min | خطا، P95/P99، Cache Hit |
| Baseline | 1,000 RPS | 15 min | مقایسه با Proxy بدون Link (Overhead) |
| Stress | 5,000 RPS | 15 min | اشباع، Drop Analytics، Latency |
| Peak | 10,000 RPS | 15 min | خطا، CPU/Memory، صف |
| Soak | 20-30% ظرفیت | 24h | نشتی حافظه، رشد صف، پایداری LKG |

الزامات ثبت گزارش: سخت‌افزار CPU/RAM، نسخه OS/.NET، تعداد Node، تنظیمات Kestrel/YARP، TLS on/off، Cache Hit Ratio، طول Slug/پاسخ، ابزار k6 و اسکریپت. اهداف NFR سند مرجع: P95 overhead ≤ 5ms، P99 ≤ 10ms در پروفایل PoC.

## ۷. مدیریت نقص و شواهد

- هر شکست با شناسه TC، Log/Correlation ID، محیط و نسخه ثبت می‌شود.
- «تست انجام‌نشده» هرگز موفق اعلام نمی‌شود؛ در گزارش فاز وضعیت Pending/Blocked صریح می‌آید.
- شواهد در `docs/TARA-Link/` یا Artifact CI نگهداری می‌شود (بدون Secret).

## ۸. نتیجه واقعی Baseline TARA (اجراشده در 2026-12-27)

محیط: Windows، .NET SDK `10.0.202`، شاخه `main` کامیت `c9b8354` به‌همراه تغییرات محلی از پیش موجود (هیچ تغییری توسط L0 در کد اعمال نشد).

| مرحله | دستور | نتیجه واقعی |
| --- | --- | --- |
| Restore | `dotnet restore TARA.slnx --locked-mode` | موفق؛ هشدارهای NU1902/NU1903 برای بسته‌های `System.Security.Cryptography.Pkcs 9.0.4` و OpenTelemetry 1.11.2 (از قبل موجود) |
| Build | `dotnet build TARA.slnx -c Release --no-restore` | موفق؛ ۰ خطا، ۲۸ Warning |
| Test | `dotnet test TARA.slnx -c Release --no-build --verbosity minimal` | **ناموفق** به‌دلیل ۱ تست از پیش ناموفق: `TARA.UnitTests.ApiContract.ApiContractBaselineTests.OpenApi_info_version_matches_api_metadata` — Expected `0.3.9.1` vs Actual `0.3.8` |
| جزئیات تست | — | `TARA.UnitTests`: Failed 1، Passed 87، Total 88؛ `TARA.Proxy.IntegrationTests`: Passed 2، Skipped 1؛ `TARA.Poc.IntegrationTests`: Passed 3، Skipped 2 |
| Console Build | (اجرا نشد در L0) | Pending؛ CI Workflow شامل `npm ci && npm run build` است |

**اقدام لازم:** پیش از ورود به L1 یا در اولین بسته L1، اختلاف نسخه OpenAPI رفع شود (`D-08`) تا CI سبز مبنای Regression باشد. این نقص مرتبط با L0/Link نیست و تغییر آن در L0 انجام نشد.

## ۹. نتیجه واقعی اجرای L1 (2026-12-27)

| مرحله | دستور | نتیجه واقعی |
| --- | --- | --- |
| Restore | `dotnet restore TARA.slnx` | موفق (همان هشدارهای NU1902/NU1903 موجود) |
| Build | `dotnet build TARA.slnx -c Release --no-restore` | موفق؛ ۰ خطا |
| Test کامل | `dotnet test TARA.slnx -c Release --no-build --verbosity minimal` | موفق: Unit 141/141 Passed؛ Proxy Integration 7 Passed/1 Skipped؛ Poc Integration 3 Passed/2 Skipped |
| Console Build | `npm run build` در `src/TARA.Console` | موفق |
| OpenAPI Snapshot | `scripts/Export-ManagementOpenApi.ps1` | موفق؛ `docs/API/management-openapi.v1.json` به‌روز |
| D-08 | تست `ApiContractBaselineTests` | موفق (version `0.3.9.1` هم‌راستا شد) |
| Redaction | `SensitiveDataRedactorTests` + `SensitiveDataLoggingIntegrationTests` | ۸ تست موفق |
| L1 Links | `FullyQualifiedName~Links` | ۴۵ تست موفق (شامل API/Lifecycle/Idempotency/Tenant/DNS TXT/Publish-Rollback/Analytics/Settings/Flag و Resolver Proxy) |

موارد Pending: E2E مرورگر/UI خودکار، Load/Stress/Soak 100..10k RPS، تست چند‌Node واقعی برای `links.json`، DNS/TLS واقعی، تست اختصاصی Concurrency برای Collision هم‌زمان و Purge. جزئیات در `PHASE_L1_REPORT.md`.

## L1.1 Test Coverage & Evidence (2026-12-27)

| Test ID | Area | Scenario / Command | Status |
| --- | --- | --- | --- |
| TC-L1.1-01 | E2E | `scripts/Run-TaraLinkL1E2E.ps1 -SkipBuild` (Playwright real Chrome, 3 tests) | PASS (3/3) |
| TC-L1.1-02 | Concurrency | `dotnet test ... --filter FullyQualifiedName~LinkConcurrencyTests` (real SQL LocalDB) | PASS (7/7) |
| TC-L1.1-03 | HA | `scripts/Run-TaraLinkL1HaLab.ps1 -SkipBuild` (2 proxies + SQL + Node Agent) | PASS (all 15 steps) |
| TC-L1.1-04 | DNS resolver | `DnsTxtResolverTests` (UDP/TCP/TC/rcode/TTL/IDN/split TXT/tamper) | PASS (9/9) |
| TC-L1.1-05 | DNS verification service | `LinkApiIntegrationTests` DNS verify/failure/replay tests | PASS |
| TC-L1.1-06 | Security regression | cross-env IDOR, Viewer purge 403, spoofed forwarded Host, Node ETag version | PASS |
| TC-L1.1-07 | Load (local) | `Run-TaraLinkL1LoadTest.ps1 -SkipBuild -Concurrency 50/100` | PASS (local only; 0 failures) |
| TC-L1.1-08 | High-scale load | k6/500–1000 RPS production-like profiles | PENDING (k6 unavailable; not executed) |
| TC-L1.1-09 | Soak | `Run-TaraLinkL1Soak.ps1 -Hours 24 -SampleSeconds 60` | PENDING (30 s harness validation only PASS) |
| TC-L1.1-10 | DNS/TLS real env | `Validate-TaraLinkDnsTls.ps1` against production/staging domain + TLS binding | PENDING (no production DNS/TLS endpoint in env) |
| TC-L1.1-11 | Full regression | `dotnet test TARA.slnx -c Release --no-build --verbosity minimal` | PASS Unit 160, Proxy 8+1 skip, Poc 3+2 skip |
| TC-L1.1-12 | Frontend build | `npm.cmd run build` in `src/TARA.Console` | PASS |
| TC-L1.1-13 | OpenAPI | `scripts/Export-ManagementOpenApi.ps1` | PASS |

Test evidence reports: `E2E_TEST_REPORT.md`, `CONCURRENCY_TEST_REPORT.md`, `HA_VALIDATION_REPORT.md`, `DNS_TLS_VALIDATION_REPORT.md`, `PERFORMANCE_TEST_REPORT.md`, `SOAK_TEST_REPORT.md`, `SECURITY_REVALIDATION_REPORT.md`, `PHASE_L1_1_REPORT.md`.

Automated accessibility (axe/WCAG) and keyboard-only audit are not yet in the automated suite (manual/basic checks only); add before Production if required by release policy.

## L3 Test Coverage & Evidence (2026-12-28)

| Test Area | Command / Suite | Actual Result |
| --- | --- | --- |
| Full unit/contract suite | `dotnet test tests/TARA.UnitTests/TARA.UnitTests.csproj -c Release --no-build -v minimal` | **Passed 197, Failed 0, Skipped 0** (includes 12 routing engine, 5 L3 API integration, 2 health probe/SSRF tests, OpenAPI contract) |
| Proxy integration | `dotnet test tests/TARA.Proxy.IntegrationTests/TARA.Proxy.IntegrationTests.csproj -c Release --no-build -v minimal` | **Passed 33, Failed 0, Skipped 1** (existing placeholder smoke skip; includes 5 L3 resolver proxy tests) |
| PoC integration | `dotnet test tests/TARA.Poc.IntegrationTests/TARA.Poc.IntegrationTests.csproj -c Release --no-build -v minimal` | **Passed 3, Failed 0, Skipped 2** (existing placeholders) |
| L3 browser E2E (real Chrome/Playwright) | `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Run-TaraLinkL1E2E.ps1 -SkipBuild -Spec e2e/link-l3.spec.ts` | **Passed 2/2** (1.7m; admin CRUD/rules/simulator/experiments/health/history + real proxy resolver trace; viewer permissions + FA/EN RTL/LTR dark/light/mobile; 14 screenshots ignored under artifacts) |
| L2 E2E regression | `... -Spec e2e/link-l2.spec.ts` | **Passed 3/3** (2.1m) |
| Console build | `node node_modules/vite/bin/vite.js build` (or `npm run build`) in `src/TARA.Console` | **Pass**; PWA precache 237 entries |
| OpenAPI snapshot | `scripts/Export-ManagementOpenApi.ps1` + contract test | **Pass**; `docs/API/management-openapi.v1.json` updated including L3 routes/ETag headers |
| Dependency vulnerability scan | `dotnet list TARA.slnx package --vulnerable --include-transitive` | **Clean** (no vulnerable packages across all projects) |
| HTTP/probe real external lab, SQL Server 2022 migration, multi-node snapshot lab, HTTPS load, 24h soak | staging/operational labs | **Pending** (`LINK-OPS-001..011`; local InMemory/SQL LocalDB results are not staging evidence) |

L3 test classes added: `LinkRoutingEngineTests` (determinism/statistical weights/timezone DST/operators/groups/header allowlist/experiments/health/failover/validation/perf), `LinkL3ApiTests` (destination/rule/policy CRUD+ETag+validation, simulator zero side effects, experiment lifecycle/analytics/conversions, health policies/override/history, permissions/isolation), `LinkL3HealthProbeTests` (SSRF/DNS/loopback/metadata/size/timeout), `LinkL3ResolverProxyTests` (rules/stable split/experiment/health failover-fallback-503/access policy/usage confirm/doc route). L3 E2E spec `src/TARA.Console/e2e/link-l3.spec.ts`.

## L4 Addendum (2026-12-28) - L4 Test Plan and Results

### New/Extended Suites
- `tests/TARA.UnitTests/Links/LinkL4ApiTests.cs` (8): policies/inheritance/quota/concurrent creates; applications/ownership/isolation; API consumers auth/scope/rotation/revocation/IP/usage; webhooks HMAC/redaction/retry/DLQ/SSRF/pause/resume/rotation/stats; campaigns/UTM/lifecycle/conversion attribution/idempotency/late/analytics honesty/anti-fraud; notifications test double/dedup/cooldown; scheduled reports CSV+XLSX/auth/notifications; dashboard/usage/automation/viewer restrictions.
- `tests/TARA.UnitTests/Links/LinkL4SdkTests.cs` (3): .NET SDK headers/idempotency/ProblemDetails/no secret leak; safe/idempotent retry only; DI registration.
- `sdk/tara-link-js/test/client.test.mjs` (3, run after local TS build): API key header/parse; ProblemDetails map/no unsafe retry; AbortSignal forwarding.
- `src/TARA.Console/e2e/link-l4.spec.ts` (2): admin workflow incl. dashboard/policies/quotas/apps/ownership/consumers/webhooks/loopback receiver/deliveries/notifications/campaigns/UTM/conversions/reports/docs/automation; viewer/tenant restrictions; EN/FA RTL/LTR/dark/light/mobile; diagnostics checks.
- OpenAPI contract test updated by re-exported snapshot (L4 paths/DTOs/ETag headers/401/403; 199 paths total, 48 L4-related paths).

### L4 Test Scenarios (mapped to backlog/AC)
TC-L4-01 policy inheritance/quota; TC-L4-02 quota concurrency (in-process); TC-L4-03 API consumer lifecycle/scopes/rotation/revocation/IP; TC-L4-04 event fan-out/idempotency; TC-L4-05 webhook signing/SSRF/retry/DLQ/replay/stats; TC-L4-06 notification rules/dedup/test double honesty; TC-L4-07 campaigns/UTM/lifecycle; TC-L4-08 conversion idempotency/attribution/anti-fraud/honesty; TC-L4-09 scheduled reports CSV/XLSX/download auth; TC-L4-10 dashboard/usage/automation/viewer restrictions; TC-L4-11 SDK behavior; TC-L4-12 real browser E2E; TC-L4-13 regression L1/L2/L3; TC-L4-14 OpenAPI/build/vuln scan.

### Actual Results (2026-12-28)
Unit 208/208; Proxy 33 passed +1 skipped; PoC 3 passed +2 skipped; L4 E2E 2/2 standalone; L1 3/3, L2 3/3, L3 2/2 regression standalone; console build pass (253 precache); TS SDK local build + 3 tests; .NET SDK 3 tests; OpenAPI snapshot match; vulnerability scan clean; migration pending-check clean. Details/caveats incl. combined-run L3 shared-DB isolation failure and all Pending operational items are in `L4_TEST_REPORT.md`, `L4_RELEASE_CHECKLIST.md`, `L4_SECURITY_REVIEW.md`.

## RC Addendum (2026-12-28)

New RC tests executed:
- `LinkRcCoordinationTests` (8, LocalDB): SQL row claim exclusivity/lease expiry/renew/fencing, WorkerLeases exclusive expiry/renew, secret key-ring rotation/legacy/tamper, RASA SSRF loopback/metadata block, concurrent hard link/domain/webhook quotas across two hosts, API consumer shared quota across two hosts.
- `LinkL4SdkIntegrationTests` (1): .NET SDK against real Management API pipeline CRUD/ETag/idempotency/pagination/disable-enable/auth/validation/403/429/cancellation.
- TS SDK unit 4 (including pre-aborted signal) + local real API lab 10 checks.
- Combined E2E all specs 10/10 (L3 locator isolation fix); HA lab 15/15; two-process SQL lab 9/9; local rate profiles 100/500/1000/2000 analytics-off + 1000 analytics-on.
Actual results in `FINAL_BUILD_REPORT.md`, `FINAL_REGRESSION_TEST_REPORT.md`, `DISTRIBUTED_WORKERS_VALIDATION.md`, `DISTRIBUTED_QUOTAS_VALIDATION.md`, `SDK_VALIDATION_REPORT.md`, `FINAL_PERFORMANCE_ASSESSMENT.md`, `FINAL_HA_VALIDATION_REPORT.md`. Remaining operational tests Pending.

## RC.1 Test Stability Addendum (2026-12-28)

- Frozen RC.1 re-run stability investigation recorded in TEST_STABILITY_REPORT.md: QR random-URL test 19/20 isolated pass (deterministic raw URL/size renderer edge case, size 512 uneven module scaling; RC1-TS-01), 100ms loopback probe test 20/20 isolated + 10/10 CPU-stress pass but failed once under full parallel suite (timer/threadpool margin; RC1-TS-02), notification polling test 29/30 isolated pass (Any-Simulated early exit race; RC1-TS-03). Full solution runs: 6 in freeze mission (1 notification failure/5 pass); 9 total frozen-lineage runs 3 failures/6 pass, each 216/217 single flaky test, Proxy/PoC always pass. No test skipped/removed/relaxed and no RC.1 source/package changed; fixes recommended in versioned 1.0.0-rc.2 after owner approval/changelog.