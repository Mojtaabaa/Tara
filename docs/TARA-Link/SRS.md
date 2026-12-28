# مشخصات نیازمندی نرم‌افزار (SRS) — TARA Link

> نسخه: L0 / 2026-12-27 — وضعیت: طراحی و برنامه‌ریزی‌شده  
> شناسه‌ها ثابت هستند؛ هر نیازمندی به Work Item در `PRODUCT_BACKLOG.md` و سناریوی آزمون در `TEST_PLAN.md` نگاشت دارد.  
> «سامانه باید» + معیار پذیرش؛ جزئیات قواعد در `BUSINESS_RULES.md` و معماری در `SAD.md`.

## ۱. نیازمندی‌های عمومی

| شناسه | نیازمندی | معیار پذیرش | فاز |
| --- | --- | --- | --- |
| SRS-LINK-001 | ماژول داخل همان Solution/Processهای موجود با Flag پیش‌فرض خاموش در Production باشد | `Tara:Link:Enabled=false`, `ResolverEnabled=false`؛ Regression صفر | L1 |
| SRS-LINK-002 | Authentication/Authorization/Tenant/Audit موجود دوباره پیاده‌سازی نشود | استفاده از JWT/OIDC/mTLS، Audit/Activity، Tenants | L1 |
| SRS-LINK-003 | APIها Stable/Additive با Problem Details، Correlation ID و OpenAPI باشند | تست Contract و OpenAPI Snapshot | L1 |
| SRS-LINK-004 | همه زمان‌ها UTC ذخیره و در UI شمسی/میلادی نمایش داده شوند | تست/UI | L1 |
| SRS-LINK-005 | UI فارسی/انگلیسی، RTL/LTR، Dark/Light، Responsive و Permission-Aware باشد | تست UI/بررسی | L1+ |
| SRS-LINK-006 | هر تغییر قابل Rollback با مستندات و Audit باشد | تست Rollback/Flag | L1+ |

## ۲. نیازمندی‌های L1 — URL Shortener MVP

