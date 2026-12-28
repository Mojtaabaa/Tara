# راهنمای استقرار (Deployment Guide) — TARA Link

> نسخه: L0 / 2026-12-27 — وضعیت: طراحی‌شده؛ هیچ قابلیت Link در باینری فعلی وجود ندارد.  
> الگوهای موجود: `deployment/WindowsService/*`، `deployment/Package/*`، `sandbox/README.md`، `docs/Development/P1-18-installer.md`

## ۱. پیش‌نیازهای زیرساخت

- Windows Server 2022 با .NET 10 Runtime/ASP.NET Core 10 مطابق نصب فعلی TARA.
- SQL Server 2022 و دیتابیس `TARA_DB`؛ حساب Migration جدا از حساب Runtime با حداقل دسترسی.
- دو سرویس موجود TARA: `TARA.Management.API` و `TARA.Proxy` (Windows Service) + Console روی IIS.
- IIS/VIP با TLS معتبر برای دامنه‌های کوتاه و کنسول؛ دامنه‌های کوتاه به `TARA.Proxy` هدایت شوند.
- DNS: رکورد A/CNAME دامنه‌های کوتاه به لایه ورودی؛ امکان ایجاد رکورد TXT `_tara-link.{host}` برای تأیید مالکیت.
- Redis/RabbitMQ فقط برای L2+ و در صورت تأیید D-01/D-06؛ با TLS/ACL و Persistence مناسب برای Redis شمارنده‌ها.
- فضای دیسک کافی برای LKG و فایل‌های موقت Import/Export (با Retention و ACL).

## ۲. تنظیمات پیشنهادی

> هیچ مقدار Secret واقعی در Repository/Sandbox Production قرار نگیرد؛ نمونه‌ها Placeholder هستند.

### Management API (`sandbox/TARA.Management.API/appsettings.*.json` یا Config امن)

```json
{
  "Tara": {
    "Link": {
      "Enabled": false,
      "Defaults": {
        "SlugLength": 8,
        "SlugMinLength": 8,
        "SlugMaxLength": 16,
        "ExpiredStatusCode": 410,
        "DefaultRedirectStatus": 302,
        "ReservedSlugs": ["api", "admin", "health", "metrics", "ops", "__tara"]
      },
      "Analytics": {
        "Enabled": true,
        "QueueCapacity": 10000,
        "RawRetentionDays": 30
      },
      "Security": {
        "RequireProductionApproval": true
      }
    },
    "Publish": {
      "RequireProductionApproval": true
    }
  }
}
```

### Proxy (`sandbox/TARA.Proxy.Host/appsettings.*.json`)

```json
{
  "Tara": {
    "Link": {
      "ResolverEnabled": false,
      "Defaults": { "ReservedSlugs": ["api", "admin", "health", "metrics", "ops", "__tara"] },
      "Analytics": {
        "Enabled": true,
        "QueueCapacity": 10000,
        "BatchSize": 200,
        "FlushIntervalMs": 1000,
        "DropPolicy": "DropWrite"
      },
      "RateLimit": {
        "Enabled": true,
        "RequestsPerMinute": 600,
        "UseRedis": false
      }
    }
  }
}
```

توضیح: Flagها در Production پیش‌فرض `false` می‌مانند تا پس از پذیرش L1 و تأیید عملیات فعال شوند. برای L2، کلیدهای Redis (`Tara:Link:Usage:RedisConnectionString` و Rate Limit) با ارجاع امن/متغیر محیطی تنظیم می‌شوند و نباید در فایل قابل خواندن عمومی باشند.

## ۳. مراحل استقرار (Design — پس از پیاده‌سازی L1)

