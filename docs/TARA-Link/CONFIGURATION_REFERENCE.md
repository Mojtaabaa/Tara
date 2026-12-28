# Configuration Reference - TARA Link RC

> Production-safe reference. Templates in RC package use placeholders only; real secrets must come from organizational secret store/env overrides. All Link feature flags default off; changing flags/worker/config requires Management API/Proxy restart unless explicitly stated.

## 1. Core TARA / Link Configuration

| Key | Description | Required | Default | Env | Sensitive | Validation | Restart |
| --- | --- | --- | --- | --- | --- | --- | --- |
| ConnectionStrings:TARA_DB | SQL Server connection string | Yes | LocalDB TARA_DB (non-production only) | Management API | Yes | SQL Server 2022 reachable, least-privilege account | Yes |
| Tara:Jwt:Issuer / Audience / NodeAudience | JWT validation metadata | Yes | TARA / TARA.Console / TARA.Node | Management/Proxy | No | non-empty | Yes |
| Tara:Jwt:SigningKey | JWT signing secret | Yes | none (dev/pilot placeholders not for prod) | Management/Proxy | Yes | >=32 chars, secret store | Yes |
| Tara:Oidc:Enabled / Authority / Audience | OIDC integration | When OIDC used | false/empty | Management API | No/Yes(auth metadata) | valid authority/audience | Yes |
| Tara:Link:Enabled | Master Link flag | Yes to use Link | false | Management API | No | bool | Yes |
| Tara:Link:PublicScheme | Short URL scheme | Yes when Link enabled | https (templates) | Management API | No | http/https per environment | Yes |
| Tara:Link:ResolverEnabled | Proxy resolver middleware | Yes for Data Plane | false | Proxy Host | No | bool | Yes |
| Tara:Link:Resolver:ApiKey | Node/ingest shared key for resolver APIs | Yes | none | Management/Proxy | Yes | secret store | Yes |
| Tara:Link:Analytics:Enabled / IngestApiKey | Analytics pipeline/key | Yes for analytics | true when enabled/secret | Management/Proxy | Key sensitive | bool/key | Yes |
| Tara:Link:RateLimit:AllowFailOpen | Fail-open approval | Approved only | false | Management/Proxy | No | false required for sensitive/security | Yes |
| Tara:Link:RateLimit:Distributed:Enabled | Redis distributed rate limiter | Feature Pending (no ADR/impl) | false | Management/Proxy | No | must remain false until implemented/approved | Yes |
| Tara:Link:Routing:Enabled / ExperimentsEnabled | L3 routing/experiments | Per approval | false | Management/Proxy | No | bool | Yes |
| Tara:Link:Health:Enabled / ProbeWorkerEnabled | L3 health/probe | Per approval | false | Management/Proxy | No | bool | Yes |
| Tara:Link:Bulk:Enabled / Jobs:WorkerEnabled | L2 bulk/jobs | Per approval | true when enabled/false sandbox | Management/Proxy | No | bool | Yes |
| Tara:Integrations:RabbitMq:* | RabbitMQ broker connection | If real broker enabled | Enabled=false, guest/guest placeholder | Management API | Password sensitive | secret store if enabled | Yes |
| Tara:Integrations:Rasa:* | Real RASA adapter config | If real RASA approved | Enabled=false, BaseUrl empty, TimeoutSeconds 5, AllowPrivateNetwork false | Management API | ApiKey sensitive | http/https URL without userinfo; SSRF policy; explicit private allowlist | Yes |

## 2. L4 Enterprise Features (all default false)

| Key | Description | Required | Default | Env | Sensitive | Validation | Restart |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Tara:Link:Enterprise:Enabled | L4 master flag | Per approval | false | Management API | No | bool | Yes |
| ...:PoliciesEnabled | Policies/quotas APIs/hooks | With master | false | Management API | No | bool | Yes |
| ...:ApplicationsEnabled | Applications/ownership | With master | false | Management API | No | bool | Yes |
| ...:ApiConsumersEnabled | API consumers + X-Tara-Api-Key middleware | With master | false | Management API | No | bool | Yes |
| ...:WebhooksEnabled | Webhook APIs/workers/fan-out | With master; secret key required | false | Management API | No | bool + valid secret key | Yes |
| ...:CampaignsEnabled / ConversionsEnabled | Campaign/UTM/conversions | With master | false | Management API | No | bool | Yes |
| ...:NotificationsEnabled | Rules/history/worker/RASA boundary | With master | false | Management API | No | bool | Yes |
| ...:ScheduledReportsEnabled | Scheduled report CRUD/worker/download | With master | false | Management API | No | bool | Yes |
| ...:DashboardEnabled | Dashboard/usage | With master | false | Management API | No | bool | Yes |
| ...:AutomationEnabled | Lifecycle automation worker/API | With master | false | Management API | No | bool | Yes |