| شناسه | نیازمندی | معیار پذیرش | Work Item |
| --- | --- | --- | --- |
| L1-REQ-001 | مدیریت دامنه: چند دامنه/Subdomain، Default Environment/Tenant، اختصاص Tenant، فعال/غیرفعال، یکتایی، جلوگیری از حذف دارای لینک | API/پنل؛ 409 برای تکراری/حذف ممنوع | LINK-L1-004 |
| L1-REQ-002 | تأیید مالکیت دامنه با DNS TXT یا Admin Approval و نمایش DNS/Health/Certificate Metadata | Pending→Verified؛ Audit | LINK-L1-005 |
| L1-REQ-003 | ایجاد لینک با Slug خودکار امن یا Custom؛ Collision و هم‌زمانی؛ Reserved؛ طول/الفبا؛ Case-Insensitive؛ عدم استفاده مجدد فوری | تست‌های Slug/Concurrency | LINK-L1-003, 006 |
| L1-REQ-004 | ویرایش مقصد/عنوان/توضیح؛ فعال/غیرفعال؛ حذف منطقی/بازیابی؛ Duplicate؛ اعتبار زمانی؛ تاریخ ایجاد/تغییر؛ سازنده/ویرایشگر | API CRUD + ETag | LINK-L1-006, 007 |
| L1-REQ-005 | فیلتر/جست‌وجو/مرتب‌سازی/Pagination سمت سرور؛ Category و Tag؛ Bulk Enable/Disable | API/UI؛ تست فیلتر | LINK-L1-006, 007, 008 |
| L1-REQ-006 | Policy Query String: پیش‌فرض عدم انتقال؛ AllowList؛ Fixed؛ UTM؛ Priority؛ حذف Query ورودی | تست TC-21 | LINK-L1-009 |
| L1-REQ-007 | اعتبارسنجی URL: فقط HTTP/HTTPS؛ ممنوعیت UserInfo/Scheme خطرناک/کنترل کاراکتر/Header Injection؛ جلوگیری از Loop؛ Allowlist داخلی | تست TC-03, 24, 25 | LINK-L1-003, 009 |
| L1-REQ-008 | Resolver در Data Plane: تشخیص دامنه، Slug، بررسی وضعیت/اعتبار، Redirect (302 پیش‌فرض؛ 301/303/307/308)، GET/HEAD، عدم Proxy به مقصد | تست Proxy Integration | LINK-L1-011, 012 |
| L1-REQ-009 | پاسخ‌ها: 404 ناموجود؛ 410/404 غیرفعال/منقضی؛ 429 Rate Limit؛ 503 زیرساخت؛ 405 Method؛ صفحات برند FA/EN بدون افشای داخلی | تست Resolver | LINK-L1-012 |
| L1-REQ-010 | عدم تداخل با مسیرهای موجود TARA و YARP | Regression + تست Host رزرو | LINK-L1-011 |
| L1-REQ-011 | Snapshot/LKG لینک هم‌نسخه با Publish/Rollback و Readiness | تست Snapshot/Rollback/Readiness | LINK-L1-010, 011 |
| L1-REQ-012 | Analytics پایه: ثبت غیرهمزمان کلیک/خطا، داشبورد و گزارش پایه per-link/Environment، عدم بلاک Redirect | تست Analytics/UI | LINK-L1-013 |
| L1-REQ-013 | RBAC/Permission سمت سرور، Tenant Isolation، Audit و Redaction فیلدهای حساس | تست Permission/Tenant/Redaction | LINK-L1-014 |
| L1-REQ-014 | Idempotency در Create/Bulk/Domain و Optimistic Concurrency در Update/Delete | تست TC-18..20 | LINK-L1-006, 007, 004 |
| L1-REQ-015 | پنل MVP: داشبورد، لیست با ستون‌های الزامی، ایجاد ساده/پیشرفته، ویرایش، جزئیات، دامنه‌ها، دسته‌ها، تنظیمات | تست UI/API | LINK-L1-015, 016 |
| L1-REQ-016 | Observability: متریک‌های پایه، `/health/details` داخلی، Correlation، PRTG doc | بررسی متریک/Health | LINK-L1-017 |
| L1-REQ-017 | Rate Limit Redirect و API پایه با 429/Retry-After | تست Rate Limit | LINK-L1-006, 011 |

## ۳. نیازمندی‌های L2 — Advanced

