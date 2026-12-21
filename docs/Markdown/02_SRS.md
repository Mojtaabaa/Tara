# مشخصات نیازمندی نرم‌افزار (SRS)

> TARA | نسخه 0.1 | پیشنهادی برای تصویب | 2026-12-21

## قرارداد و سطح الزام
شناسه‌های P0-01 تا P5-06 در همه فایل‌ها ثابت هستند؛ هر بسته کار شامل یک گروه قابلیت و معیار پذیرش است. P0/P1/P2 ستون اولویت است. همه رفتارها پیش‌فرض پیشنهادی‌اند مگر صریحاً مصوب شوند.
## نیازمندی‌های عملکردی و پذیرش
### فاز 0: تحلیل و اثبات امکان‌پذیری
| شناسه | اولویت | سامانه باید | معیار پذیرش |
| --- | --- | --- | --- |
| P0-01 | P0 | معماری و PoC YARP | تست مقایسه ARR و Kestrel؛ انتخاب با ADR |
| P0-02 | P0 | پروتکل‌ها و بار نمونه | HTTP/1.1 و HTTP/2 و WebSocket و Streaming با تست واقعی |
| P0-03 | P0 | مدل داده، قرارداد سلامت و تهدید | ADR، ERD، Threat Model و معیار پذیرش تأیید شوند |
| P0-04 | P0 | تعیین ظرفیت و SLA پایلوت | Baseline مستقیم و پروکسی با مشخصات سخت‌افزار ثبت شود |

### فاز 1: هسته MVP
| شناسه | اولویت | سامانه باید | معیار پذیرش |
| --- | --- | --- | --- |
| P1-01 | P0 | اسکلت Solution و CI | Build و تست و اسکن وابستگی در CI موفق |
| P1-02 | P0 | موتور Proxy و مسیریابی Host و Path | مسیر منطبق به Cluster درست؛ مسیر نامنطبق 404 |
| P1-03 | P0 | مدل Cluster و Destination و CRUD | چند مقصد معتبر؛ شناسه یکتا و حذف دارای ارجاع ممنوع |
| P1-04 | P0 | RoundRobin، LeastRequests و Random و PowerOfTwoChoices | توزیع و انتخاب مقصد سالم طبق سیاست |
| P1-05 | P1 | Weighted Round Robin | نسبت وزنی در بار پایدار با تلورانس ۵ واحد درصد |
| P1-06 | P0 | Active و Passive Health Check و hysteresis | ۳ خطای فعال و ۲ موفقیت؛ همه ناسالم 503 بدون fallback |
| P1-07 | P0 | TLS و محدودیت Header/Body و Timeout | گواهی معتبر؛ خطای TLS رد؛ محدودیت‌ها و timeout تفکیک شوند |
| P1-08 | P0 | WebSocket، SignalR و Streaming | ارتقای پروتکل و فایل بزرگ بدون buffering کامل |
| P1-09 | P1 | Session Affinity | کوکی امن و سیاست مقصد حذف‌شده؛ کلید مشترک در HA |
| P1-10 | P0 | Header Transform و URL Rewrite و Forwarded Headers | جعل هدر ورودی مؤثر نباشد؛ مسیر بازنویسی دقیق |
| P1-11 | P0 | SQL Server و EF Core و Migration | مهاجرت تکرارپذیر و عدم مراجعه SQL در مسیر درخواست |
| P1-12 | P0 | Snapshot نسخه‌دار و اعتبارسنجی/اعمال اتمیک | تنظیم نامعتبر رد؛ ترافیک با نسخه قبلی ادامه یابد |
| P1-13 | P0 | Local LKG و Rollback | قطع Control Plane و restart با Snapshot معتبر؛ نسخه خراب رد |
| P1-14 | P0 | فعال/غیرفعال دستی Destination | مقصد غیرفعال هیچ درخواست جدید نگیرد |
| P1-15 | P0 | Admin API، RBAC و ثبت Audit | Viewer حق تغییر ندارد، 403؛ Audit تغییر و actor ثبت شود |
| P1-16 | P0 | داشبورد و پنل CRUD فارسی/انگلیسی | RTL/LTR، مدیریت Route/Cluster و نمایش وضعیت نسخه |
| P1-17 | P0 | Metrics، Correlation ID، PRTG و OTel | RPS و 5xx و latency و health ثبت؛ اطلاعات حساس حذف |
| P1-18 | P0 | نصاب Windows Service و Runbook | نصب/ارتقا/حذف امن؛ حساب کم‌اختیار، بازیابی تنظیم |
| P1-19 | P1 | Export/Import تنظیمات و Drain ابتدایی | Import بدون secrets؛ درخواست جدید به مقصد draining نرود |
| P1-20 | P0 | پایلوت، تست فشار، امنیت و Soak | تست‌های P0 موفق، ۲۴ ساعت soak، تصمیم Go/No-Go |