## 3. Worker and Security Settings

| Key | Description | Required | Default | Env | Sensitive | Validation | Restart |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Tara:Link:Webhooks:SecretEncryptionKey | AES-GCM master key for webhook signing secrets | Required when webhooks create/rotate/deliver | none (no default) | Management API | Yes | >=24 chars from secret store; restart-safe with shared config | Yes |
| Tara:Link:Webhooks:SecretEncryptionKeyId | Key id embedded in v2 protected secret | Optional | v1 | Management API | No | non-empty id | Yes |
| Tara:Link:Webhooks:SecretEncryptionPreviousKeys | Previous key ring entries `id=value;...` for rotation | During key rotation | empty | Management API | Yes | valid `id=value`, values >=24 chars; share across nodes | Yes |
| Tara:Link:Webhooks:AllowPrivateNetworks | Allow explicit private webhook hosts | Default false | false | Management API | No | bool; requires per-subscription flag + exact host allowlist | Yes |
| Tara:Link:Webhooks:WorkerIntervalSeconds / WorkerBatchSize / WorkerLeaseSeconds | Webhook worker cadence/batch/claim lease | No | 2 / 20 / 120 | Management API | No | ranges (interval 1..60, batch 1..100, lease 10..900) | Yes |
| Tara:Link:Webhooks:CircuitBreakerFailures / CircuitBreakerSeconds | Circuit breaker thresholds | No | 5 / 30 | Management API | No | 1..100 / 1..3600 | Yes |
| Tara:Link:Notifications:WorkerIntervalSeconds / WorkerBatchSize / WorkerLeaseSeconds | Notification worker settings | No | 2 / 20 / 60 | Management API | No | ranges | Yes |
| Tara:Link:ScheduledReports:WorkerIntervalSeconds / WorkerBatchSize / WorkerLeaseSeconds | Scheduled report worker | No | 30 / 10 / 180 | Management API | No | ranges (lease 30..1800) | Yes |
| Tara:Link:Automation:WorkerIntervalSeconds / WorkerLeaseSeconds / ExpiringWindowHours / InactiveDays / ArchiveExpiredAfterDays / AutoQuarantineViolations | Lifecycle automation config | No | 300 / 240 / 72 / 30 / 0 / false | Management API | No | ranges; destructive actions off by default | Yes |
| Tara:Link:Conversions:AttributionWindowDays / MaxPerVisitorPerHour | Conversion attribution and anti-abuse | No | 30 / 60 | Management API | No | 1..90 / >0 | Yes |
| Tara:Integrations:Outbox:WorkerLeaseSeconds | Outbox claim lease | No | 60 | Management API | No | 10..900 | Yes |
| Tara:Integrations:Rasa:AllowPrivateNetwork / AllowedPrivateHosts | Explicit private RASA allowlist | Only if real RASA private | false / empty | Management API | No | exact hosts; shared SSRF policy; disabled default | Yes |

## 4. Configuration Delivery / Secrets

- Package templates are placeholders; do not place real secrets in committed JSON or package templates. Use organizational secret store + environment variables/`TARA_CONFIG_OVERRIDE` per existing TARA deployment convention. `TARA_SANDBOX_ROOT` selects app config directory; Production config directory must contain Production appsettings or override.
- Node/mTLS certificates/passwords, DB connection strings, RabbitMQ/RASA credentials, webhook key ring, JWT signing key are sensitive and must be ACL-restricted/rotated per operational procedure.
- Production L4 flags remain false until owner approval; RASA/RabbitMQ real enabled flags remain false until integration validation.