| شناسه | نیازمندی | معیار پذیرش | Work Item |
| --- | --- | --- | --- |
| L2-REQ-001 | QR برای هر لینک: خودکار، Preview، PNG/SVG، اندازه/رنگ/Margin/ECC/لوگو/شفاف/Template، Bulk ZIP | تست Decode و API | LINK-L2-001, 002 |
| L2-REQ-002 | QR همیشه Short URL را Encode کند؛ تغییر مقصد QR را باطل نکند | تست TC-35 | LINK-L2-001 |
| L2-REQ-003 | لینک رمزدار با Hash امن، صفحه تأیید، عدم Redirect بدون رمز، عدم ذخیره Plain | تست TC-37 | LINK-L2-003 |
| L2-REQ-004 | Single-Use/Limited-Use اتمیک در چند Node؛ HEAD/Bot مصرف نمی‌کند؛ Interstitial برای حساس | تست TC-38, 39 | LINK-L2-004 |
| L2-REQ-005 | محدودیت تعداد کلیک، بازه زمانی، روز/ساعت، IP Allow/Deny، کشور (GeoIP اختیاری)، Device/Browser | تست TC-39/L2 | LINK-L2-005 |
| L2-REQ-006 | Analytics کامل: Clicks، Unique تقریبی، موفق/ناموفق/منقضی/غیرفعال/Slug نامعتبر، ابعاد زمان/دامنه/Tenant/Category/کشور/مرورگر/OS/دستگاه/Referrer/UTM/Bot، P95/P99 | تست TC-43 | LINK-L2-006, 007 |
| L2-REQ-007 | پردازش غیرهمزمان؛ RabbitMQ در صورت وجود؛ قطع آن Redirect را متوقف نکند؛ Buffer محدود؛ Drop Metric؛ Dedup؛ Retention | تست TC-41, 42 | LINK-L2-006 |
| L2-REQ-008 | حریم خصوصی Analytics: عدم ذخیره IP کامل/Query حساس/Token/PII؛ VisitorKey روزانه | بازرسی داده/تست | LINK-L2-006, 007 |
| L2-REQ-009 | داشبورد کامل و گزارش‌ها با فیلتر Domain/Tenant/Category/Tag، بازه سفارشی، CSV/Excel، مقایسه بازه، وضعیت Redis/Cache/Queue | تست UI/API | LINK-L2-008 |
| L2-REQ-010 | Bulk/Import/Export با Preview/Validation/Progress/Error Report/Duplicate Policy و Background Job؛ محافظت Formula Injection | تست TC-45..47 | LINK-L2-009, 010 |
| L2-REQ-011 | Cache امن با کلید Domain/Slug/Tenant/Version، Invalidation، Negative Cache کوتاه، Stampede Protection، محدودیت حافظه، حساس‌ها بدون Cache، متریک Hit/Miss | تست TC-44 | LINK-L2-011 |
| L2-REQ-012 | بهینه‌سازی مسیر Redirect و آزمون Load/Stress/Soak و مقایسه با Baseline | گزارش TC-48, 49 | LINK-L2-012 |
| L2-REQ-013 | سیاست امنیتی Blocklist/Quarantine/Abuse Report/غیرفعال‌سازی فوری | تست TC-24/L2 | LINK-L2-013 |
| L2-REQ-014 | UI کامل L2 و تست‌های خودکار فاز | UI + CI | LINK-L2-014, 015 |

## ۴. نیازمندی‌های L3 — Smart Routing

| شناسه | نیازمندی | معیار پذیرش | Work Item |
| --- | --- | --- | --- |
| L3-REQ-001 | چند مقصد: Primary/Secondary/Fallback، Priority/Weight، Enable/Disable، Schedule، HealthStatus، Policy | API/Resolver | LINK-L3-001 |
| L3-REQ-002 | Rule Engine: Country/Region/Browser/OS/Device/Language/UA/IP/Day/Time/Campaign/UTM/Query/Referrer/Header مجاز؛ AND/OR/NOT/Group/Priority/Enabled/Start/End/Target | تست TC-50 | LINK-L3-002, 003 |
| L3-REQ-003 | بدون اجرای کد دلخواه؛ Header/Query کاربر مبنای دسترسی امنیتی نیست | Review/تست | LINK-L3-002, 012 |
| L3-REQ-004 | الگوریتم‌ها: Priority، Weighted Random، WRR، Stable/Consistent Hash، Percentage، Time-based، Manual؛ Least Requests فقط با Telemetry معتبر | تست آماری/Unit | LINK-L3-003 |
| L3-REQ-005 | Rule Simulator/Preview و اعتبارسنجی Rule | تست TC-53 | LINK-L3-004 |
| L3-REQ-006 | A/B: Experiment/Variant/Weight/Start/End/Start/Pause/Rollback/Report؛ Conversion Event معتبر؛ کلیک ≠ Conversion | تست TC-56 | LINK-L3-005 |
| L3-REQ-007 | Health Check: Active/Passive، Status/Timeout/ResponseTime، Interval/Threshold/Recovery/Cooldown، Fallback، History، Alert | تست TC-54 | LINK-L3-006, 007 |
| L3-REQ-008 | SSRF Prevention: اعتبارسنجی Host/DNS/IP در زمان اتصال، ممنوعیت Metadata/Loopback/Link-Local، کنترل Private، Redirect/TTL/Size، DNS Rebinding | تست TC-55 | LINK-L3-006, 012 |
| L3-REQ-009 | مقصد خارجی Health پیش‌فرض خاموش؛ Passive از Redirect نتیجه نمی‌گیرد؛ همه ناسالم → Fallback یا 503 | تست TC-54 | LINK-L3-006, 007 |
| L3-REQ-010 | تغییر Rule بدون Downtime، Rollback نسخه، قطع Control Plane طبق HA/Snapshot | تست TC-57 | LINK-L3-008 |
| L3-REQ-011 | صفحات مدیریتی L3: Smart Links، Destinations، Rules، Builder، Simulator، Experiments، Health، Routing Analytics/History | UI/API | LINK-L3-010 |
| L3-REQ-012 | Headers در Rule فقط Allowlist و Audit؛ Tenant Isolation در Rule/Destination/Experiment/Health | تست Security | LINK-L3-012 |

