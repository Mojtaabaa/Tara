# Enterprise Integration Design - TARA Link L4

> Status: **Design + Implementation (local)**. Implemented and automatically/locally tested; Staging Validation and Production Readiness are Pending.

## 1. Goals and Non-Goals

**Goals**
- Give enterprise API consumers scoped, rotatable, revocable machine credentials without creating a parallel identity system.
- Enforce environment/tenant policies and quotas consistently in the existing Management API write paths.
- Emit lifecycle events through the existing transactional outbox and deliver them asynchronously (webhooks, notifications) without touching the redirect hot path.
- Provide campaign/UTM/conversion analytics, scheduled reports and configurable lifecycle automation.
- Keep all new capabilities behind default-off feature flags and preserve L1-L3 contracts.

**Non-Goals / Pending**
- No real RabbitMQ broker deployment, multi-node worker leasing, or external RASA/JAM/LMS/TMS/RAAVI/CDN integration validation in this phase.
- No parallel event bus, permission system, audit store, or identity provider.
- No SQL/Redis/RabbitMQ/HTTP call added to ordinary redirects.

## 2. Architecture Overview

```
                 Management API (Control Plane)
  Controllers (JWT/OIDC or X-Tara-Api-Key) --> LinkEnterprisePolicyService (policies/quotas)
      |                                             |
      |--> LinkApiConsumerService                   +--> hooks in Link/Domain/Destination/Rule/QR/Bulk/Analytics
      |--> LinkCampaignService (campaigns/UTM/conversions)
      |--> LinkWebhookService (subscriptions/deliveries/fanout/delivery)
      |--> LinkNotificationService (rules/history/RASA port or test double)
      |--> LinkScheduledReportService (CRUD/worker/download, reuses L2 export)
      |--> LinkEnterpriseDashboardService + LinkAutomationService
      |
      +--> LinkEventPublisher --> existing LinkOutbox (same transaction as domain write)
                                      |
                     OutboxDispatcherHostedService (existing)
                       | TryPublishAsync (broker abstraction) -> real RabbitMQ Pending
                       | FanoutFromOutboxAsync -> LinkWebhookDeliveries
                       | EnqueueFromOutboxAsync -> LinkNotifications

  Hosted workers (Management API process):
    LinkWebhookDeliveryHostedService   (due deliveries, sequential within scoped DbContext)
    LinkNotificationHostedService      (due notifications, sequential within scoped DbContext)
    LinkScheduledReportHostedService   (due reports)
    LinkLifecycleAutomationHostedService (per-environment automation cycle)

  Data Plane (Proxy/Gateway/Resolver):
    unchanged redirect hot path; consumes compiled immutable snapshots only.
```

### Component Responsibilities

| Component | File | Responsibility |
| --- | --- | --- |
| Shared contracts | `src/Shared/TARA.Contracts/Links/LinkEnterpriseContracts.cs`, `LinkEventCatalog` | DTOs, requests, event catalog, feature info; additive fields on existing `LinkListItemDto`/`LinkDto` |
| Outbound security | `src/Shared/TARA.Common/Links/LinkOutboundSecurity.cs` | Shared IP/host SSRF policy (`LinkAddressPolicy`, DNS resolver abstraction) |
| Entities | `src/ControlPlane/TARA.Persistence/Entities/LinkEnterpriseRecords.cs` | All L4 tables; additive columns on `LinkRecord` |
| Secret protector / publisher | `src/ControlPlane/TARA.Persistence/Links/LinkEnterpriseSupport.cs` | AES-GCM secret protection; outbox envelope publishing |
| Policies/quotas/apps | `LinkEnterprisePolicyService.cs` | CRUD, inheritance merge, identities, quotas, usage counters |
| API consumers | `LinkApiConsumerService.cs`, `LinkApiConsumerAuthenticationMiddleware.cs` | Credential lifecycle, hashing, auth, usage buckets |
| Webhooks | `LinkWebhookService.cs`, `LinkL4Workers.cs` | Subscription lifecycle, fan-out, delivery worker, SSRF, HMAC, retries, DLQ, replay |
| Campaigns/UTM/conversions | `LinkCampaignService.cs` | Campaign state machine, UTM preview/apply, conversion attribution/analytics/report rows |
| Notifications/RASA | `LinkNotificationService.cs` | Rules, dedup/cooldown, retries, adapter/test double |
| Scheduled reports | `LinkScheduledReportService.cs` | CRUD, schedule, run, CSV/XLSX download |
| Dashboard/automation | `LinkEnterpriseDashboardService.cs` | Enterprise dashboard, quota rows, automation cycle |
| Controllers/workers | `src/ControlPlane/TARA.Management.API/Links/LinkL4Controllers.cs`, `LinkL4Workers.cs`, `Program.cs` | REST endpoints, feature gates, worker registration |
| Console | `src/TARA.Console/src/pages/links/*`, `composables/useLinkL4.ts` | Admin pages, permission/feature aware navigation and controls |
| SDKs | `src/Sdk/TARA.Link.Client/`, `sdk/tara-link-js/` | Typed clients and developer docs |

## 3. Request and Event Flows

### 3.1 API consumer request
1. Request arrives with `X-Tara-Api-Key: tara_l4_<prefix>.<secret>` or existing JWT/OIDC bearer token.
2. `LinkApiConsumerAuthenticationMiddleware` (after `UseAuthentication`) hashes the presented secret (SHA-256), looks up an active, non-revoked, non-expired consumer by prefix, verifies hash in constant time, optionally checks IP CIDRs, and builds a principal with permission claims from configured scopes plus environment/tenant claims.
3. Existing controllers authorize with existing permission policies; `LinkControllerScope` enforces the consumer's environment claim matches the route environment and tenant scoping.
4. API usage is recorded asynchronously/within request service calls in hourly buckets (`LinkApiConsumerUsage`); admin UI shows totals/24h buckets.
5. Invalid/expired/revoked keys return 401; scope/tenant/environment violations return 403.