1. **Backup:** Backup کامل `TARA_DB` و پوشه LKG هر Node (طبق Runbook فعلی).
2. **Deploy Binaries:** نصب/ارتقای `TARA.Management.API` و `TARA.Proxy` با اسکریپت‌های موجود؛ حفظ پوشه `sandbox/` و Config.
3. **Migration:** اجرای Migration با حساب Deployment (Additive؛ Schema `links` و جداول). در صورت خطا توقف و Rollback برنامه (بازگرداندن باینری/Config؛ داده‌ها دست‌نخورده یا Restore Backup).
4. **Config:** افزودن بخش `Tara:Link` با `Enabled=false` و `ResolverEnabled=false`؛ راه‌اندازی مجدد سرویس‌ها.
5. **Smoke پایه:** `/health/live`, `/health/ready` سرویس‌ها سالم؛ Regression Smoke TARA؛ Console منوی Link را هنوز نشان نمی‌دهد (Flag خاموش).
6. **فعال‌سازی Staging/Pilot:** تنظیم `Enabled=true` و `ResolverEnabled=true` در محیط پایلوت؛ ثبت دامنه، تأیید TXT/Admin، صدور/نصب گواهی توسط عملیات، Binding دامنه در IIS/VIP، ایجاد یک لینک آزمایشی و تست Redirect.
7. **Publish:** پس از تغییر تنظیمات Link، از مسیر Validate/Plan/Publish موجود استفاده شود؛ فایل‌های `snapshot.json`, `gateway.json`, `links.json` در LKG نوشته می‌شوند.
8. **Production Gate:** پس از AC-L1، Security Sign-off و مشاهده متریک‌ها/Health، Flag در Production با تأیید مالک فعال می‌شود.

## ۴. دامنه‌ها و TLS (Runbook عملیاتی)

- برای هر دامنه کوتاه (مثلاً `go.example.ir`):
  1. ثبت دامنه در TARA Link (Environment/Tenant) و دریافت Challenge TXT.
  2. ایجاد رکورد TXT `_tara-link.go.example.ir` یا تأیید Admin برای دامنه داخلی.
  3. تأیید در TARA (VerificationStatus=Verified).
  4. صدور/نصب گواهی TLS معتبر در IIS/Windows Certificate Store توسط تیم عملیات.
  5. ثبت Thumbprint/Expiry در متادیتای دامنه (اختیاری برای نمایش).
  6. ایجاد Binding در IIS/VIP برای دامنه با TLS و هدایت به `TARA.Proxy` (پورت داخلی موجود).
  7. تست `GET`/`HEAD` لینک و بررسی پاسخ‌های 404 برند؛ اطمینان از عدم تداخل با Routeهای YARP موجود.
- **هیچ‌گاه** اعتبارسنجی گواهی در کد غیرفعال نمی‌شود؛ گواهی نامعتبر باید رد شود.
- دامنه‌های Pending/Disabled سرویس Redirect نمی‌دهند؛ حذف دامنه دارای لینک ممنوع است.

## ۵. Rollback

| سناریو | اقدام | نکته |
| --- | --- | --- |
| خطای رفتاری L1 | خاموش‌کردن `Tara:Link:Enabled` و `ResolverEnabled` در Config و Restart سرویس‌ها | Schema و داده‌ها حفظ می‌شوند؛ منو/API/Resolver خاموش |
| خطای تنظیمات منتشرشده | استفاده از `POST /publish/rollback/{version}` یا فعال‌سازی نسخه قبلی | فایل‌های Snapshot/Gateway/Links هم‌نسخه بازنویسی می‌شوند |
| خطای Migration | توقف سرویس، بازگرداندن باینری/Config به نسخه قبل؛ در صورت نیاز Restore Backup | Migration L1 فقط Additive است؛ حذف Schema فقط در 환경 آزمون |
| خطای Proxy/Node | رویه Rolling Upgrade/Backup موجود؛ LKG نسخه قبلی حفظ می‌شود | Readiness در نبود LKG معتبر Fail-Closed |
| خطای لینک مخرب | غیرفعال‌سازی/Quarantine لینک + Publish/انتشار | زمان اعمال تا SLO مستند؛ Cache حساس‌ها غیرفعال |

## ۶. سازگاری و پیش‌نیازهای آینده

