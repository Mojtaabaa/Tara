# کتابچه بهره‌برداری (Operations Runbook) — TARA Link

> نسخه: L0 / 2026-12-27 — وضعیت: طراحی‌شده (برای L1+ به‌روزرسانی می‌شود)

## ۱. سرویس‌ها و مسئولیت‌ها

| سرویس | نقش | وابستگی حیاتی | وابستگی غیرحیاتی |
| --- | --- | --- | --- |
| `TARA.Management.API` | مدیریت لینک/دامنه/سیاست، Publish/Rollback، Analytics Ingestion/Consumer | SQL Server | RabbitMQ (L2، Fallback/Drop)، Redis (فقط سیاست‌ها/Quota در صورت استفاده) |
| `TARA.Proxy` | Resolver Redirect، Gateway/YARP موجود | LKG معتبر (Snapshot/Gateway/Links در صورت فعال بودن) | Redis (L2 برای حساس‌ها → Fail-Closed)، RabbitMQ (L2 برای رویداد کلیک) |
| `TARA.Console` (IIS) | پنل مدیریت Vue | Management API | — |

## ۲. Health Endpoints

| Endpoint | محتوا | دسترسی |
| --- | --- | --- |
| `/health/live` | زنده بودن Process | عمومی/داخلی طبق موجود |
| `/health/ready` | آمادگی: Management → DB؛ Proxy → LKG معتبر + Drain نبودن + (در L1) `links.json` معتبر وقتی ResolverEnabled | عمومی/داخلی طبق موجود |
| `/health/details` | جزئیات داخلی: نسخه Snapshot/Links، وضعیت Drain، عمق صف Analytics، وضعیت Redis/RabbitMQ (بدون Secret) | داخلی + احراز هویت (Viewer/Admin) |

قواعد:
- Readiness نامعتبر = `503` و حذف Node از چرخه ترافیک (Fail-Closed).
- جزئیات Health عمومی نباید Stack Trace/Connection String/Secret داشته باشد.

## ۳. متریک‌ها و پایش (PRTG/OTel/Prometheus)

- متریک‌های کلیدی (نام‌ها با استاندارد فعلی TARA هم‌راستا می‌شوند؛ Meter `TARA.Link`):
  - `tara_link_requests_total` — کل درخواست‌های Resolver
  - `tara_link_redirects_total` — Redirect موفق
  - `tara_link_errors_total` — خطاها بر اساس `result` محدود
  - `tara_link_resolution_duration` — Histogram (P50/P95/P99)
  - `tara_link_cache_hits_total` / `tara_link_cache_misses_total`
  - `tara_link_expired_requests_total`
  - `tara_link_rate_limited_total`
  - `tara_link_security_blocked_total`
  - `tara_link_analytics_queue_depth`
  - `tara_link_analytics_events_dropped_total`
  - `tara_link_destination_health` (L3)
  - `tara_link_webhook_failures_total` (L4)
- Labelها فقط محدود (`result`, `redirect_type`, `domain` با تعداد کم)؛ هرگز Slug/URL/Visitor/Tenant پرتعداد.
- PRTG: سنسور HTTP روی `/health/ready` هر سرویس، سنسور `/metrics` داخلی، هشدار روی نرخ 5xx/429/503، صف Analytics، Drop رویداد، Cache Hit Ratio، وضعیت Snapshot/LKG و صف Webhook (L4).
- Correlation: هدر `X-Correlation-Id` و Trace ID در Log/Problem Details.

## ۴. رویه‌های عملیاتی

### ۴.۱ انتشار تغییرات Link
1. تغییر در Draft/Management API (دامنه/لینک/سیاست).
2. اجرای Validate/Plan (در صورت وجود) و Publish؛ در Production رعایت Approval و Maintenance Window موجود.
3. بررسی موفقیت Publish و نوشته‌شدن `links.json` (Version/Sha) و وضعیت Nodeها.
4. بررسی متریک‌ها/Health و تست یک لینک نمونه.
5. در صورت خطا: Rollback طبق بخش ۵.

