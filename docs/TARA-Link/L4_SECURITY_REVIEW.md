# L4 Security Review (Local Implementation) - TARA Link Enterprise Integration

> Date: 2026-12-28
> Scope: Local L4 implementation on `feature/tara-link-l4`; automated + local E2E evidence only.
> Overall status: **Implemented / Automatically Tested / Locally Validated for reviewed controls; independent security sign-off, staging validation and Production readiness are Pending.**

## 1. Review Scope and Method

Reviewed L4 changes: API consumer authentication/lifecycle, policy/quota enforcement, secret protection, outbound webhook SSRF/signing/delivery, notification/RASA adapter boundary, conversion privacy/idempotency, scheduled reports/download authorization, lifecycle automation, feature gates, console pages and SDKs. Method: code inspection, unit/API/OpenAPI tests, local real-browser E2E with loopback webhook receiver, negative permission/tenant checks, dependency vulnerability scan. No external penetration test or staging environment was used.

## 2. Controls Verified

### 2.1 Authentication, Authorization, Tenant Isolation
- API consumer keys: format `tara_l4_<prefix>.<secret>`; only SHA-256 hash stored; constant-time comparison; prefix lookup; invalid/rotated/revoked/expired/deactivated keys rejected (unit tests + E2E rotation check old key -> 401, new -> 200).
- Consumer scopes map only to configured permission claims; environment claim mismatch -> 403; existing JWT/OIDC auth unchanged.
- New permissions (`links.campaigns.manage`, `links.tenants.manage`, `links.integrations.manage`, `links.webhooks.manage`, `links.experiments.manage`) mapped into policies and `LinkPermissionCatalog`; UI hides/disables controls accordingly.
- Tenant-scoped queries filter by `TenantId` (applications, consumers, campaigns, webhooks, conversions, notifications, reports, dashboard/automation). Cross-tenant writes rejected: application/consumer/campaign attach/ownership/conversion link-campaign mismatch; unit tests include tenant isolation (tenant-b cannot see/access application; tenant policy cannot cross; tenant webhook quota). E2E tenant user cannot see admin webhook and cannot access policies (403).
- Viewer read-only verified in E2E (no create/mutation/automation/download controls; forbidden alerts for admin-only pages).

### 2.2 Secrets and Redaction
- API consumer raw secret returned once in response/UI dialog; not recoverable from DB (hash only); not in list DTOs.
- Webhook signing secret: encrypted at rest using AES-GCM with configuration key (`Tara:Link:Webhooks:SecretEncryptionKey`, min 24 chars; no default key); returned once; rotation replaces immediately; no secret in payloads/events/logs/snapshots/UI list/detail. Test fixture secrets are test-only values; no production secret in repository.
- Outbox/webhook fan-out recursively redacts sensitive keys (`SensitiveKeys` list: passwords, secrets, tokens, authorization, api keys, keys/hashes, cookies) before webhook payload/storage; payload size bound.
- Notification rules store recipient references only, no raw email/phone fields; validation rejects whitespace in references (by convention).
- Conversions store SHA-256 of visitor key only; conversion event data excludes visitor key/hash; UTM/values warned against sensitive data.
- Error responses/ProblemDetails don't echo secrets; SDK tests assert exception messages do not include the API key.

### 2.3 SSRF and Outbound HTTP (Webhooks / RASA adapter)
- Shared `LinkAddressPolicy` rejects metadata hosts, checks all resolved IPs against blocked ranges by default; explicit private allowlist requires global config `AllowPrivateNetworks=true` + subscription `allowPrivateNetwork=true` + exact `AllowedPrivateHosts` entries (no CIDR/wildcard).
- URL validation rejects non-http(s), userinfo, overlong hosts; DNS resolution required; validated IP pinned via `SocketsHttpHandler.ConnectCallback` (DNS rebinding mitigation); `AllowAutoRedirect=false`; decompression disabled; response size/header limits; bounded connect/request timeout; delivery worker exempt from global proxy auto settings (custom handler).
- Tests cover loopback/private/metadata block defaults, explicit private allow E2E loopback receiver, DNS failure handling, userinfo rejection, invalid URL, SSRF failure dead-lettering.
- RASA adapter uses bounded timeout and HTTP client handler; real endpoint contract/credentials pending.