## ۵. نیازمندی‌های L4 — Enterprise

| شناسه | نیازمندی | معیار پذیرش | Work Item |
| --- | --- | --- | --- |
| L4-REQ-001 | Tenant Policy: Default Domain/Expiry، Quota لینک/ساخت در دقیقه/API/Analytics، ServiceEnabled، Blocklist/Allowlist، Retention | تست TC-58, 59 | LINK-L4-001, 002 |
| L4-REQ-002 | Quota اتمیک در همزمانی؛ گزارش مصرف تفکیکی؛ 429/409 مناسب | تست Concurrency | LINK-L4-002, 012 |
| L4-REQ-003 | رویدادهای `tara.link.*` با Envelope استاندارد، Outbox/Inbox، Dedup، Idempotent، بدون Secret | تست TC-60 | LINK-L4-003 |
| L4-REQ-004 | Webhook: Subscription/Event/Secret/Signature/Timestamp/Replay/Retry/Backoff/DLQ/History/Manual Retry/Test/Last Status/Concurrency | تست TC-61 | LINK-L4-004 |
| L4-REQ-005 | Webhook مشمول SSRF Guard و خارج از مسیر Redirect | تست TC-55 | LINK-L4-004 |
| L4-REQ-006 | API Consumer: Registration/API Key/OAuth در صورت پشتیبانی/Scope/Rotation/Expiry/Quota/Usage/IP/Restriction/Revoke/Audit | تست TC-62 | LINK-L4-005 |
| L4-REQ-007 | Campaign: Name/Owner/UTM/لینک‌ها/زمان/تحلیل/مقایسه/Export/Scheduled/اعلان RASA | تست TC-63 | LINK-L4-006 |
| L4-REQ-008 | یکپارچگی RASA (لینک قبل SMS/Email، اتصال Notification/Message/Campaign، رویداد کلیک، اعتبار، عدم وابستگی اجباری) | Mock + E2E یا Pending مستند | LINK-L4-008 |
| L4-REQ-009 | یکپارچگی JAM/LMS/TMS/RAAVI/CDN با API/SDK و عدم دور زدن AuthZ مقصد | Contract/نمونه + E2E حداقل یکی | LINK-L4-007, 009, 010 |
| L4-REQ-010 | UI Enterprise: Campaigns/Integrations/Webhooks/Consumers/Tenant Policies/Security/Usage | تست UI/API | LINK-L4-011, 012 |
| L4-REQ-011 | Observability/DR/PRTG/Runbook/Backup/Restore/Rolling Upgrade | تست Chaos/DR | LINK-L4-014 |

## ۶. نیازمندی‌های غیرعملکردی (NFR)