### ۴.۲ افزودن دامنه جدید
1. ثبت دامنه و دریافت Challenge.
2. ایجاد TXT/تأیید Admin؛ صدور/نصب گواهی و Binding در IIS/VIP (تیم عملیات).
3. تأیید VerificationStatus و تست GET/HEAD؛ بررسی عدم تعارض با مسیرهای YARP.
4. Publish و بررسی Snapshot در Nodeها.

### ۴.۳ لینک مخرب / Abuse
1. دریافت گزارش یا تشخیص Abuse؛ بررسی Audit/مقصد.
2. Quarantine یا Disable لینک (Permission امنیتی).
3. Publish/انتشار فوری؛ حداکثر زمان اعمال طبق SLO (Cache/Snapshot max age) و مستندسازی.
4. ثبت Abuse/Evidence در Audit و اطلاع‌رسانی طبق رویه امنیت.

### ۴.۴ صف Analytics (L2)
1. بررسی `analytics_queue_depth` و `events_dropped_total`.
2. در صورت رشد صف: بررسی سلامت RabbitMQ، Consumer، SQL و ظرفیت؛ افزایش موقت ظرفیت Worker با تأیید.
3. در صورت Drop: بررسی Volume، Capacity Buffer و سیاست Retention؛ Alert به تیم.
4. در بازیابی: بررسی Dedup و صحت Rollup؛ اجرای Rebuild در صورت نیاز (Job مستند).

### ۴.۵ لینک‌های حساس و Redis (L2)
- در قطع Redis: لینک‌های Single/Limited/Password طبق Fail-Closed پاسخ 503 می‌دهند؛ لینک‌های عادی ادامه دارند.
- پس از بازیابی: بررسی Reconciliation (`LinkUsageCounters` در برابر Redis) و Alert در اختلاف؛ بررسی لاگ خطا بدون Secret.

### ۴.۶ Webhook (L4)
- بررسی Subscriptionهای Disabled، Deliveryهای Pending/Failed/DLQ و نرخ خطا؛ Retry دستی از UI/API؛ بررسی SSRF/Timeout؛ چرخش Secret در صورت افشا.

## ۵. Backup، Restore و Disaster Recovery

- Backup SQL منظم و رمزگذاری‌شده شامل Schema `links`؛ تست Restore دوره‌ای.
- LKG قابل بازسازی از نسخه‌های منتشرشده است؛ در نبود LKG معتبر Proxy readiness نمی‌دهد.
- در قطع Control Plane: Redirect عادی ادامه دارد؛ تغییرات و Publish متوقف می‌شود؛ پس از بازگشت، Nodeها Snapshot جدید را Poll می‌کنند.
- در قطع SQL: Management API خطا/503 می‌دهد؛ Redirect با LKG ادامه دارد؛ Analytics Ingestion ممکن است Drop کند (متریک).
- Rolling Upgrade: ابتدا Management API (سازگار با Nodeهای قدیم)، سپس Nodeها با Drain؛ در صورت تغییر Schema Snapshot، سازگاری نسخه بررسی شود.

## ۶. حساب‌ها و دسترسی‌ها

- حساب سرویس کم‌اختیار برای هر Windows Service؛ ACL پوشه Config و LKG فقط برای حساب سرویس و Admin.
- دسترسی Migration جدا از Runtime؛ دسترسی به Secret Store/Redis/RabbitMQ حداقلی.
- Audit تغییرات دسترسی و عملیات مدیریتی.

## ۷. سناریوهای هشدار پیشنهادی

| هشدار | شرط پیشنهادی | اقدام |
| --- | --- | --- |
| Resolver 5xx | نرخ 5xx > آستانه در ۵ دقیقه | بررسی LKG/Readiness/Event Sink |
| Redirect Latency | P95/P99 فراتر از هدف | بررسی CPU/Memory/Lookup/Cache |
| Rate Limit Spike | 429 بالا | بررسی Bot/Abuse یا تنظیم Limit |
| Snapshot Invalid | Checksum/Parse خطا در Log | بررسی فایل LKG/نسخه Publish/Rollback |
| Analytics Queue | Depth بالا یا Drop > 0 | بخش ۴.۴ |
| Redis Unavailable | خطای اتصال/آمار Fail-Closed | بخش ۴.۵ |
| Webhook Failures | DLQ/Pending بالا | بخش ۴.۶ |
| Certificate Expiry | نزدیک به انقضا | هماهنگی با تیم TLS/عملیات |
| Quota Exceeded | رویداد/شمارنده بالا | اطلاع به Tenant/بررسی ظرفیت |

