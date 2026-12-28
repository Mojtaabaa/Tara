# Enterprise Policy and Quota Design - TARA Link L4

> Status: Implemented, Automatically Tested, Locally Validated. Staging/Production not claimed.

## 1. Model

New table/entity `LinkEnterprisePolicyRecord` (`LinkEnterprisePolicies`) stores one environment-default policy (`TenantId = null`) and optional tenant override policies (`TenantId = tenant.Id`) per environment. This is an additive L4 model; L1 tenant records remain the identity/tenant source of truth. Policies are managed only by users with `links.tenants.manage` and feature `Tara:Link:Enterprise:PoliciesEnabled`.

Fields:
- `ServiceEnabled` (default true)
- `DefaultDomainId`, `DefaultExpirationDays`
- Limits: `MaxActiveLinks`, `MaxLinksPerMinute`, `MaxCustomDomains`, `MaxBulkImportRows`, `ApiRequestsPerMinute`, `QrGenerationsPerMonth`, `AnalyticsExportsPerMonth`, `MaxWebhooks`, `MaxDestinationsPerLink`, `MaxRulesPerLink`, `MaxLinkLifetimeDays`
- `AllowedDestinationDomains`, `BlockedDestinationDomains` (exact or `*.` suffix patterns)
- `AllowedRedirectStatusCodes` (subset of 301/302/303/307/308)
- `AllowedFeatures` (feature key allowlist)
- `AnalyticsEventsPerDay`, `AnalyticsRetentionDays`
- Audit fields `CreatedUtc/By`, `UpdatedUtc/By`, `RowVersion` -> ETag (`If-Match` required on update/delete; missing/mismatched -> 412/428).

## 2. Effective Merge Rules (cannot weaken higher scope)

Effective policy for `(environment, tenant)` = merge(environment default, tenant override):

- **Service enablement**: effective `ServiceEnabled = (environment enabled) AND (tenant enabled if a tenant policy exists)`, default true when unset. Either scope can disable service; a tenant policy cannot re-enable a service disabled at environment scope. The snapshot compiler consistently excludes all links when the environment policy is disabled. Automated tests cover tenant disable and quota tightening.
- **Scalar limits**: stricter/smaller value wins (`min(tenant, environment)`), including active links, per-minute link limit, custom domains, bulk rows, API requests/minute, QR/month, exports/month, webhooks, destinations/link, rules/link, max lifetime, analytics events/day, retention days. Absent value falls back to other scope.
- **Allowed destination domains**: if both scopes set a non-empty list, result is the intersection; if only one sets it, that list applies; empty/absent list means no restriction from that scope.
- **Blocked destination domains**: union of both scopes (any block wins).
- **Allowed redirect status codes**: intersection when both non-empty, otherwise whichever is set.
- **Allowed features**: intersection when both non-empty, otherwise whichever is set.
- Defaults (`DefaultDomainId`, `DefaultExpirationDays`) fall back from tenant to environment.

Tests in `LinkL4ApiTests` cover inheritance, tenant tightening, blocked domain merge, quota enforcement and concurrent API creates (SQL/in-memory test gate).

## 3. Enforcement Points

| Operation | Checks |
| --- | --- |
| Link create (`LinksController`) | service enabled, effective defaults (domain/expiry), quota active links + links/min, redirect status allowed, destination domain allow/block, lifetime max, per-request API consumer quota; quota gate serialization |
| Link update | effective policy validation, domain/lifetime/redirect rules, service enablement |
| Domain create (`LinkDomainsController`) | custom domain quota |
| Destination create/update (`LinkDestinationsController`) | destination count/link quota, destination allow/block list, feature enablement |
| Rule create (`LinkRoutingRulesController`) | rules/link quota |
| QR (`LinkQrController`) | QR feature flag and monthly QR quota |
| Bulk import preview/import (`LinkBulkController`) | max bulk rows policy limit (no side effects on preview) |
| Analytics export (`LinkAdvancedAnalyticsController`) | monthly export quota |
| Webhook create (`LinkWebhooksController`) | max webhooks quota (tenant-scoped enforcement) |
| API consumers | API requests/minute policy quota and per-consumer rate limit |
| Snapshot compiler | excludes links when environment/tenant `ServiceEnabled=false` |

Violations surface through existing `LinkControllerBase` mapping:
- Validation/policy errors -> 400/409 ProblemDetails with descriptive code.
- Quota exceeded -> 409 (or 429 when rate/Retry-After applies) with `Retry-After` when provided.
- Feature disabled -> existing feature gate behavior (404/403) via `RequireFeature`/`RequireL4`.

## 4. Quotas / Usage APIs

- `GET /link-enterprise-policies` (list), `POST`, `GET/PUT/DELETE /{policyId}`, `GET /effective?tenantId=`, `GET /usage?tenantId=` (requires `links.tenants.manage` + feature).
- `GET /link-enterprise/dashboard`, `GET /link-enterprise/usage` (view permission; feature `DashboardEnabled`).
- `LinkQuotaUsageDto` exposes active links/limits, links created last minute, domains, webhooks, consumers, API requests 24h, analytics events 24h, effective policy and a string utilization map. Dashboard includes per-scope quota rows (environment + tenants).

## 5. Concurrency and Limitations (Explicit)

- Create-path quota checks are serialized in-process via `LinkEnterprisePolicyService.GetGate(environment, tenant)` (`SemaphoreSlim` per scope). This prevents races within one Management API process and is covered by tests with concurrent API creates.
- **Multi-node enforcement is not implemented**: two Management API replicas can race quota checks; distributed gating requires a shared lease/atomic counter/DB constraint (operational backlog, not on the redirect hot path). Do not claim global quota correctness across replicas.
- Usage/counters are approximate operational signals (in-memory/SQL buckets); they are not billing-grade.
- `AllowedFeatures` is enforced where feature-gated hooks exist; it is not a blanket replacement for all existing `Tara:Link:*` configuration flags. Review before enabling in staging.
- Policy history is available through existing configuration/routing history where emitted; a dedicated policy history page was not part of the delivered UI (policy list/edit/delete is delivered). Events `tara.link.enterprise_policy.created/updated/deleted` are emitted to outbox.

## 6. Feature Flags

`Tara:Link:Enterprise:Enabled` + `Tara:Link:Enterprise:PoliciesEnabled`; policies are default off. `LinkCapabilities` exposes `enterprisePolicies` true only when both master and sub-flag are enabled. UI hides/read-only states according to capabilities.

## 7. Rollback

Set `Tara:Link:Enterprise:PoliciesEnabled=false` (or master false) to stop policy API access and enforcement hooks; existing configuration/links remain. Additive tables/migration can remain; no destructive rollback was executed. Re-enable only after verifying policy data.
