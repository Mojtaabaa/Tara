# برنامه آزمون و معیار پذیرش

> TARA | نسخه 0.1 | پیشنهادی برای تصویب | 2026-12-21

## راهبرد
Unit برای policy و validation؛ Integration برای YARP واقعی و SQL Server 2022؛ E2E با Vue و دو backend stub؛ Security برای auth/SSRF/headers؛ Performance برای مقایسه direct و proxy؛ Chaos برای قطع مقصد/SQL/Control Plane/Node و broker. همه داده‌ها synthetic و تست فشار فقط محیط مجاز. وضعیت همه آزمون‌ها «اجرا نشده» است.
## محیط و روش
Windows Server 2022، Kestrel Windows Service، IIS Backend، SQL Server 2022 مستقل. TLS on/off صرفاً سناریوی تست؛ سخت‌افزار، نسخه runtime/YARP، topology، RTT، payload، keep-alive، logging level ثبت شود. warmup 5 دقیقه، steady 15 دقیقه، ramp 5 دقیقه، حداقل 3 تکرار. تست HTTP کوچک، payload 1MB، فایل 1GB، WebSocket و request mix جدا. ابزار k6 یا NBomber؛ latency overhead با benchmark هم‌شرایط و تفاوت percentile (تقریبی) و tracing نمونه بررسی شود. Soak 24h؛ monitoring CPU/RAM/GC/RPS/5xx/P95/P99 و queue.
## ماتریس ردیابی و پذیرش همه فازها
### فاز 0
| Test ID | نیازمندی | سناریوی اجرا و نتیجه مورد انتظار |
| --- | --- | --- |
| TC-P0-01 | P0-01 | تست مقایسه ARR و Kestrel؛ انتخاب با ADR |
| TC-P0-02 | P0-02 | HTTP/1.1 و HTTP/2 و WebSocket و Streaming با تست واقعی |
| TC-P0-03 | P0-03 | ADR، ERD، Threat Model و معیار پذیرش تأیید شوند |
| TC-P0-04 | P0-04 | Baseline مستقیم و پروکسی با مشخصات سخت‌افزار ثبت شود |

### فاز 1
| Test ID | نیازمندی | سناریوی اجرا و نتیجه مورد انتظار |
| --- | --- | --- |
| TC-P1-01 | P1-01 | Build و تست و اسکن وابستگی در CI موفق |
| TC-P1-02 | P1-02 | مسیر منطبق به Cluster درست؛ مسیر نامنطبق 404 |
| TC-P1-03 | P1-03 | چند مقصد معتبر؛ شناسه یکتا و حذف دارای ارجاع ممنوع |
| TC-P1-04 | P1-04 | توزیع و انتخاب مقصد سالم طبق سیاست |
| TC-P1-05 | P1-05 | نسبت وزنی در بار پایدار با تلورانس ۵ واحد درصد |
| TC-P1-06 | P1-06 | ۳ خطای فعال و ۲ موفقیت؛ همه ناسالم 503 بدون fallback |
| TC-P1-07 | P1-07 | گواهی معتبر؛ خطای TLS رد؛ محدودیت‌ها و timeout تفکیک شوند |
| TC-P1-08 | P1-08 | ارتقای پروتکل و فایل بزرگ بدون buffering کامل |
| TC-P1-09 | P1-09 | کوکی امن و سیاست مقصد حذف‌شده؛ کلید مشترک در HA |
| TC-P1-10 | P1-10 | جعل هدر ورودی مؤثر نباشد؛ مسیر بازنویسی دقیق |
| TC-P1-11 | P1-11 | مهاجرت تکرارپذیر و عدم مراجعه SQL در مسیر درخواست |
| TC-P1-12 | P1-12 | تنظیم نامعتبر رد؛ ترافیک با نسخه قبلی ادامه یابد |
| TC-P1-13 | P1-13 | قطع Control Plane و restart با Snapshot معتبر؛ نسخه خراب رد |
| TC-P1-14 | P1-14 | مقصد غیرفعال هیچ درخواست جدید نگیرد |
| TC-P1-15 | P1-15 | Viewer حق تغییر ندارد، 403؛ Audit تغییر و actor ثبت شود |
| TC-P1-16 | P1-16 | RTL/LTR، مدیریت Route/Cluster و نمایش وضعیت نسخه |
| TC-P1-17 | P1-17 | RPS و 5xx و latency و health ثبت؛ اطلاعات حساس حذف |
| TC-P1-18 | P1-18 | نصب/ارتقا/حذف امن؛ حساب کم‌اختیار، بازیابی تنظیم |
| TC-P1-19 | P1-19 | Import بدون secrets؛ درخواست جدید به مقصد draining نرود |
| TC-P1-20 | P1-20 | تست‌های P0 موفق، ۲۴ ساعت soak، تصمیم Go/No-Go |