## L1.1 Operations Runbook Addendum (2026-12-27)

### New / changed operational behavior

- **Config precedence:** environment variables override sandbox JSON (`appsettings*.json` then environment re-applied). Validate overrides in staging with `Tara__Link__Enabled` / `Tara__Link__ResolverEnabled` / `ConnectionStrings__TARA_DB`.
- **LKG directory:** ensure `TARA_SANDBOX_ROOT/TARA.Proxy.Host/lkg` exists and is writable by Management API / Node Agent and readable by Proxy; watcher is created automatically even if the directory must be created at startup.
- **Snapshot publishing:** atomic retry writes; check Management logs for `DirectoryNotFoundException`/sharing errors if ACLs block replacement. On failure retain previous LKG and investigate; do not manually place unsigned `links.json`.
- **Node propagation:** Node Agent pulls snapshot when ETag changes (ETag includes version). Check `/health/details` on each proxy for `snapshotVersion`, `snapshotValid`, `analyticsQueueDepth`, `analyticsEventsDropped`. Node sync failures/retries are logged by Node Agent (`TARA node agent cycle failed; retrying`); 409 before first publish is expected in empty lab.
- **Invalid snapshot behavior:** Proxy log warning `Link snapshot rejected (<reason>); keeping previous valid version <N>.` Resolver keeps last valid state and `/health/ready` remains healthy; if startup has no valid LKG and resolver is enabled, readiness fails closed (503 on link requests / health unhealthy) until valid snapshot arrives. Restore from Management publish or last known-good backup; never disable certificate/checksum validation.
- **Config/feature rollback:** set `Tara:Link:Enabled=false` and `Tara:Link:ResolverEnabled=false` and restart; Management Link endpoints return 404 and Proxy resolver is disabled (health healthy). Keep DB schema; restore backup only for disaster recovery.

### Publish / rollback / failure runbook (L1.1)

1. Before change: verify `/health/live`, `/health/ready` on Management API and all proxies; verify active version `GET /api/v1/environments/{env}/publish/active` matches proxy `snapshotVersion`.
2. Publish via Management API/Console (`POST .../publish/snapshot` or `POST .../publish/rollback/{version}`); confirm response version/sha and outbox/audit entries.
3. Poll each proxy `/health/details` until `snapshotVersion` equals published version and `snapshotValid=true`; smoke `GET`/`HEAD` link with expected 302/410/404 and `Cache-Control: no-store`.
4. If propagation fails: check Node Agent logs for login/network failures, check `ops.ProxyNodes` LastSeen/ReportedState; check LKG ACL; confirm snapshot endpoint returned 200/304; do not manually edit links.json unless applying verified backup.
5. If invalid snapshot detected: review warning/checksum reason, publish a valid version or restore last known-good LKG backup; verify `snapshotValid=true` and redirects.
6. During control-plane outage: proxies serve last valid LKG; do not restart proxies unnecessarily. When Management returns, verify `/health/ready`, node reconnect and publish catch-up.
7. Rollback to previous version via rollback endpoint; verify both active version and proxies; keep prior version history for audit.

### Validation / evidence commands

- E2E: `scripts/Run-TaraLinkL1E2E.ps1 -SkipBuild` -> `artifacts/TARA-Link-E2E/` (screenshots/logs/e2e-results.json).
- HA lab: `scripts/Run-TaraLinkL1HaLab.ps1 -SkipBuild` -> `artifacts/TARA-Link-HA/ha-summary.json`.
- Local load: `scripts/Run-TaraLinkL1LoadTest.ps1 -SkipBuild -Concurrency 100 -DurationSeconds 20 -WarmupSeconds 2` -> `artifacts/TARA-Link-Load/`.
- 24 h soak (Pending): `scripts/Run-TaraLinkL1Soak.ps1 -SkipBuild -Hours 24 -SampleSeconds 60` -> `artifacts/TARA-Link-Soak/soak-observations-*.jsonl` + summary. Use `-Minutes` only for harness validation and label it as such.
- DNS/TLS (Pending in this env): `scripts/Validate-TaraLinkDnsTls.ps1 -Domain <short-domain> -ExpectedToken <token> -TlsHost <short-domain> -TlsPort 443 -HttpPath /health/ready -ExpectedHttpStatus 200 -OutputJson artifacts/dns-tls.json`; then verify domain in TARA and confirm `DnsStatus=Ok`/`VerificationStatus=Verified` and certificate metadata.