### 3.2 Policy/Quota enforcement
- Before link create/update, domain create, destination create/update, rule create, QR generate, bulk import preview/import, analytics export, webhook create, and API consumer API rate checks, the applicable effective policy is merged from environment default plus tenant override.
- Limits and allow/block lists are enforced fail-closed with validation/policy errors or quota exception mapped by `LinkControllerBase` to `409`/`429` with `Retry-After`.
- `LinkSnapshotCompiler` excludes links for disabled environments/tenants (`ServiceEnabled=false`).
- `LinkEnterprisePolicyService.GetGate(env, tenant)` serializes create checks within the process; this is documented as process-local, not multi-node.

### 3.3 Event -> outbox -> fan-out
1. Domain write commits its entity change and an outbox row (`LinkOutbox`) with a `LinkEventEnvelope` JSON payload (`eventId`, `eventType`, `eventVersion`, `tenantId`, `environmentId`, `linkId`, `occurredUtc`, `correlationId`, `subjectId`, `data`).
2. Existing `OutboxDispatcherHostedService` polls every 5 seconds and calls `IIntegrationBroker.TryPublishAsync` (stub/logging broker locally; real broker Pending).
3. After broker publish attempt, it calls `LinkWebhookService.FanoutFromOutboxAsync` and `LinkNotificationService.EnqueueFromOutboxAsync`.
4. Fan-out redacts sensitive payload keys, wraps/sanitizes into a stable envelope, matches active subscriptions/rules by environment and tenant scope, and inserts `LinkWebhookDeliveries` / `LinkNotifications` idempotently (dedupe by subscription/event or rule/event/recipient).
5. Workers process due rows. Outbound HTTP failures are retried with backoff/jitter, circuit breaker per subscription, and terminal dead-letter after bounded attempts; notification provider failures use bounded retries.

## 4. Security Boundaries

- **Secrets**: API consumer secrets returned once, only SHA-256 hash stored; webhook signing secrets only returned once, stored encrypted with AES-GCM keyed by configuration; secrets are redacted from logs/payloads/snapshots/exports. No secret in source code.
- **Outbound SSRF**: webhooks resolve hostname, reject metadata/loopback/private/link-local by default, require configuration + subscription `AllowPrivateNetwork` + exact `AllowedPrivateHosts` for private destinations, pin validated IP in `SocketsHttpHandler.ConnectCallback`, disable auto-redirects, bound response size/time, no userinfo allowed.
- **Tenant isolation**: every L4 query scopes by `EnvironmentId` and `TenantId` when tenant-scoped; cross-tenant writes rejected; API consumer environment claim enforced.
- **RBAC**: new permissions `links.campaigns.manage`, `links.tenants.manage`, `links.integrations.manage`, `links.webhooks.manage` (and existing view/update/analytics.export policies) guard endpoints.
- **Feature flags**: default off; missing flags -> 404/403 feature gate path; UI hides/reports disabled state.

## 5. Failure Handling and Honesty

- If no eligible broker/worker is available, writes still commit with outbox rows; delivery is at-least-once and eventually retried/dead-lettered (subject to limits). Outbox retention/dispatch monitoring is operational work.
- RASA test double marks notifications `Simulated` with provider `rasa-testdouble`; `Sent` is reserved for a successful real HTTP adapter response. The UI and test report keep these distinct.
- Conversion analytics shows `Not Available`/null rates when there are no valid conversions or no redirect denominator; no fabricated percentages.
- Webhook delivery history, notification history and dashboard counts expose pending/retrying/dead-letter/failure states.
- Multi-node delivery, secrets rotation drills, DR, external RASA/RabbitMQ validation and staging validation remain Pending operational blockers (`LINK-OPS-001..011` + L4 ops items in `L4_RELEASE_CHECKLIST.md`).

## 6. Scaling / Portability Notes

- Hosted workers and quota gate are process-local. Running multiple Management API replicas requires distributed leases/claiming and quota serialization (not implemented; documented as operational backlog).
- Webhook delivery uses one shared scoped `DbContext` with sequential delivery processing per batch; concurrency is constrained by the batch loop. Future parallelism needs per-delivery scoped contexts and lease claiming.
- Data model is additive; migration `L4_Enterprise` can remain on rollback while flags are turned off. Disabling flags stops new L4 operations and workers.
- API compatibility: additive fields and routes under `/api/v1`; breaking changes require a new version per `ADR-LINK-08`.

## 7. Status Summary

| Capability | Implemented | Automatically Tested | Locally Validated | Staging Validated | Production Ready | Pending |
| --- | --- | --- | --- | --- | --- | --- |
| Policies/quotas | Yes | Yes (API + concurrency tests) | Yes | No | No | Real multi-node quota/runtime config |
| API consumers | Yes | Yes | Yes (E2E) | No | No | Secret manager integration/staging |
| Webhooks | Yes | Yes (unit incl. loopback HTTP) | Yes (E2E loopback receiver) | No | No | Real external endpoints, multi-node workers, key rotation drill |
| Notifications/RASA | Yes (adapter + test double) | Yes | Yes (Simulated only) | No | No | Real RASA contract/endpoint/credentials/delivery |
| Campaigns/UTM/conversions | Yes | Yes | Yes (E2E) | No | No | Staging traffic validation |
| Scheduled reports/automation | Yes | Yes | Yes (E2E CSV download; automation run) | No | No | Real RASA/email delivery, DR/soak |
| SDKs/docs | Yes | Yes (.NET; TS local build/test) | Local build only | No | No | Publication/approval, staging usage |
