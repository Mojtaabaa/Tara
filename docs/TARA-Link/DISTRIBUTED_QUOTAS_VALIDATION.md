# Distributed Quotas and Rate Limiting Validation - TARA Link RC

> Scope: enterprise quota classification, concurrency protection and local multi-process validation. Redis/distributed global rate limit and Staging validation are Pending.

## 1. Quota Classification Matrix

| Quota / Limit | Class | Authoritative Storage | Enforcement Point | Consistency / Concurrency | Failure Behavior | Reset | Monitoring |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Max Active Links | Hard Quota (data-backed) | `links.Links` count + policy | `LinksController.CreateAsync` via `EnsureCanCreateLinkAsync` | SQL `sp_getapplock` transaction serializing count+insert+outbox/counter across processes; InMemory local fallback test only | 409 `quota_exceeded` + outbox quota event; rollback transaction | On link delete/disable (dynamic count) | `/link-enterprise-policies/usage`, dashboard |
| Max Custom Domains | Hard Quota | `links.Domains` count | `LinkDomainsController.CreateAsync` | SQL applock transaction around count+insert | 409 quota exceeded | On domain delete | usage/dashboard |
| Max Webhooks | Hard Quota | `links.WebhookSubscriptions` count | `LinkWebhookService.CreateSubscriptionAsync` | SQL applock transaction around count+insert+secret protect | 409 quota exceeded | On delete (status counted active? count all rows) | usage/dashboard/stats |
| Max API Consumers | Not enforced as hard quota (no policy field/endpoint limit in L4) | API consumers table | — | — | — | — | List/usage; backlog/future |
| Max Destinations/Link | Hard Quota per link | `links.Destinations` count | `LinkL3Controllers` destination create | Count check + max policy; link-row concurrency? see limitation | 409/400 policy | On delete | usage |
| Max Routing Rules/Link | Hard Quota per link | `links.RoutingRules` count | `LinkL3Controllers` rule create | Policy count check + link snapshot validation | 409/400 | On delete | usage |
| Max Import Rows | Hard Limit (input bound) | Policy value + request parse | `LinkBulkController` preview/import (`GetMaxBulkImportRowsErrorAsync`) | Validated against request row count; inherently per-request, bounded max 2000/file 2MB | 400 validation | Per request | audit/errors |
| Max Export Size | Hard input/stream bound | Existing export limits/policy `AnalyticsExportsPerMonth` | Analytics export service + policy quota | Monthly counter serialized via SQL applock (`ConsumeMonthlyQuotaAsync`) | 409/429 | Monthly period start UTC | usage |
| API Request Quota (per consumer) | Hard Quota (window) | `links.QuotaCounters` `api_consumer:{id}` + consumer total/usage | `LinkApiConsumerService.AuthenticateAsync` middleware | SQL applock per consumer + transaction; counter/usage upserts; InMemory local fallback | 429 `consumer_rate_limit_exceeded` + Retry-After 60 | Per UTC minute | consumer usage endpoint/UI |
| Global Management API Rate Limit (`RequestsPerMinute`) | Per-Node Rate Limit (not hard quota) | `LinkApiRateLimiter` process memory (user/name) | `LinkApiRateLimitFilter` | Per-process window; not cross-node; Redis distributed limiter not implemented | 429 `rate_limited` + Retry-After | Per UTC minute per node | logs/metrics (existing) |
| QR Generations / Month | Hard Quota (monthly) | `links.QuotaCounters` `qr_month` | `ConsumeMonthlyQuotaAsync` in `LinkL2Controllers` | SQL applock transaction per env/tenant/counter/month | 409/429 quota | Monthly UTC | usage |
| Analytics Exports / Month | Hard Quota (monthly) | `links.QuotaCounters` `analytics_export_month` | `ConsumeMonthlyQuotaAsync` | SQL applock transaction | 409/429 | Monthly UTC | usage |
| Links per minute | Hard Rate Quota (data-backed) | `links.QuotaCounters` `links_created` | `LinksController.CreateAsync` inside same quota lock transaction | Serialized with insert; counter tenant aligned to request scope | 429 + Retry-After | Per UTC minute | usage |
| Conversion visitor hourly rate | Hard Anti-abuse Quota | `links.GoalConversions` count by visitor hash | `LinkCampaignService.RecordConversionAsync` | SQL applock keyed by env/external/idempotency/visitor key; count+insert serialized | 429 `conversion_visitor_rate` | Per rolling hour | events/errors |
| Scheduled Report Quota | Not enforced as count quota (policy has no report-count field; export permission/monthly export quota applies where relevant) | — | — | — | — | — | backlog/future |
| Links / Analytics / Webhooks / Consumers per-scope usage displays | Advisory monitoring | Counts/queries | Dashboard/usage APIs | Read-only queries (tenant filtered RC fix) | — | Real-time | Dashboard/usage |