### Monitoring / alert suggestions (L1.1)

- Alert on Management API or Proxy `/health/ready` failing for > 1 min; snapshot `version` lag across nodes > 2 poll intervals; `snapshotValid=false`; link resolver 5xx/503 rate; redirect latency P95 regression; `tara_link_analytics_events_dropped_total` increase; `tara_link_rate_limited_total` spikes; repeated snapshot rejection warnings; Node Agent login failures (401/403); LKG write errors (`IOException`, `UnauthorizedAccessException`).
- Track rate limiter as per-node only; alert on 429 spikes but do not assume cluster-wide limit enforcement. Behind VIP/IIS, validate client IP behavior in staging before relying on per-IP abuse controls.

### Backup / restore notes

- Back up SQL `TARA_DB` (including `links` schema tables) and each proxy LKG directory (`links.json`, `snapshot.json`, `active.json`, gateway snapshot).
- Restore order: SQL backup -> start Management API -> start/verify proxies -> publish or wait for Node sync -> verify `snapshotVersion` and redirect smoke tests.
- Migration `20261227124409_P10_LinkManagement` is additive; rollback application keeps schema and uses feature flags, or restores pre-change backup for disaster recovery.

### Pending operational evidence

- Real DNS/TLS validation (`DNS_TLS_VALIDATION_REPORT.md`), 24 h soak (`SOAK_TEST_REPORT.md`), high-scale load (`PERFORMANCE_TEST_REPORT.md`), trusted-proxy/rate-limit approval, and security sign-off remain Pending. See `MVP_RELEASE_CHECKLIST.md`.

## L1.2 Operations Runbook Update (2026-12-27)

### Snapshot/LKG troubleshooting (updated after checksum fix)

- Proxy log should show `Loaded YARP config from LKG version {N}.` after a valid publish/restart. `LKG snapshot checksum mismatch for version {N}` indicates tampered/corrupt snapshot or mismatched manifest; resolver/YARP keeps previous valid state or fails closed if none (Production/Staging readiness unhealthy). Do not disable checksum validation; republish from Management API or restore valid LKG backup. Note L1.2 fixed a writer/loader checksum mismatch so current writes validate correctly; legacy malformed LKG will be rejected as invalid and replaced on next publish.
- LKG directory now holds versioned immutable `snapshot.v{N}.json` files plus `active.json` manifest. Back up/restore the manifest plus referenced snapshot (`links.json`, `gateway.json` too); ensure service-account ACL allows create/replace only for Node Agent/Management and read for Proxy. Watchers create missing `lkg` directory automatically; if creation fails check ACL/permissions logs.
- Expected watcher logs may repeat on file events; avoid writing invalid/temporary unrelated files into LKG dir.

### Trusted proxy / client IP operations

- Follow `TRUSTED_PROXY_GUIDE.md`; default strips client forwarded headers. After changing `Tara:ForwardedHeaders` restart Proxy and verify in staging that real client IP resolves (rate limiter/analytics) from the actual IIS/VIP/Cloudflare hop.
- Invalid/wildcard allowlist produces `TARA forwarded headers:` warning and fails closed; check logs if client IP is unexpectedly the proxy IP. Ensure direct-to-origin access is blocked.
- Rate limiter is per-node in-memory (limit × nodes, resets on restart); document/layer coarse limits at IIS/VIP/CDN. Global strict quota is NOT implemented (L2 decision/approval needed).

### Analytics queue/drop operations

- `GET /health/details` on Proxy exposes `analyticsQueueDepth`/`analyticsEventsDropped` (keep internal). Dispatcher now drains backlog immediately and sleeps `FlushIntervalMs` only when idle. Alert on sustained queue depth growth or dropped events; verify ingestion URL/key and Management API ingestion logs/202 responses. Bounded DropWrite remains expected overload protection; Do not claim zero loss under sustained overload.

