# قرارداد API و رویدادها

> TARA | نسخه 0.1 | پیشنهادی برای تصویب | 2026-12-21

## قواعد مشترک
Base URL: https://tara-admin.example.internal/api/v1 (نمونه، نه آدرس عملیاتی). JSON UTF-8 و ISO-8601 UTC. Bearer یا cookie امن با CSRF طبق تصمیم IdP؛ Node با mTLS/service identity منطبق nodeId. role Viewer خواندن، Admin نوشتن، Node فقط endpoints خودش. مدیریت از اینترنت عمومی جدا. OpenAPI ماشینی در Contracts/openapi.yaml برای MVP و هماهنگی P2 ارائه شده است؛ تغییرات سازگار additive و نسخه جدید برای breaking changes.
## Endpointها
| روش و مسیر | نقش | نتیجه |
| --- | --- | --- |
| GET /environments | Viewer | 200 فهرست |
| GET /environments/{envId}/draft | Viewer | 200 snapshot draft و ETag |
| PUT /environments/{envId}/draft | Admin | 200 draft و ETag جدید، If-Match لازم |
| POST /environments/{envId}/validate | Admin | 200 valid/errors، بدون apply |
| POST /environments/{envId}/publish | Admin | 202 version، If-Match لازم؛ Idempotency-Key |
| GET /environments/{envId}/versions | Viewer | 200 فهرست نسخه‌ها |
| GET /environments/{envId}/versions/{version} | Viewer | 200 snapshot بدون secrets |
| POST /environments/{envId}/rollback | Admin | 202 نسخه جدید؛ If-Match + Idempotency-Key |
| GET /environments/{envId}/nodes | Viewer | 200 وضعیت node و applied version |
| GET /nodes/{nodeId}/snapshot | Node | 200 یا 304 با ETag؛ version و hash |
| POST /nodes/{nodeId}/heartbeat | Node | 204 وضعیت و timestamp |
| PUT /nodes/{nodeId}/ack/{version} | Node | 204 idempotent؛ Applied/Failed |
| GET /environments/{envId}/health | Viewer | 200 runtime health تجمیعی و stale flag |
| GET /health/live و /health/ready | Monitor | 200/503 بدون جزئیات حساس |
CRUD در MVP از طریق draft snapshot واحد انجام می‌شود تا atomic consistency برقرار باشد. UI عملیات CRUD را روی draft انجام می‌دهد؛ توسعه endpointهای granular later مشروط به همان versioning.
## مثال درخواست و پاسخ
PUT draft:
```json
{"schemaVersion":1,"routes":[{"id":"lms-api","hosts":["lms.example.test"],"path":"/api/{**catch-all}","order":0,"clusterId":"lms","enabled":true}],"clusters":[{"id":"lms","policy":"RoundRobin","health":{"path":"/health/ready","intervalSec":10,"timeoutSec":2,"failureCount":3,"recoveryCount":2},"destinations":[{"id":"lms-1","address":"https://lms01.internal/","weight":1,"enabled":true}]}]}
```
پاسخ 202 publish: version=12، status=Pending؛ apply asynchronous، Node ACK مستقلاً بررسی شود. ETag opaque و header If-Match اجباری؛ 428 در نبود header، 412 در mismatch. Idempotency-Key به scope actor/environment/action و hash payload مقید شود؛ reuse با payload متفاوت 409. GET آخرین snapshot با If-None-Match و 304.
## خطاها و اعتبارسنجی
Problem Details با type/title/status/detail/instance/traceId و errors برای فیلدها. 400 syntax/validation، 401 unauthenticated، 403 permission، 404 ناشناخته یا scope خارج، 409 conflict، 412 stale، 428 missing precondition، 429 throttle، 503 service unavailable. هیچ stack trace یا secret در پاسخ. Pagination پیشنهادی pageSize 1..100 برای listهای حجیم؛ در MVP نسخه‌ها/Nodeها را به limit متناسب محدود کنید.
## قرارداد سلامت
```json
{"service":"LMS-API","instanceId":"LMS-02","status":"Healthy","durationMs":18,"checks":[{"name":"SqlServer","status":"Healthy","durationMs":8},{"name":"Redis","status":"Healthy","durationMs":2}]}
```
Readiness تنها status code را برای انتخاب استفاده می‌کند؛ details و metrics خصوصی هستند. TARA health readiness وابسته اعتبار snapshot و آمادگی proxy است؛ سلامت cluster جدا.
## رویدادهای P3
Envelope: eventId UUID، type، schemaVersion، occurredUtc، source، environmentId، correlationId، subjectId و data محدود. مثال Destination.Unhealthy، Destination.Recovered، Cluster.Unavailable، Node.Offline، Latency.ThresholdExceeded، Certificate.Expiring، Configuration.Published/Rollback. RabbitMQ at-least-once؛ consumer RASA با eventId dedup؛ publisher confirm، backoff و dead-letter. MIRA operation request شامل actionId از allowlist، targetId، incidentId، approvalId و idempotency key؛ outcome مستقل. قراردادهای واقعی RASA/MIRA نیاز به تصویب مالک دارند.