## 2. Consistency Model and Limitations

- Hard DB-backed quotas are protected for relational SQL Server by `LinkSqlCoordination.ExecuteWithAppLockAsync`: `sp_getapplock @LockMode='Exclusive', @LockOwner='Transaction'` inside a DB transaction; lock resource names include environment/tenant/counter/period/consumer/visitor key. On SQL Server this serializes across independent Management API processes sharing the DB.
- Transactions wrap read-check-mutate and rollback on failure; link create transaction includes idempotency/outbox writes; fan-out events still emitted only after commit? (outbox same DbContext/transaction where relational; in-memory test provider lacks transactions).
- For non-relational/InMemory test provider, fallback local semaphore is used; not a multi-process production substitute.
- Redis distributed rate limiting is **not** implemented: existing ADR requires explicit design/approval; Redis outage must not stop ordinary links; L2 sensitive-link Redis fail-closed behavior remains unchanged. Global `RequestsPerMinute` limiter is classified Per-Node Rate Limit. If organization requires global client/API rate limit, Redis/edge design + ADR and staging validation are required (Pending/owner decision).
- Soft/advisory and non-enforced quotas listed above are explicitly not claimed as hard quotas.

## 3. Local Validation Evidence

### 3.1 SQL-backed cross-host unit tests (`LinkRcCoordinationTests`, final run 8/8 passed)
Using two `WebApplicationFactory` hosts with distinct DI containers sharing one SQL Server LocalDB DB (real SQL connections, not InMemory):
- `Concurrent_link_creation_across_two_management_hosts_honors_hard_active_link_quota`: 10 concurrent creates across both hosts with `MaxActiveLinks=2` -> exactly 2 `201`, 8 `409/429`, DB count 2.
- `Concurrent_domain_creation_across_two_management_hosts_honors_hard_custom_domain_quota`: 6 concurrent creates with `MaxCustomDomains=1` -> 1 `201`, 5 `409/429`, DB count 1.
- `Concurrent_webhook_creation_across_two_management_hosts_honors_max_webhooks_quota`: 6 concurrent creates with `MaxWebhooks=1` -> 1 `201`, 5 `409/429`, DB count 1.
- `Concurrent_api_consumer_requests_across_two_hosts_honor_shared_per_consumer_quota`: policy `ApiRequestsPerMinute=1`, two concurrent requests with same consumer key across hosts -> one `200`, one `429`.

### 3.2 Two independent Management API processes lab (`scripts/Run-TaraLinkRcLab.ps1`; 9/9 PASS)
Two separate `dotnet TARA.Management.API.dll` processes sharing SQL LocalDB; actual checks:
- Concurrent hard link quota across 2 processes: `statuses=[409,409,409,409,409,409,201,409,409,409]`, total=1 -> PASS
- Concurrent max webhooks quota across 2 processes: `[409,409,409,409,201,409]`, hooks=1 -> PASS
- Concurrent hard custom-domain quota across 2 processes: `[409,409,409,409,201,409]`, domains=1 -> PASS
- Concurrent API consumer per-minute quota across 2 processes: `[200,429]` -> PASS
- (Worker/outbox/notification checks in same lab recorded in `DISTRIBUTED_WORKERS_VALIDATION.md`.)

### 3.3 Existing + regression tests
- Existing L4 policy/quota API tests (inheritance, tightening, max destinations/rules/webhooks, monthly quotas, link quota) remain in full unit suite.
- Lab and SQL tests are local evidence only; do not claim Staging Validated or Production capacity.

## 4. Required Pending Operational Tests

- Concurrent Bulk Import (multi-process) with max rows/preview/import under load (bounded per-request; not yet lab-tested multi-process) and rollback after failed transaction on real SQL Server 2022.
- Redis failure/recovery, distributed rate-limit multi-node behavior, API restart during quota window (in-flight transaction/retry) on Staging.
- SQL Server 2022 deadlock/transaction isolation under real load, clock skew.
- Real Staging multi-host validation (`LINK-OPS-007/008`), backup/restore/DR, 24h soak.

## 5. Status Summary

| Aspect | Status |
| --- | --- |
| Hard DB quotas (links/domains/webhooks/monthly/consumer/link-per-minute/conversion visitor) serialized across Management API processes on SQL Server | Implemented / Automatically Tested / Locally Validated (SQL LocalDB + two-process lab) |
| Per-node in-memory rate limiter | Implemented as Per-Node only; documented limitation |
| Distributed Redis rate limit | Pending (not implemented; requires ADR/staging) |
| Non-enforced quotas (API consumers count, scheduled report count) | Not enforced (documented; backlog/future) |
| Staging multi-host SQL Server 2022 validation | Pending |