- L2: Redis/RabbitMQ Config، Persistence، ACL، مانیتورینگ؛ تأیید بسته‌ها و Migrationهای جداول جدید.
- L3: Probe Worker/Health config، مجوز مقصد خارجی.
- L4: Secret Store برای Webhook/API Key، TLS برای RabbitMQ/Redis، Backup/Restore آزمون‌شده.

## ۷. چک‌لیست پیش از Production

- [ ] Backup و تست Restore انجام شده.
- [ ] Flag پیش‌فرض خاموش و تست‌شده.
- [ ] Migration با حساب Deployment و بدون خطا اجرا شده.
- [ ] دامنه‌ها تأیید و Binding/TLS برقرار است.
- [ ] Health live/ready سالم؛ `/metrics` بدون Label حساس.
- [ ] تست‌های Regression TARA سبز.
- [ ] Security Review و Acceptance فاز تأیید شده.
- [ ] Rollback تمرین/مستند شده.

## به‌روزرسانی L1 — کلیدهای واقعی پیاده‌سازی‌شده

| کلید | محل | مقدار پیش‌فرض Production | توضیح |
| --- | --- | --- | --- |
| `Tara:Link:Enabled` | Management API / Console | `false` | Feature Flag API و UI؛ در Sandbox Development `true` |
| `Tara:Link:PublicScheme` | Management API | `https` | Scheme ساخت Short URL |
| `Tara:Link:ResolverEnabled` | Proxy Host | `false` | فعال‌سازی Link Resolver؛ در Sandbox Development پیش‌فرض `false` تا links.json منتشر شود |
| `Tara:Link:ProxyAppFolderName` | Management API/Proxy | `TARA.Proxy.Host` | مسیر LKG |
| `Tara:Link:LinksFilePath` | Proxy Host (اختیاری تست/Override) | خالی | مسیر صریح `links.json` |
| `Tara:Link:Analytics:Enabled` | هر دو | `true` | فعال بودن رویداد/Ingestion |
| `Tara:Link:Analytics:QueueCapacity` | Proxy | `10000` | ظرفیت Buffer محدود |
| `Tara:Link:Analytics:BatchSize` | Proxy | `200` | اندازه Batch Dispatcher |
| `Tara:Link:Analytics:FlushIntervalMs` | Proxy | `1000` | فاصله Flush |
| `Tara:Link:Analytics:IngestionUrl` | Proxy | خالی | آدرس کامل `.../api/v1/link-analytics/ingest` |
| `Tara:Link:Analytics:IngestApiKey` | Proxy/Management | خالی | Secret مشترک Ingestion (باید از Config امن/متغیر محیطی تأمین شود؛ در نبود مقدار Management 503 می‌دهد) |
| `Tara:Link:RateLimit:Enabled` | Proxy | `true` | Rate Limit Redirect درون‌حافظه‌ای |
| `Tara:Link:RateLimit:DefaultRequestsPerMinute` | Proxy | `600` | حد پیش‌فرض؛ دامنه می‌تواند Override کند |
| `Tara:Link:ApiRateLimit:Enabled` | Management | `true` | Rate Limit APIهای Link |
| `Tara:Link:ApiRateLimit:RequestsPerMinute` | Management | `600` | حد درخواست API هر کاربر |
| `Tara:Link:Dns:ResolverAddress` | Management | خالی (اولین DNS سیستم) | DNS Server برای TXT Verification (UDP/53) |
| `Tara:Link:Security:PurgeMinAgeDays` | Management | `0` | حداقل فاصله از Soft Delete برای Purge |

### احراز هویت Ingestion

- Endpoint: `POST /api/v1/link-analytics/ingest`
- Header: `X-Tara-Link-Ingest-Key`
- در صورت نبود `IngestApiKey` در Management API پاسخ `503` و در صورت کلید نامعتبر `401` است؛ کلید در Log ثبت نمی‌شود.

### Verification DNS TXT