### Fixed-rate load & soak commands (staging)

```powershell
# Fixed arrival rate (open loop) with metrics; repeat for 100/500/1000/2000/5000 as environment allows
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1RateTest.ps1 -SkipBuild -TargetRps 1000 -WarmupSeconds 10 -SteadySeconds 30 -CooldownSeconds 5 -Scenario link -Analytics
# YARP baseline vs Link-enabled comparison
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1RateTest.ps1 -SkipBuild -TargetRps 500 -WarmupSeconds 10 -SteadySeconds 30 -CooldownSeconds 5 -Scenario yarp-baseline
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1RateTest.ps1 -SkipBuild -TargetRps 500 -WarmupSeconds 10 -SteadySeconds 30 -CooldownSeconds 5 -Scenario yarp-with-link
# Publish during load / two-node / mixed
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1RateTest.ps1 -SkipBuild -TargetRps 500 -WarmupSeconds 10 -SteadySeconds 30 -CooldownSeconds 5 -Scenario link -ProxyCount 2
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1RateTest.ps1 -SkipBuild -TargetRps 500 -WarmupSeconds 10 -SteadySeconds 30 -CooldownSeconds 5 -Scenario mixed -PublishDuringLoad
# 24 h soak (run in stable staging via background/Scheduled Task)
powershell -NoProfile -File .\scripts\Run-TaraLinkL1Soak.ps1 -SkipBuild -Hours 24 -SampleSeconds 60
```

Local results are smoke/baseline only; 2000 RPS local showed severe queueing and 5000 RPS failed locally — escalate to staging with separate load generator before Production sign-off.

### Health endpoint exposure

- Proxy `/health/details` and `/metrics` are currently anonymous; Management `/health/details` and `/metrics` require Viewer auth. Restrict Proxy endpoints to management network/firewall/IIS ACL and never expose health detail publicly to satisfy validation. `/health/live`/`/health/ready` are safe liveness/readiness probes but keep control-plane health behind management routing where possible.

### Staging operations checklist

- Follow `STAGING_DEPLOYMENT_PLAN.md`; provide owner inputs (servers/domain/DNS/TLS/SQL/accounts/secrets window) before execution. Validate backup/restore, migration, rollback, trusted proxy chain, DNS/TLS, fixed-rate load, and 24 h soak with evidence. No Production changes from staging runbook without separate approval.

## L2 Operations Addendum (2026-12-28)

- **Kill switches:** disable feature flags per capability; normal Link redirect uses in-memory snapshot/LKG and is
  independent of analytics, Redis, RabbitMQ, queue jobs and rollups.
- **Password/usage:** internal node key must match between Proxy (`Tara:Link:Security:NodeKey`) and Management
  (`Tara:Link:Resolver:ApiKey`); rotating `GrantSigningKey` invalidates all outstanding password grants (users re-enter
  password). Password verification rate limit is local by default; Redis distributed limiter fail-closed when enabled.
  If DB/Management unavailable, protected/usage links fail closed 503; normal links continue.
- **Usage consumption:** SQL `Links.UsedCount` + `UsageConsumptions`; retries use same signed confirmation token key and
  are idempotent. Never decrement/re-enable a consumed link without explicit audited reset. Disconnect after commit does
  not permit reuse; check `UsageConsumptions`/outbox `tara.link.usage.consumed` for investigation.
- **Analytics pipeline:** monitor `GET /api/v1/environments/{env}/link-analytics/pipeline/status` (enqueued, queueDropped,
  published, consumed, deadLettered, fallbackLocal, eventLoss, deadLetterRows). Dead letters stored in
  `links.AnalyticsDeadLetters`; broker DLQ `Tara:Link:Analytics:RabbitMq:DeadLetterQueue`. RabbitMQ outage should fallback
  local if enabled; otherwise events dead-letter/drop without affecting redirects. Do not enable broker with invalid credentials.