### فاز 2: دسترس‌پذیری بالا
| شناسه | اولویت | سامانه باید | معیار پذیرش |
| --- | --- | --- | --- |
| P2-01 | P0 | HA ورودی VIP/L4، Active-Active و ثبت Node | قطع یک Node با ورودی افزونه؛ ظرفیت N-1 تایید |
| P2-02 | P0 | Heartbeat، نسخه و ACK همگام‌سازی | Node نسخه قدیمی را گزارش دهد؛ انتشار سازگار و idempotent |
| P2-03 | P1 | Active-Passive و CLI | سوییچ با runbook و عملیات CLI مجاز |
| P2-04 | P0 | Graceful Shutdown و Drain و Rolling Upgrade | اتصال جدید متوقف؛ اتصال موجود تا deadline؛ rollback |
| P2-05 | P0 | Circuit Breaker و پایدارسازی health | مقصد ناپایدار با cooldown خارج و بازگردد |
| P2-06 | P1 | Retry ایمن و Outlier Detection | POST بدون idempotency بازپخش نشود؛ budget محدود |
| P2-07 | P1 | IP Hash، Consistent Hash و Weighted Least Requests | ثبات هش و وزن آزمون شود؛ حذف مقصد به درستی |
| P2-08 | P0 | گواهی Node، Backup/Restore و Chaos | بازیابی نسخه و گواهی؛ قطع SQL/Node/Control Plane |

### فاز 3: درگاه API و یکپارچه‌سازی
| شناسه | اولویت | سامانه باید | معیار پذیرش |
| --- | --- | --- | --- |
| P3-01 | P0 | JWT، API Key و IP allow/deny | issuer/audience/expiry و revoke تست؛ secret لاگ نشود |
| P3-02 | P1 | OAuth/OIDC و مدیریت دسترسی سازمانی | ورود و نقش با IdP مورد تأیید |
| P3-03 | P0 | Rate Limit بر اساس Route/IP/Tenant/User و Concurrency | سهمیه مجزا؛ 429 و Retry-After؛ هویت tenant معتبر |
| P3-04 | P1 | Queue محدود، Redis distributed limits و quota | سقف صف و سیاست قطع Redis برای هر policy |
| P3-05 | P0 | CORS، Security Headers و tracing توزیع‌شده | preflight و trace propagation بدون افشای secrets |
| P3-06 | P1 | Discovery و Agent و ثبت خودکار سرویس | ثبت با هویت معتبر؛ مقصد خارج allowlist رد |
| P3-07 | P0 | Events و Outbox و RASA alerts | خرابی broker روی proxy اثر نگذارد؛ dedup و cooldown |
| P3-08 | P1 | اتصال MIRA با تأیید کارشناس | فقط عملیات allowlist شده؛ Audit و تأیید و نتیجه |
| P3-09 | P0 | سیاست‌های tenant و پنل Gateway | فیلترهای tenant و RBAC سمت سرور اعمال شود |
| P3-10 | P1 | Least Latency و آزمون ظرفیت | EWMA و warmup و جلوگیری از نوسان |