| شناسه | نیازمندی | هدف/سنجه | فاز |
| --- | --- | --- | --- |
| NFR-LINK-001 | عدم وابستگی Hot Path به SQL/Control Plane/RabbitMQ | تست قطع وابستگی؛ Redirect ادامه دارد | L1 |
| NFR-LINK-002 | سربار Resolver روی Proxy موجود | P95 ≤ 5ms و P99 ≤ 10ms در پروفایل PoC (مطابق NFR-02 مرجع)؛ مقایسه قبل/بعد | L1/L2 |
| NFR-LINK-003 | ظرفیت و مقیاس | پروفایل‌های 100/1k/5k/10k RPS با ثبت شرایط | L2 |
| NFR-LINK-004 | پایداری حافظه و صف | Soak 24h بدون رشد نامحدود | L2 |
| NFR-LINK-005 | Cache Hit Ratio | هدف قابل تنظیم/گزارش (پیشنهاد ≥ 90% برای لینک‌های پرترافیک) | L2 |
| NFR-LINK-006 | امنیت | Zero Critical/High باز؛ همه کنترل‌های Threat Model | L1+ |
| NFR-LINK-007 | دسترس‌پذیری HA | Active-Active، LKG، قطع Node/Control Plane مطابق معماری TARA | L1/L3 |
| NFR-LINK-008 | شفافیت و Audit | همه Writeها Audit؛ بدون Secret | L1+ |
| NFR-LINK-009 | حریم خصوصی | بدون IP کامل/Query حساس در Analytics/Log | L1/L2 |
| NFR-LINK-010 | دسترس‌پذیری UI | WCAG پایه، Keyboard Navigation، FA/EN/RTL/LTR/Dark/Light | L1+ |
| NFR-LINK-011 | قابلیت نگهداری | Modular، تست‌پذیر، بدون Duplication غیرضروری، مستند ADR | L1+ |
| NFR-LINK-012 | قابلیت استقرار | Windows Service/IIS موجود، Config فقط در sandbox/Config امن، Rollback مستند | L1+ |

## ۷. قواعد و محدودیت‌های سیستمی

- همه شناسه‌های عمومی (Link/Domain/Category/Tag/Job/Event) `Guid` هستند.
- Slugهای عمومی از شناسه ترتیبی استفاده نمی‌کنند.
- هیچ Secret در Log/Snapshot/Export/Audit/Fixture نیست.
- Authorization همیشه در Backend اعمال می‌شود؛ UI جایگزین نیست.
- Feature Flag پیش‌فرض خاموش است؛ تغییرات Production بدون تأیید اجرا نمی‌شود.
- Database Migration مخرب ممنوع؛ Migrationها Additive و با برنامه Rollback.

## ۸. ماتریس Traceability خلاصه

| فاز | Backlog | Acceptance | Test | ADR |
| --- | --- | --- | --- | --- |
| L1 | LINK-L1-001..020 | AC-L1-01..20 | TC-01..34, 66..68 | 01, 02, 03, 04, 07, 08, 12 |
| L2 | LINK-L2-001..016 | AC-L2-01..17 | TC-35..49, 66..68 | 05, 06, 10 |
| L3 | LINK-L3-001..014 | AC-L3-01..14 | TC-50..57, 66..68 | 09 |
| L4 | LINK-L4-001..015 | AC-L4-01..14 | TC-55, 58..68 | 11 |

## L4 Addendum (2026-12-28) - L4 Requirements