- **Rollups/retention:** hosted services recompute recent 72h buckets and run hourly retention; manual admin endpoints
  `/link-analytics/rollups/backfill`, `/rollups/reconcile`, `/retention/run` exist. Retention rolls up expiring raw hours
  before deleting raw; aggregate retention independent (default raw 90d, aggregate 24 months). Backups should run before
  large purge/backfill; monitor DB growth.
- **Bulk jobs:** worker processes Pending/Running jobs; operators can cancel, download result/error report; results expire
  after 7 days and payload/content cleared. Jobs are scoped by environment/tenant.
- **Moderation:** blocklist Domain/UrlPrefix checked on create/update; quarantine removes link from next published
  snapshot (republish needed to take effect for resolver), release returns link to publishable state; abuse reports audited.
- **Cache:** optional analytics response cache; invalidation on link/security mutations, analytics ingest/rollup/retention,
  and admin endpoint `/link-analytics/cache/invalidate`; Redis cache failure logs metric and falls back to source.

## L3 Operations Addendum (2026-12-28)

- **Kill switches / rollback:** disable `Tara:Link:Routing:Enabled` (Management and Proxy) or capability flags `ExperimentsEnabled`/`Health:Enabled`; republish snapshot or use existing rollback endpoint to restore prior routing snapshot. Legacy single-destination links remain resolvable if Proxy routing flag is off. Additive L3 tables stay inert when flags are off.
- **Routing changes require publish:** destination priority/weight/status, routing policy, rules, experiments and health state are compiled into `links.json`; changes take effect in Proxy on next publish (or L2 rollback). Use `POST /api/v1/environments/{env}/link-routing/validate` before publishing. Invalid routing config blocks publish and preserves LKG.
- **Simulator:** use `POST /link-routing/simulate` or `/links/simulator` UI for pre-publish verification (zero writes). Compare matched/unmatched inputs and destination eligibility; simulator uses current draft DB config, while traces/events show published snapshot version in `PolicyVersion`.
- **Health probes / SSRF:** if probes fail with `ssrf_private_network_blocked`/`ssrf_metadata_blocked`/`dns_failure`, confirm destination host resolution and whether private network is intentionally approved via policy `AllowPrivateNetwork` + exact `AllowedPrivateHosts`. Never broaden allowlists to CIDR/wildcard (rejected). Inspect `DestinationHealthHistory`, `GET /link-routing/health/overview`, outbox events `tara.link.destination.health.*`, and `tara_link_destination_health` gauge. Manual override records source `ManualOverride` and suppresses worker probes (`LastCheckManual=true`); clear by overriding/updating or resetting state per procedure.
- **Failover / no destination:** check snapshot includes destination state and policy health settings; check trace reason `no_destination`/`fallback` and destination exclusion reasons via simulator. Proxy returns 503 with branded page when all eligible destinations absent (by design). Fallback destinations are only used when primaries unavailable.
- **Experiments:** only one Running per link; start requires ≥2 enabled variants; conversions accepted only for Running/Paused/Stopped/Completed (blocked Draft/RolledBack), idempotency key replay returns duplicate; analytics displays `Not Available` when no valid conversions exist. Winner selection requires pause/stop and is audited; rollback clears winner and returns traffic to policy on next publish. Deleting only Draft experiments allowed.
- **Traces/history:** `GET /link-routing/traces?linkId&fromUtc&toUtc&limit` reads ingested ClickEvents with routing metadata (IDs/reason/version/ms/outcome/correlation only; no query/header/secret). Traces require analytics ingestion to be healthy (asynchronous); if traces lag, check existing analytics pipeline/queue status first. `GET /link-routing/history` shows audited config changes; never search for secrets in logs/events.
- **Per-node state caveat:** RoundRobin/WeightedRandom/WeightedRoundRobin counters are per-node memory and reset on restart; StableVisitor/ConsistentHash/Percentage/experiments are deterministic across nodes. Monitor distribution if using per-node algorithms behind multi-node proxy; choose stable algorithms for node-independent assignment.
- **Pending operational validation:** external probe reachability, multi-node health/snapshot propagation timing, alert delivery drill, staging load/soak and backup/restore remain Pending in `LINK-OPS-001..011` and `PHASE_L3_REPORT.md`.

## L4 Addendum (2026-12-28) - L4 Operations Runbook