- رکورد: `_tara-link.{host}`
- مقدار: Token نمایش‌داده‌شده در Domain DTO/UI باید دقیقاً به‌عنوان مقدار TXT وجود داشته باشد؛ Clearance/Rollback امن مجاز نیست.

## L1.1 Deployment & Operations Hardening Addendum (2026-12-27)

### Configuration precedence and overrides

- Sandbox JSON (`appsettings.json`, `appsettings.<Environment>.json`, optional `TARA_CONFIG_OVERRIDE`) is loaded first by `AddTaraSandboxConfiguration`; **environment variables are re-applied after JSON** so the standard precedence applies:
  `appsettings.json < appsettings.<Environment>.json < environment variables` (the explicit `TARA_CONFIG_OVERRIDE` file is loaded between environment JSON and the environment-variable re-application).
- Example overrides: `Tara__Link__Enabled=true`, `Tara__Link__ResolverEnabled=true`, `ConnectionStrings__TARA_DB=...`, `TARA_SANDBOX_ROOT=<parent of TARA.Proxy.Host>`.
- Production defaults remain **off**: `Tara:Link:Enabled=false`, `Tara:Link:ResolverEnabled=false`. Do not enable in Production without release approval.
- E2E/HA/load lab scripts create isolated temp sandbox roots and override only inside those temporary copies; repository sandbox config is not modified by the scripts.

### LKG / snapshot file handling

- Management API publish writes `snapshot.json`, `active.json`, `links.json` under `TARA_SANDBOX_ROOT/TARA.Proxy.Host/lkg`; the directory and appsettings must exist for the proxy app folder (deployment installer should provision `lkg` with service-account write ACL for Management and read ACL for Proxy).
- `AtomicFile` stages unique `.tmp` files, flushes to disk, atomically replaces with retry on sharing/indexer locks; readers use `FileShare.ReadWrite | Delete`. Management publish and Node Agent snapshot apply use the same helper.
- Proxy `LinkResolverPolicyProvider` creates the LKG directory if missing before starting `FileSystemWatcher`; invalid/tampered `links.json` is rejected with a warning and the previous valid in-memory snapshot is retained. `/health/ready` requires a valid link snapshot when `ResolverEnabled=true`.

### Node Agent sync / propagation

- Node snapshot ETag now includes version: `"<version>-<sha256>"`. Every publish/rollback produces a new version (even link-only changes where reverse-proxy SHA is unchanged) and triggers agent pull. Production defaults: snapshot poll 15 s, heartbeat 30 s.
- Node Agent commits its cached ETag only after LKG files are written and ack succeeds; failed apply retries on next poll.
- HA lab confirmed propagation bounded by poll interval and LKG watcher; control-plane outage keeps proxies serving LKG; node restart with control plane down boots from LKG and serves last valid links.
- Rollback: `POST /api/v1/environments/{environmentId}/publish/rollback/{version}` writes previous `links.json`/`snapshot.json`/gateway LKG and nodes pull it on next poll.

### Dependency versions (Production runtime)

- `System.Security.Cryptography.Pkcs` 9.0.21 (direct in `TARA.Persistence`).
- OpenTelemetry 1.15.x (`Extensions.Hosting` 1.15.3, `Exporter.OpenTelemetryProtocol` 1.15.3, `Instrumentation.AspNetCore` 1.15.2, `Http`/`Runtime` 1.15.1, `Prometheus.AspNetCore` 1.15.3-beta.1).
- Runtime vulnerability scan clean; test-only `Microsoft.AspNetCore.WebUtilities 2.3.0` advisory documented. See `DEPENDENCY_SECURITY_ASSESSMENT.md`.

### Validation commands for staging / production window