### فاز 4: سازمانی و انتشار
| شناسه | اولویت | سامانه باید | معیار پذیرش |
| --- | --- | --- | --- |
| P4-01 | P0 | Blue-Green و Canary و Traffic Splitting | وزن صفر/۱۰۰ و rollout با rollback خودکار/دستی |
| P4-02 | P2 | Traffic Mirroring غیرحساس | فقط مسیر و داده مجاز؛ پاسخ shadow به کاربر نرسد |
| P4-03 | P0 | مسیریابی Tenant و API Version و Environment | عدم نشت tenant؛ جدا بودن Test و Production |
| P4-04 | P1 | Multi-Site و Linux/Docker | تست site failover و مسیر نصب کانتینر |
| P4-05 | P0 | Analytics، داشبورد و گزارش SLA/ظرفیت | P95/P99 و 5xx و availability با بازه و denominator مشخص |
| P4-06 | P1 | Response Cache و policy | cache key امن؛ پاسخ خصوصی و Authorization پیش‌فرض cache نشوند |
| P4-07 | P1 | WAF خارجی و چرخه TLS | integration TLS معتبر و trusted forwarding |
| P4-08 | P0 | CI/CD و Configuration as Code و Approval/Maintenance | plan/validate/apply، تأیید تغییر Production و rollback |
| P4-09 | P1 | گزارش مصرف tenant و export | فقط داده مجاز tenant و تجمیع معتبر |