### فاز 2
| Test ID | نیازمندی | سناریوی اجرا و نتیجه مورد انتظار |
| --- | --- | --- |
| TC-P2-01 | P2-01 | قطع یک Node با ورودی افزونه؛ ظرفیت N-1 تایید |
| TC-P2-02 | P2-02 | Node نسخه قدیمی را گزارش دهد؛ انتشار سازگار و idempotent |
| TC-P2-03 | P2-03 | سوییچ با runbook و عملیات CLI مجاز |
| TC-P2-04 | P2-04 | اتصال جدید متوقف؛ اتصال موجود تا deadline؛ rollback |
| TC-P2-05 | P2-05 | مقصد ناپایدار با cooldown خارج و بازگردد |
| TC-P2-06 | P2-06 | POST بدون idempotency بازپخش نشود؛ budget محدود |
| TC-P2-07 | P2-07 | ثبات هش و وزن آزمون شود؛ حذف مقصد به درستی |
| TC-P2-08 | P2-08 | بازیابی نسخه و گواهی؛ قطع SQL/Node/Control Plane |

### فاز 3
| Test ID | نیازمندی | سناریوی اجرا و نتیجه مورد انتظار |
| --- | --- | --- |
| TC-P3-01 | P3-01 | issuer/audience/expiry و revoke تست؛ secret لاگ نشود |
| TC-P3-02 | P3-02 | ورود و نقش با IdP مورد تأیید |
| TC-P3-03 | P3-03 | سهمیه مجزا؛ 429 و Retry-After؛ هویت tenant معتبر |
| TC-P3-04 | P3-04 | سقف صف و سیاست قطع Redis برای هر policy |
| TC-P3-05 | P3-05 | preflight و trace propagation بدون افشای secrets |
| TC-P3-06 | P3-06 | ثبت با هویت معتبر؛ مقصد خارج allowlist رد |
| TC-P3-07 | P3-07 | خرابی broker روی proxy اثر نگذارد؛ dedup و cooldown |
| TC-P3-08 | P3-08 | فقط عملیات allowlist شده؛ Audit و تأیید و نتیجه |
| TC-P3-09 | P3-09 | فیلترهای tenant و RBAC سمت سرور اعمال شود |
| TC-P3-10 | P3-10 | EWMA و warmup و جلوگیری از نوسان |

### فاز 4
| Test ID | نیازمندی | سناریوی اجرا و نتیجه مورد انتظار |
| --- | --- | --- |
| TC-P4-01 | P4-01 | وزن صفر/۱۰۰ و rollout با rollback خودکار/دستی |
| TC-P4-02 | P4-02 | فقط مسیر و داده مجاز؛ پاسخ shadow به کاربر نرسد |
| TC-P4-03 | P4-03 | عدم نشت tenant؛ جدا بودن Test و Production |
| TC-P4-04 | P4-04 | تست site failover و مسیر نصب کانتینر |
| TC-P4-05 | P4-05 | P95/P99 و 5xx و availability با بازه و denominator مشخص |
| TC-P4-06 | P4-06 | cache key امن؛ پاسخ خصوصی و Authorization پیش‌فرض cache نشوند |
| TC-P4-07 | P4-07 | integration TLS معتبر و trusted forwarding |
| TC-P4-08 | P4-08 | plan/validate/apply، تأیید تغییر Production و rollback |
| TC-P4-09 | P4-09 | فقط داده مجاز tenant و تجمیع معتبر |