```powershell
# Real browser E2E (local isolated processes)
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1E2E.ps1 -SkipBuild

# Multi-process HA lab (SQL LocalDB + 2 proxies + real DLLs)
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1HaLab.ps1 -SkipBuild

# Local bounded load (loopback; not production sizing)
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1LoadTest.ps1 -SkipBuild -Concurrency 100 -DurationSeconds 20 -WarmupSeconds 2

# 24-hour soak harness (default Hours=24; use approved staging endpoints/settings in real run)
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1Soak.ps1 -SkipBuild -Hours 24 -SampleSeconds 60

# Production DNS/TXT/TLS validation (requires approved domain/token and TLS endpoint)
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Validate-TaraLinkDnsTls.ps1 -Domain go.example.ir -ExpectedToken "<token>" -TlsHost go.example.ir -TlsPort 443 -HttpPath /health/ready -ExpectedHttpStatus 200 -OutputJson .\artifacts\dns-tls-go-example-ir.json
```

### Rate limiting limitation (must be documented for Production)

- L1 resolver rate limiter is **in-memory per Proxy process**, fixed-window, keyed by domain + `Connection.RemoteIpAddress`; it resets on restart and cluster limit scales with active nodes. It is **not distributed**.
- Forwarded headers are stripped from all clients before `UseForwardedHeaders`; no trusted proxies/networks are configured, so behind IIS/VIP the direct peer IP is used. Per-client safe-limit behavior/analytics visitor keys behind a reverse proxy require an approved trusted-proxy allowlist design (Pending approval). Do not describe this limiter as global/distributed; Redis remains L2 and requires approval.

### Pending production gates (do not bypass in deployment)

- Real DNS/TXT/TLS validation evidence (`DNS_TLS_VALIDATION_REPORT.md`).
- 24 h soak evidence (`SOAK_TEST_REPORT.md`).
- 500/1000 RPS and production-like load evidence (`PERFORMANCE_TEST_REPORT.md`).
- Security sign-off on residual risks (`SECURITY_REVALIDATION_REPORT.md`).
- Explicit release/Production approval; L1.1 changes are uncommitted in the working tree.

## L1.2 Deployment & Operations Update (2026-12-27)

### Forwarded headers / trusted proxies (new shared configuration)

- Configure `Tara:ForwardedHeaders` in Proxy Host per `TRUSTED_PROXY_GUIDE.md`:
  - Default (no config / `Enabled=false`): no proxy trusted; client forwarded headers stripped; safe regression default.
  - `Enabled=true` requires valid `KnownProxies` (IPs) and/or `KnownNetworks` (CIDR, `/0` rejected); `ForwardLimit` 1..32; `AcceptXForwardedFor/Proto/Host` default true. Invalid or empty allowlist fails closed with warning. Policy loaded at startup -> restart Proxy after change.
  - IIS/VIP/Cloudflare/multi-hop examples, firewall restrictions, and client IP usage for Link rate limiter/analytics are in `TRUSTED_PROXY_GUIDE.md`.
- Do not expose Proxy Host internal ports directly; do not expose `/health/details` or `/metrics` publicly (block at IIS/VIP/firewall; Proxy endpoints are currently anonymous).

### LKG / Snapshot changes (security fix)

- LKG checksum validation fixed: manifest `Sha256` is validated against canonical parsed `ReverseProxy` JSON (previously raw pretty-printed bytes were hashed, causing `LKG snapshot checksum mismatch` and Development fallback — Production LKG would have failed).
- New publishes write immutable `TARA.Proxy.Host\lkg\snapshot.v{version}.json` and atomically swap `active.json` manifest pointing to it; legacy `snapshot.json` manifest files are still accepted if canonical checksum matches. Manifest file name must be exact legacy or version-matching snapshot name (path traversal rejected).
- Proxy YARP and Gateway providers create the `lkg` directory if missing before starting watchers and read with shared-delete reads; invalid files are rejected with warning while previous valid state remains.
- Backups should include `active.json`, the referenced `snapshot.v*.json`/`snapshot.json`, `links.json`, and `gateway.json`; old versioned snapshot files are not auto-deleted in L1.2 (small disk growth; manual retention cleanup can be added after approval).

### Analytics dispatcher behavior