### 2.4 Input Validation and Injection / Concurrency
- L4 requests validated for lengths, control characters, enums, ranges, URLs, CIDRs, event catalog membership, schedule/timezone, scopes, tenant/application existence; CSV/XLSX cells use existing spreadsheet sanitization to mitigate formula injection.
- ETag/If-Match enforced on updates/deletes for policies, applications, API consumers, webhooks, campaigns, notification rules, scheduled reports (412/428). Optimistic concurrency `DbUpdateConcurrencyException` mapped to precondition failure where applicable.
- Quota concurrency: process-local gates serialize create checks; tests cover concurrent API creates within process. **Limit:** multi-node race remains open operational item.
- Idempotency: external conversion id / idempotency key dedupe, conflict on reuse for different link/campaign; webhook delivery fan-out dedupe per subscription/event; outbox broker dedupe key.

### 2.5 Feature Gates and Safe Rollout
- All L4 endpoints/workers/UI features gated by master + sub-flags default off; Production config unchanged. UI capability endpoint reports sub-flags only when master true.
- Snapshot compiler excludes links for disabled environment/tenant policies; redirect hot path has no L4 dependency.
- Rollback by disabling flags; additive schema remains.

### 2.6 Dependency and Build Hygiene
- No new packages added. `dotnet list TARA.slnx package --vulnerable --include-transitive` reports no vulnerable packages in any project (local scan date).
- TypeScript SDK has zero npm dependencies; built locally only; dist/node_modules ignored.
- Console build passes; no new secrets in committed files/artifacts (artifacts ignored; sandbox dev config holds dev-only values clearly marked change-me).

## 3. Residual Risks / Findings

| ID | Risk | Severity (local assessment) | Status / Mitigation |
| --- | --- | --- | --- |
| L4-SEC-01 | Quota/rate gating process-local; multi-replica race | Medium (enterprise integrity) | Documented; distributed gate/constraint Pending; redirect hot path unaffected |
| L4-SEC-02 | Webhook/notification workers single-instance sequential; multi-node duplicate delivery possible | Medium (at-least-once duplicates) | Receivers dedupe by event id; distributed lease/claiming Pending |
| L4-SEC-03 | No dual-secret rotation overlap for API consumers/webhooks; rotation breaks old secret immediately | Low/Medium operational | Deliberate for L4; docs tell rotation procedure; verify with staging drill Pending |
| L4-SEC-04 | Webhook secret encryption key management/rotation not automated (single configured key) | Medium (deployment) | Requires secret store + key rotation procedure in staging; Pending |
| L4-SEC-05 | Real RASA adapter contract/auth untested; enabling misconfigured URL could leak metadata summary | Medium (external) | Disabled by default; no real RASA enabled; contract/security review Pending |
| L4-SEC-06 | Conversion idempotency rely on query (no DB unique constraints across all fields) -> concurrent duplicate window | Low | Sequential/API tests pass; DB constraint/transaction hardening recommended for staging |
| L4-SEC-07 | Notification recipient refs validation by convention; actual PII directory/RASA routing not verifiable locally | Low | References only; real directory integration Pending |
| L4-SEC-08 | Inactive link/automation multi-replica duplicates events; inbox dedupe only for expiring notifications | Low | Idempotent state changes; staging validation Pending |
| L4-SEC-09 | Browser security headers/CSP for new pages inherit existing console config; no dedicated third-party audit | Low | Screenshots/E2E only; accessibility/pen test not performed (same as L3 note) |
| L4-SEC-10 | No independent penetration test; dependency scan is point-in-time | Medium process | Required before Production; Pending |

No Critical/High code-level vulnerability was identified in the local review within tested scope. This is not a substitute for independent security sign-off.

## 4. Privacy Review

- Visitor keys hashed; no raw IP/email/phone stored in L4 tables beyond existing analytics conventions; event payloads use IDs/summaries; no secret or auth header in events/traces/logs.
- Conversion `value` is an arbitrary short string; documentation instructs not to store PII; future schema/typing could enforce numeric/decimal.
- Dashboard aggregates only; tenant scoping filters reports/lists.

## 5. Required Follow-up Before Production

1. Independent security review/pen test of L4 (including secrets, webhooks, SSRF, API consumer auth, tenant isolation).
2. Distributed quota/rate limiting and worker lease design + validation on multi-node SQL Server 2022.
3. Real RASA/RabbitMQ/webhook receiver contract, credential, TLS, egress/firewall, retry/DLQ verification and rotation drills.
4. Secret manager integration and key rotation procedure for webhook encryption key and API consumer keys.
5. Staging validation of feature flags on rollback, DB migration/backup/restore, DR, observability/PRTG, load/soak.