### فاز 5: مسیریابی هوشمند
| شناسه | اولویت | سامانه باید | معیار پذیرش |
| --- | --- | --- | --- |
| P5-01 | P0 | Adaptive، Latency و Weight اتوماتیک | bounds، cooldown، shadow mode و manual override |
| P5-02 | P0 | Resource-based Routing | metric stale لحاظ نشود؛ fallback به policy ثابت |
| P5-03 | P1 | Anomaly Detection و پیش‌بینی ظرفیت | ارزیابی replay با false-positive و threshold قابل تنظیم |
| P5-04 | P1 | پیشنهاد ظرفیت/وزن و گزارش تحلیل | پیشنهاد دلیل و زمان و confidence قابل توضیح |
| P5-05 | P2 | AI RCA، دستیار و MCP مدیریتی | read-only پیش‌فرض؛ داده حساس redact؛ هیچ LLM در hot path |
| P5-06 | P2 | عملیات اصلاحی کنترل‌شده | تأیید انسانی، kill switch، Audit و rollback |
## قوانین دقیق و Validation
- Route: شناسه ۱ تا ۶۴ کاراکتر ASCII شامل حروف، ارقام، نقطه، خط تیره و underscore؛ در هر environment یکتا. حداقل Host یا Path لازم است. Path باید با / آغاز شود و template معتبر ASP.NET باشد. host normalize و wildcard فقط به‌صورت مصوب؛ route هم‌پوشان بدون Order قطعی رد شود. ارجاع cluster در همان environment الزامی.
- Cluster: شناسه و policy معتبر، حداقل یک destination در نسخه منتشرشده؛ غیرفعال بودن همه به‌معنای 503. الگوریتم‌های داخلی YARP و custom جدا. وزن integer بین 1 و 100؛ صفر برای traffic split یا drain در فازهای بعد، نه مقصد active معمولی.
- Destination: URI مطلق HTTP/HTTPS، بدون userinfo، fragment یا query؛ پورت 1..65535؛ private network allowlist، کنترل DNS rebinding/redirect و منع loopback، link-local و metadata مگر استثنای تأییدشده برای تست. شناسه مقصد در cluster یکتا. TLS validation غیرقابل خاموشی در Production.
- سلامت: interval پیش‌فرض 10s (۱..۳۰۰)، timeout=2s (مثبت و کمتر از interval)، failures=3 و recoveries=2 (۱..۱۰)، grace=30s؛ health path ثابت داخلی بدون query. وضعیت Unknown قبل از probe موفق مقصد قابل انتخاب نیست؛ شکست متوالی active یا passive طبق policy. همه unavailable: 503؛ انتخاب مجدد ناسالم ممنوع. jitter و cooldown قابل تنظیم.
- Timeout: اتصال، ActivityTimeout و deadline کل درخواست مستقل؛ WebSocket و streaming به policy جدا نیاز دارند. اگر client disconnect شود cancellation تا upstream منتقل شود. پس از ارسال پاسخ، خطا ممکن است به قطع stream منجر شود و نه status تازه.
- Draft/Publish: draft دارای rowversion؛ تغییر با If-Match، stale=412؛ validate هیچ تنظیم فعالی را تغییر نمی‌دهد. publish نسخه صعودی و immutable می‌سازد. Node snapshot با checksum و احراز هویت دریافت می‌کند. ابتدا validate سپس persist اتمیک و apply؛ ACK فقط بعد از apply واقعی. rollback نسخه جدید از محتوای نسخه قبلی می‌سازد.
- Authentication: Admin تغییر و انتشار، Viewer فقط خواندن؛ Node فقط snapshot و heartbeat/ACK خودش. Identity مستقل از data traffic. عملیات write با audit اجباری؛ body محدود، حذف secrets و دسترسی حداقلی.
- HTTP: حفظ verb/query/body و status upstream؛ مسیریابی نامنطبق 404، مقصد صفر 503، خطای اتصال قبل از response بسته به نوع 502، deadline 504، محدودیت نرخ 429. خطاهای Backend به کاربر منتقل و به تفکیک اندازه‌گیری شوند. Forwarded headers فقط از peer قابل اعتماد؛ remove spoofed headers در edge.
## الزامات غیرعملکردی (NFR)
| شناسه | معیار | شواهد |
| --- | --- | --- |
| NFR-01 | عدم وابستگی SQL/Redis/RabbitMQ در hot path | تست قطع dependency در بار |
| NFR-02 | P95 overhead ≤ 5ms، P99 ≤ 10ms در پروفایل PoC | مقایسه مستقیم/Proxy و تکرار آزمون |
| NFR-03 | 10k RPS، 20k concurrent connections؛ اهداف مستقل | load/connection test با TLS و اندازه payload |
| NFR-04 | reload عادی ≤5s و rollback ≤10s پس از دریافت | زمان apply و ACK |
| NFR-05 | HA هدف 99.99%؛ ظرفیت N-1 | Chaos و SLI ماهانه |
| NFR-06 | عدم secret در لاگ؛ TLS، RBAC، SSRF prevention | security suite |
| NFR-07 | 24h soak و حافظه بدون روند رشد کنترل‌نشده | telemetry و memory profile |
| NFR-08 | پنل FA/EN، WCAG پایه، RTL/LTR | UI و keyboard test |
## استاندارد Backend
/health/live زنده بودن process؛ /health/ready آمادگی و وابستگی critical؛ /health/startup پایان initialization؛ /health/details داخلی دارای auth؛ /metrics داخلی. readiness ناسالم 503 و سالم 200. وابستگی غیرحیاتی مثل RASA نباید همه LMSها را از مدار خارج کند. session محلی حذف یا store مشترک؛ کلید Data Protection مشترک امن، jobs توزیع‌شده بدون اجرای تکراری، نسخه API و migration سازگار.
## منابع رسمی
Microsoft Learn: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/yarp/load-balancing?view=aspnetcore-10.0
Microsoft Learn: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/yarp/dests-health-checks?view=aspnetcore-10.0
Microsoft Learn: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/yarp/timeouts?view=aspnetcore-10.0