- `LinkEventDispatchService` now drains queued events immediately when backlog exists and applies `FlushIntervalMs` only as an idle delay. Before fix, throughput was capped (~200 events per batch cycle) and 500 RPS analytics load built a multi-thousand queue; after fix local 500/1000 RPS settled to queue 0 with 0 drops. Keep `QueueCapacity`/metrics monitoring; sustained overload still drops by bounded DropWrite policy by design.

### OpenAPI contract

- `docs/API/management-openapi.v1.json` regenerated with typed request/response schemas, status codes, ProblemDetails/ValidationProblemDetails errors, ETag response headers, Idempotency-Key and If-Match parameters for all 30 L1 Link operations across 21 paths. `ManagementOpenApiDocumentTests` enforces contract coverage and snapshot equality; re-run `scripts/Export-ManagementOpenApi.ps1` after controller contract changes.

### Dependencies

- Test project uses `FrameworkReference Microsoft.AspNetCore.App` instead of obsolete `Microsoft.AspNetCore.Http 2.3.0`; `Microsoft.AspNetCore.WebUtilities 2.3.0` advisory (CVE-2026-118750) removed; all-project vulnerability scan clean. Runtime dependency changes only the earlier authorized Pkcs 9.0.21/OpenTelemetry 1.15.x set.

### Staging deployment and validation commands