- **Feature rollback**: disable `Tara:Link:Enterprise:Enabled` (or individual sub-flags) in Management API config; restart Management API to stop workers/endpoints. Existing links/snapshots/redirects remain; additive L4 schema may remain. Re-enable only after review.
- **Webhook key management**: configure `Tara:Link:Webhooks:SecretEncryptionKey` from secret store (>=24 chars). If missing/wrong, creating/rotating/delivering webhook secrets fails clearly (no default key). Rotating this key requires re-encrypting existing `LinkWebhookSubscriptions.SecretProtected` values; no automated key-rotation tool exists in L4 (Pending ops procedure; test in staging first).
- **Webhook deliveries**: monitor `GET /link-webhooks/stats` / dashboard failed/pending counts. Dead-lettered deliveries: inspect detail (HTTP status/error), verify receiver, use audited manual replay (`POST /deliveries/{id}/retry`) or fix subscription (pause/resume/rotate) — replay creates new delivery with same event id; receivers must dedupe. Worker processes batches every `WebhookIntervalSeconds`; stuck pending rows may indicate worker not running, wrong DB/flag, or SSRF/DNS failure.
- **API consumers**: suspect key -> rotate or revoke immediately from UI/API; rotation invalidates old key instantly. Verify environment/tenant scope and IP allowlist; review hourly usage/quota. Keys expire per `expiresUtc`.
- **Notifications/RASA**: status `Simulated`/`rasa-testdouble` means no real external delivery occurred (test double mode). Real RASA mode must be enabled/configured and validated (Pending). Dead-lettered notifications after bounded retries show lastError; check rules/dedup windows.
- **Scheduled reports**: inspect last status/error/runs; DownloadOnly requires manual download by export-permitted user; Rasa channel depends on notification path. Large report/failed run diagnostics in report `LastError`/run error.
- **Lifecycle automation**: runs per environment; check `POST /link-enterprise/automation/run` result counts and `/inactive-links`. No auto-purge; archive/quarantine are config-gated (default off). Campaigns are not auto-transitioned by clock.
- **Quotas/policies**: `GET /link-enterprise-policies/usage`/`/link-enterprise/usage` show utilization; quota errors include code + Retry-After. Multi-node quota/rate correctness is NOT guaranteed (process-local gate) — avoid claiming it until distributed implementation.
- **Escalation/Pending ops**: `LINK-OPS-001..011` (staging topology/secrets/DB/Redis/RabbitMQ/multi-node/load-soak/DR/final security) remain Pending. See `L4_RELEASE_CHECKLIST.md` and `L4_SECURITY_REVIEW.md`.

## RC Addendum (2026-12-28)

- **Distributed workers/leases**: monitor expired/stale claims/worker leases; SQL row claims on outbox/webhooks/notifications/reports/jobs; `WorkerLeases` for automation/probes/rollup/retention. Lease expiry recovers crashed process; stale worker results are rejected by concurrency token. Multi-host Staging/load still Pending.
- **Hard quota locks**: hard quotas use SQL `sp_getapplock` transaction; lock timeout returns 409 `coordination_lock_timeout`; monitor lock waits/deadlocks; do not run multi-process production relying on InMemory fallback (tests only).
- **Webhook key ring**: rotate `SecretEncryptionKey` by setting new key + `SecretEncryptionKeyId` and moving old key into `SecretEncryptionPreviousKeys` on all nodes; existing secrets decrypt via key id/legacy fallback; use explicit `Reencrypt` maintenance procedure (Pending operational drill). Missing/short key errors explicitly; never default.
- **RASA**: real adapter blocks private/metadata by default (SSRF policy/pinned IP); uses `Tara:Integrations:Rasa:AllowPrivateNetwork` + exact `AllowedPrivateHosts` only if approved; default test double `Simulated`. Real RASA Pending.
- **Performance/ops**: local profile saturation at 2000 RPS documented; dedicated Staging HTTPS profiles/24h soak Pending. See `FINAL_PERFORMANCE_ASSESSMENT.md`, `KNOWN_LIMITATIONS.md`, `DISASTER_RECOVERY_PLAN.md`, `ROLLBACK_PLAN.md`.