| ID | Requirement | Phase | Verification / Status |
| --- | --- | --- | --- |
| SRS-LINK-L4-001 | Environment/tenant enterprise policies with non-weakening inheritance, validation, CRUD/effective/usage APIs and ETag concurrency | L4 | Implemented / Automatically Tested (`LinkL4ApiTests`) |
| SRS-LINK-L4-002 | Quotas for links, domains, destinations, rules, QR, bulk rows, exports, webhooks, API requests with 409/429/Retry-After and explicit process-local concurrency limitation | L4 | Implemented / Automatically Tested; multi-node Pending |
| SRS-LINK-L4-003 | Scoped API consumer credentials with one-time secret, hash storage, rotation/revocation/expiry/IP allowlist/usage, environment/tenant scoping | L4 | Implemented / Automatically Tested / E2E rotation check |
| SRS-LINK-L4-004 | Lifecycle events via existing outbox/envelope; event catalog; idempotent webhook and notification fan-out | L4 | Implemented / Automatically Tested / Locally Validated; real RabbitMQ Pending |
| SRS-LINK-L4-005 | Webhook subscriptions/deliveries with encrypted secret, HMAC-SHA256 signing, SSRF-safe pinned delivery, retries, circuit breaker, DLQ, manual replay, test send, stats | L4 | Implemented / Automatically Tested / E2E loopback receiver; external/staging Pending |
| SRS-LINK-L4-006 | RASA-compatible notification rules/history with dedup/cooldown/retry; test double emits `Simulated` and never `Sent` | L4 | Implemented / Automatically Tested / E2E Simulated history; real RASA Pending |
| SRS-LINK-L4-007 | Campaign lifecycle, default UTM, UTM builder, link attach/detach, honest conversion-aware analytics | L4 | Implemented / Automatically Tested / E2E |
| SRS-LINK-L4-008 | Goal conversion recording with visitor hash only, idempotency/external ID, last/first click attribution, late flag, per-visitor hourly limit, honest `Not Available` rate | L4 | Implemented / Automatically Tested / E2E |
| SRS-LINK-L4-009 | Scheduled reports (frequencies, timezone, scopes, CSV/XLSX, DownloadOnly/Rasa) reusing existing export/report pipeline with permission split view vs export | L4 | Implemented / Automatically Tested / E2E CSV download; real RASA delivery Pending |
| SRS-LINK-L4-010 | Lifecycle automation: expiry disable, expiring events once/hour, optional archive, policy violation detection/optional quarantine, report-only inactive identification, no auto-purge | L4 | Implemented / Automatically Tested / E2E run; DR/soak Pending |
| SRS-LINK-L4-011 | Enterprise dashboard/usage/quota utilization + L4 Vue/Vuetify pages with permission/feature-aware UI, EN/FA RTL/LTR, dark/light, mobile | L4 | Implemented / Locally Validated (Playwright) |
| SRS-LINK-L4-012 | .NET 10 and TypeScript SDKs + developer docs with API key/bearer providers, ProblemDetails mapping, idempotency/ETag, safe retries, no browser secrets | L4 | Implemented / Automatically Tested (.NET 3 tests); TS locally built + 3 tests; not published |
| SRS-LINK-L4-013 | Feature flags default off, OpenAPI contract/ETag docs, regression preservation, no new packages | L4 | Implemented / Verified by build/OpenAPI/vuln scan/regression |

## RC Hardening Addendum (2026-12-28)

- Hard quotas now have SQL Server transactional `sp_getapplock` serialization across Management API processes; process-local fallback explicitly test-only; global client rate limiter remains per-node (Redis distributed Pending).
- Workers now have atomic claims (`ClaimedBy/ClaimToken/ClaimedUntilUtc`, concurrency-token fencing) and resource leases; at-least-once external delivery semantics retained, no exactly-once claim.
- Webhook secret protection supports key-id envelope + previous key ring legacy fallback; RASA HTTP adapter uses shared SSRF policy/DNS pinning/bounded response; tenant-scoped automation forbidden and inactive/dashboard usage/analytics aggregates tenant-filtered.
- SDK additions: .NET enable/disable + real API integration test; TS pre-aborted AbortSignal fix + real API lab. E2E isolation fixed; combined L1-L4 suite passes 10/10.
- Verification results/statuses: `FINAL_BUILD_REPORT.md`, `FINAL_REGRESSION_TEST_REPORT.md`, `DISTRIBUTED_WORKERS_VALIDATION.md`, `DISTRIBUTED_QUOTAS_VALIDATION.md`, `SDK_VALIDATION_REPORT.md`, `FINAL_PERFORMANCE_ASSESSMENT.md`, `FINAL_HA_VALIDATION_REPORT.md`, `FINAL_DEVELOPMENT_ACCEPTANCE.md`. Staging/Production gates remain Pending.