- Staging full deployment topology, prerequisites, firewall, DNS, IIS/TLS, accounts, config placeholders, migration, backup/rollback and required owner inputs are in `STAGING_DEPLOYMENT_PLAN.md`. Execution is **Pending** staging server/domain/TLS/SQL details; no Production setting was changed.
- Constant arrival rate load tooling (fixed RPS open-loop with warmup/steady/cooldown):
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1RateTest.ps1 -SkipBuild -TargetRps 1000 -WarmupSeconds 10 -SteadySeconds 30 -CooldownSeconds 5 -Scenario link -ProxyCount 2 -Analytics
  ```
  Scenarios: `link`, `yarp-baseline`, `yarp-with-link`, `mixed`; flags `-Analytics`, `-PublishDuringLoad`, `-ProxyCount 1|2`. Results in `artifacts/TARA-Link-Load/rate-*.json`. Local results are in `PERFORMANCE_TEST_REPORT.md`; official staging/HTTPS/multi-host profiles Pending.
- Soak: `Run-TaraLinkL1Soak.ps1 -SkipBuild -Hours 24 -SampleSeconds 60` (enhanced metrics; 24 h execution Pending staging).
- DNS/TLS: `Validate-TaraLinkDnsTls.ps1` with staging domain/expected TXT token/TLS host; real validation Pending staging info.

### Rollback / release status

- Runtime feature flags remain off by default in Production (`Tara:Link:Enabled=false`, `Tara:Link:ResolverEnabled=false`); rollback remains flag-off + restart or publish rollback endpoint; L1 schema migration additive. Production approval remains Not Approved pending staging gates. See `MVP_RELEASE_CHECKLIST.md`, `PHASE_L1_2_REPORT.md`.

## L2 Deployment Addendum (2026-12-28)

See `PHASE_L2_REPORT.md` sections 17–18 and `L2_PACKAGE_REVIEW.md`. Summary:

- **Migrations (additive; backup first):** `20261227201046_L2_LinkAdvancedFeatures`, then
  `20261227202823_L2_LinkModeration`. Validate on SQL Server 2022 staging (`LINK-OPS-002`).
- **Packages/lock files:** `QRCoder 1.10.0`, `ClosedXML 0.105.1`, `StackExchange.Redis` references, `ZXing.Net` test-only;
  restore with lock files enabled.
- **Secrets (secret store only, never repo/log):** Management `Tara:Link:Resolver:ApiKey`; Proxy
  `Tara:Link:Security:NodeKey` matching Management; `Tara:Link:Security:GrantSigningKey` shared by all Proxy nodes;
  `Tara:Link:Analytics:IngestApiKey`; optional Redis connection strings with TLS/auth and RabbitMQ credentials/TLS.
- **Feature flags (default off):** `Tara:Link:Qr:Enabled`, `Password:Enabled`, `Usage:Enabled`, `AccessPolicy:Enabled`,
  `BotDetection:Enabled`, `GeoIp:Enabled`, `Bulk:Enabled`, `Analytics:RabbitMq:Enabled`, `Cache:Enabled`,
  `RateLimit:Distributed:Enabled`; retention/rollup safety defaults true; enable per environment with approval.
- **Management Trusted Proxy:** `Tara:Management:ForwardedHeaders` disabled by default; only configure explicit
  `KnownProxies`/`KnownNetworks` + `ForwardLimit` in staging/production; invalid/empty config fails closed.
- **GeoIP:** `Tara:Link:GeoIp:Enabled=true` + approved offline CSV `DatabasePath` (`cidr,CC` per line); country policies
  fail closed 503 when source unavailable. No external IP lookup.
- **RabbitMQ/Redis:** existing TARA integration RabbitMQ config reused (`Tara:Integrations:RabbitMq:*`); Link exchange/
  queue/routing keys configured under `Tara:Link:Analytics:RabbitMq`. Redis optionally configured for distributed
  limiter (`Tara:Link:RateLimit:RedisConnectionString` / Management `RedisConnectionString`) and cache
  (`Tara:Link:Cache:Provider=Redis`, connection string). Normal links never require SQL/Redis/RabbitMQ.
- **Verification gates:** apply migrations, health probes, publish snapshot (L2 fields included), test protected/usage
  links through real Proxy + Management, run broker/Redis/GeoIP labs, load/soak, backup/restore and rollback drill.

## L3 Deployment Addendum (2026-12-28)

See `PHASE_L3_REPORT.md` and ADR-LINK-14. Summary:

- **Migration (additive, backup first):** `20261228041907_L3_SmartRouting`. Apply to SQL Server 2022 staging first (`LINK-OPS-002`); verify schema/indexes and rollback plan before Production. Do not run Down migration in Production.
- **Feature flags (default off):**
  - Management: `Tara:Link:Routing:Enabled=false`, `Tara:Link:Routing:ExperimentsEnabled=false`, `Tara:Link:Health:Enabled=false`; optional `Tara:Link:Routing:AllowedHeaders`, `TrustedNetworks`, `MaxRuleDepth`, `MaxRuleConditions`, `Tara:Link:Health:ProbeWorkerEnabled`, `MaxConcurrentProbes`, `WorkerIntervalSeconds`.
  - Proxy: `Tara:Link:Routing:Enabled=false` (must be enabled for routed links to use routing policy; otherwise legacy link resolution applies); optional `Tara:Link:Routing:TrustedNetworks`.
  - Development sandbox only sets these true for local E2E; Production appsettings must keep flags off until release approval.
- **Health probe worker:** runs in Management API only when Link + Routing + Health flags enabled and `ProbeWorkerEnabled=true`. Outbound HTTPS/HTTP from Management to destination origins is required; firewall/proxy allowlist must be approved per environment. SSRF protections block private/loopback/metadata by default; any private destination health checks require explicit `AllowPrivateNetwork` + exact `AllowedPrivateHosts` on the policy (policy approval required).
- **Headers/trusted networks:** header-based rules only read names from configured allowlist (or default `x-tara-segment`, `x-tara-cohort`, `accept-language`); do not allow sensitive headers. `TrustedNetworks` uses CIDR list for `trusted_network`/header trust context only.
- **Rollback:** turn L3 flags off (Management UI/routes return 404; Proxy ignores routing fields if `Tara:Link:Routing:Enabled=false`), republish or rollback snapshot version via existing publish/rollback endpoints; additive schema remains. Verify `/link-capabilities` shows flags disabled and legacy links continue redirecting.
- **Publish requirement:** destination/rule/policy/experiment/health state changes become effective in Data Plane only after snapshot publish; LKG/checksum/approval semantics unchanged. Validate with `POST /link-routing/validate` before publish.
- **Operational gates pending:** real SQL 2022 migration, external probe network validation, multi-node snapshot/health timing, HTTPS load/24h soak, alert delivery drill, security sign-off (`LINK-OPS-001..011`). Local InMemory/E2E results are development evidence only.

## L4 Addendum (2026-12-28) - Deployment Configuration

- **Migration**: apply additive EF migration `20261228062624_L4_Enterprise` before enabling flags (backup/restore verification with real SQL Server 2022 remains Pending staging work). Keep schema on rollback; disable flags instead of dropping tables.
- **Feature flags (default off / absent = off)**: `Tara:Link:Enterprise:Enabled` + `PoliciesEnabled`, `ApplicationsEnabled`, `ApiConsumersEnabled`, `WebhooksEnabled`, `CampaignsEnabled`, `ConversionsEnabled`, `NotificationsEnabled`, `ScheduledReportsEnabled`, `DashboardEnabled`, `AutomationEnabled`. Enable only after owner approval and staging validation.
- **Required secret/config for webhooks**: `Tara:Link:Webhooks:SecretEncryptionKey` (>=24 chars, from secret store; no default). `Tara:Link:Webhooks:AllowPrivateNetworks=false` by default; if true requires exact per-subscription host allowlist. Worker settings: `Webhooks:WorkerIntervalSeconds` (default 2), `Webhooks:WorkerBatchSize` (20), circuit breaker/retry config; `Notifications:WorkerIntervalSeconds` (2); `ScheduledReports:WorkerIntervalSeconds` (30); `Automation:WorkerIntervalSeconds` (300) and automation thresholds `Automation:ArchiveExpiredAfterDays` (0), `Automation:AutoQuarantineViolations` (false), `ExpiringWindowHours` (72), `InactiveDays` (30); conversions `Tara:Link:Conversions:AttributionWindowDays` (30), `MaxPerVisitorPerHour` (60).
- **RASA**: `Tara:Integrations:Rasa:Enabled=false` default; when false the test double runs and records `Simulated`. Real mode requires owner-provided BaseUrl/credentials (contract validation Pending).
- **Workers**: L4 hosted services register in Management API only; single-instance assumption documented. Outbox dispatcher (existing) fans out webhook/notification rows. No changes required to Proxy/Gateway hosts beyond ensuring normal snapshot/config. Production sandbox files were not enabled by L4 (dev sandbox/E2E only).
- **Local E2E**: `scripts/Run-TaraLinkL1E2E.ps1` creates isolated temp config enabling L4 dev flags and private-network loopback delivery for the test harness only; artifacts ignored.

## RC Addendum (2026-12-28)

- Apply additive migration `20261228112531_RC_DistributedCoordination` via package `scripts/tara-link-migrations-idempotent.sql`; pre-check duplicate non-replay webhook deliveries before unique filtered index migration. Backup required; no Production execution in RC.
- New/updated worker config: `Tara:Link:Webhooks:WorkerLeaseSeconds` (120), `Tara:Link:Notifications:WorkerLeaseSeconds` (60), `Tara:Link:ScheduledReports:WorkerLeaseSeconds` (180), `Tara:Link:Automation:WorkerLeaseSeconds` (240), `Tara:Integrations:Outbox:WorkerLeaseSeconds` (60), key ring `SecretEncryptionKeyId`/`SecretEncryptionPreviousKeys`, RASA `AllowPrivateNetwork`/`AllowedPrivateHosts`.
- RC deployment package under ignored `artifacts/TARA-Link-RC/tara-link-rc-1.0.0-rc.1/` includes published binaries, console dist, idempotent migration SQL, sanitized config templates (placeholders only), feature/config references, local SDK packages, version manifest, SHA256SUMS, release docs, OpenAPI snapshot. Not installed/deployed; no secrets in package. See `PRODUCTION_DEPLOYMENT_PLAN.md` (draft, not executed).