### فاز 5
| Test ID | نیازمندی | سناریوی اجرا و نتیجه مورد انتظار |
| --- | --- | --- |
| TC-P5-01 | P5-01 | bounds، cooldown، shadow mode و manual override |
| TC-P5-02 | P5-02 | metric stale لحاظ نشود؛ fallback به policy ثابت |
| TC-P5-03 | P5-03 | ارزیابی replay با false-positive و threshold قابل تنظیم |
| TC-P5-04 | P5-04 | پیشنهاد دلیل و زمان و confidence قابل توضیح |
| TC-P5-05 | P5-05 | read-only پیش‌فرض؛ داده حساس redact؛ هیچ LLM در hot path |
| TC-P5-06 | P5-06 | تأیید انسانی، kill switch، Audit و rollback |
## سناریوهای بحرانی تفصیلی
| آزمون | پیش‌شرط و عملیات | انتظار |
| --- | --- | --- |
| TC-CRIT-01 / P1-06 | ۳ مقصد؛ هر ۳ readiness=503؛ ارسال 100 درخواست بعد threshold | همه 503 از proxy؛ صفر forwarding به مقاصد ناسالم |
| TC-CRIT-02 / P1-13 | نسخه معتبر 10؛ قطع SQL/API؛ restart Node | نسخه 10 از LKG؛ route سالم ادامه؛ بدون LKG readiness=503 |
| TC-CRIT-03 / P1-12 | publish draft با cluster گمشده، checksum اشتباه یا schema ناسازگار | رد؛ active version تغییر نکند؛ audit/ACK Failed |
| TC-CRIT-04 / P1-15 | Viewer تلاش publish؛ Admin با ETag stale؛ node A ACK برای B | 403، 412، 403؛ هیچ تغییر فعال |
| TC-CRIT-05 / P1-10 | ارسال X-Forwarded-For جعلی از public و درخواست URI خارج allowlist | هدر جعلی حذف؛ مقصد ناامن reject |
| TC-CRIT-06 / P1-08 | فایل 1GB با Range و قطع client؛ WebSocket پایدار | 206 صحیح؛ RAM بدون buffer کامل؛ cancellation upstream |
| TC-CRIT-07 / P2-04 | در بار N-1 یک Node drain و stop؛ اتصال طولانی | request جدید به node نرود؛ پایان در deadline؛ reconnect ثبت |
| TC-CRIT-08 / P2-06 | POST ثبت داده با timeout بعد commit؛ retry روشن | بدون idempotency بازپخش نشود؛ یک اثر business |
| TC-CRIT-09 / P3-07 | broker قطع؛ ترافیک جاری؛ بازیابی و دریافت duplicate | traffic بدون افزایش معنادار؛ retry outbox و یک اعلان |
| TC-CRIT-10 / P3-03 | tenant A سقف را پر کند؛ B درخواست دهد؛ Redis قطع | A=429؛ B مستقل؛ سیاست outage دقیقاً اعمال شود |
| TC-CRIT-11 / P4-01 | Canary=5% با 5xx بالا؛ rollback | وزن Canary به صفر، نسخه stable؛ audit |
| TC-CRIT-12 / P5-01 | metric stale و تغییر وزن جهشی، kill switch | fallback ثابت؛ bounded ramp/cooldown؛ AI خاموش |
## معیار خروج و گزارش
همه P0 فاز pass؛ هیچ نقص Severity Critical/High حل‌نشده؛ P1 با waiver مکتوب و تاریخ اصلاح؛ Security sign-off و restore rehearsal. گزارش هر تست: ID، نسخه build، محیط، زمان UTC، ورودی، expected، actual، logs/trace redacted، Pass/Fail/Blocked، defect ID و مالک. P95/P99 و اهداف 10k/20k مستقل؛ ظرفیت تضمین‌شده فقط پس از تست مشتری. برای HA، outage واقعی و successful requests در پنجره تعریف‌شده گزارش شوند.
