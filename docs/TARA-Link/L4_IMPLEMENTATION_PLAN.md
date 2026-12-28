# L4 Implementation Plan - Enterprise Integration & Automation

> Date: 2026-12-28
> Branch/worktree: `feature/tara-link-l4` at `C:\Projects\Tara-link-l4` (base: L3 head `99d6677`)
> Scope: TARA Link Phase L4 only. L1/L2/L3 behavior and existing worktrees are preserved.

## 1. Inputs and Constraints

- Baseline: L3 report `PHASE_L3_REPORT.md`; L3 commits `17d8d0a`, `4d8a86a`, `99d6677`.
- Architecture preserved: .NET 10, ASP.NET Core, YARP, Control Plane / Data Plane separation, SQL Server 2022 + EF Core, Redis/RabbitMQ outbox, immutable snapshot + LKG + rollback, JWT/OIDC/mTLS, tenant RBAC, Vue 3 + Vuetify 3.
- Ordinary redirect hot path remains independent of SQL, Redis, RabbitMQ, RASA, webhooks and other microservices. L4 work executes in Management API workers/filters only.
- New packages: none. The `.NET SDK` uses existing shared package references; the TypeScript SDK uses Node built-ins/global `fetch` only and is built locally, not published.
- All L4 feature flags default off. Production configuration files were not changed.
- No external system was modified; real RASA/RabbitMQ/network integration is not claimed.

## 2. Scope and Backlog Mapping

Existing backlog IDs `LINK-L4-001..015` are retained. Scope-extension IDs were added in `PRODUCT_BACKLOG.md`:

| Backlog | Delivered Scope | Status |
| --- | --- | --- |
| `LINK-L4-001` | Enterprise policies, tenant overrides, effective merge, CRUD/usage/effective APIs, owner/observability fields | Implemented / Automatically Tested / Locally Validated |
| `LINK-L4-002` | Quotas/enforcement hooks for links, domains, destinations, rules, QR, bulk import, analytics export, webhooks, API consumers; 409/429 with `Retry-After`; process-local serialization documented | Implemented / Automatically Tested |
| `LINK-L4-003` | Reuse of existing `LinkOutbox` + `LinkEventEnvelope`; catalog + `tara.link.*` validation; outbox fan-out to webhooks and notification enqueue; idempotent inbox claims | Implemented / Automatically Tested / Locally Validated |
| `LINK-L4-004` | Webhook subscriptions, encrypted secret, HMAC-SHA256 signatures, SSRF-safe pinned delivery, retries/backoff/circuit breaker/dead-letter, manual replay, test send, stats | Implemented / Automatically Tested / Locally Validated |
| `LINK-L4-005` | API consumers with scoped permissions, SHA-256 key hash, rotation, activation/deactivation/revocation, IP CIDR allowlist, expiry, usage buckets, `X-Tara-Api-Key` middleware | Implemented / Automatically Tested / Locally Validated |
| `LINK-L4-006` | Campaign lifecycle, default UTM, UTM builder/preview, link attach/detach, campaign analytics, conversions | Implemented / Automatically Tested / Locally Validated |
| `LINK-L4-007` | Integration contracts and test double for RASA; configurable adapter port; JAM/LMS/TMS/RAAVI/CDN integration samples not delivered | Partial - RASA adapter/test double only; external systems Pending |
| `LINK-L4-008` | RASA notification rules/history, deduplication/cooldown, retries; real RASA HTTP adapter disabled unless explicitly configured and verified | Adapter/test double Implemented; real RASA delivery Pending |
| `LINK-L4-009` | RAAVI/CDN signed authorization integration | Pending (not implemented in this phase) |
| `LINK-L4-010` | JAM/LMS/TMS integration samples | Pending (not implemented in this phase) |
| `LINK-L4-011` | Vue/Vuetify L4 pages, permission/feature-aware navigation, EN/FA RTL/LTR, dark/light, responsive | Implemented / Locally Validated |
| `LINK-L4-012` | Enterprise dashboard, quota utilization, usage, inactive links, automation run result | Implemented / Automatically Tested / Locally Validated |
| `LINK-L4-013` | L4 security tests, negative permission/isolation tests, SSRF/secret/redaction/idempotency checks | Implemented / Automatically Tested; independent security sign-off Pending |
| `LINK-L4-014` | L4 observability/metrics hooks and runbook/DR items; PRTG/DR/backup-restore lab | Partial - docs/hooks only; operational validation Pending |
| `LINK-L4-015` | L4 E2E + L1/L2/L3 regression and release readiness evidence | Implemented / Locally Validated; staging/load/soak Pending |
| `LINK-L4-016` (extension) | `.NET 10` SDK (`TARA.Link.Client`) and TypeScript SDK (`tara-link-js`) + developer docs | Implemented / Automatically Tested / Locally built |
| `LINK-L4-017` (extension) | Scheduled reports (daily/weekly/monthly/custom, CSV/XLSX, scopes/channels) + lifecycle automation (expiry, notifications, optional archive/quarantine) | Implemented / Automatically Tested / Locally Validated |
| `LINK-L4-018` (extension) | Notification orchestration rules, history, provider separation (`Sent` vs `Simulated`) and RASA adapter boundary | Implemented / Automatically Tested / Locally Validated (test double only) |

## 3. Work Packages

1. **Contracts and data model** (`LinkEnterpriseContracts.cs`, `LinkEnterpriseRecords.cs`, `TaraDbContext`, migration `L4_Enterprise`):
   - Policies, applications, API consumers/usage, webhook subscriptions/deliveries, campaigns, goal conversions, notification rules/notifications, scheduled reports/runs, quota counters, event inbox.
   - Additive `ApplicationId`, `Owner`, `ArchivedUtc` on existing links.
2. **Policy and quota engine** (`LinkEnterprisePolicyService`):
   - Environment default (`TenantId=null`) and tenant override records.
   - Effective merge: minimum scalar limits, allowed-domain intersection, blocked-domain union, redirect-code and feature intersection.
   - Hooks in link/domain/destination/rule/QR/bulk/export/snapshot paths.
   - Process-local gate serialization (`GetGate`) for concurrent creates; multi-node quota enforcement remains an operational item.
3. **Security and integration primitives**:
   - `LinkSecretProtector` AES-GCM using `Tara:Link:Webhooks:SecretEncryptionKey` (min 24 chars, no default key).
   - `LinkEventPublisher` wrapping existing outbox.
   - Shared `LinkAddressPolicy`/`ILinkHostResolver` SSRF/DNS validation used by webhooks.
   - `LinkApiConsumerAuthenticationMiddleware` and API consumer service.
4. **Webhooks** (`LinkWebhookService`, workers in `LinkL4Workers.cs`, outbox dispatcher integration).
5. **Campaigns, UTM, conversions** (`LinkCampaignService`): lifecycle state machine, UTM builder, conversion attribution (`last_click`/`first_click`), idempotency, late flag, anti-fraud hourly limit, analytics and report rows.
6. **Notifications and RASA boundary** (`LinkNotificationService`): rule CRUD, dedup/cooldown, retry, `ILinkRasaNotificationClient`, `ConfigurableRasaNotificationClient`, `TestDoubleRasaNotificationClient` (`Simulated`, provider `rasa-testdouble`).
7. **Scheduled reports and automation** (`LinkScheduledReportService`, `LinkEnterpriseDashboardService`): reuse L2 analytics export and CSV/XLSX pipeline; report scheduling/pause/resume/run/download; lifecycle automation (expire disable, expiring notification, optional archive after configured days, violation report/quarantine config gates, inactive report).
8. **API controllers/workers** (`LinkL4Controllers.cs`, `LinkL4Workers.cs`, `Program.cs`): 48 OpenAPI paths under L4 routes; ETag/If-Match; feature gates; workers.
9. **SDKs and developer docs**:
   - `.NET 10`: `src/Sdk/TARA.Link.Client/` with DI extension, typed key calls, safe/idempotent retry only, ProblemDetails mapping, ETag/idempotency headers.
   - TypeScript: `sdk/tara-link-js/` server-side client, API key/token providers, AbortSignal, ProblemDetails mapping, safe retries; not for browser secret embedding.
   - Docs quick start, auth, scopes, signature verification, event catalog.
10. **Frontend**: 15 L4 pages, shared `useLinkL4Base`, nav/menu feature + permission aware, locales EN/FA.
11. **Tests/E2E**: `LinkL4ApiTests` (8), `LinkL4SdkTests` (3), `e2e/link-l4.spec.ts` (2), L1/L2/L3 regression E2E, console build, OpenAPI snapshot/export, vulnerability scan.
12. **Documentation and local commits**: this plan, designs/guides, security review, test report, release checklist, final report, ADR updates, existing doc addenda, backlog/roadmaps.

## 4. Feature Flags (default off)

| Flag | Purpose |
| --- | --- |
| `Tara:Link:Enterprise:Enabled` | Master L4 flag (all L4 controllers require it) |
| `Tara:Link:Enterprise:PoliciesEnabled` | Policies/quotas APIs and hooks |
| `Tara:Link:Enterprise:ApplicationsEnabled` | Applications/ownership APIs |
| `Tara:Link:Enterprise:ApiConsumersEnabled` | API consumers APIs and API-key middleware |
| `Tara:Link:Enterprise:WebhooksEnabled` | Webhooks APIs/workers/fan-out |
| `Tara:Link:Enterprise:CampaignsEnabled` | Campaign/UTM APIs |
| `Tara:Link:Enterprise:ConversionsEnabled` | Conversion record/list APIs and attribution |
| `Tara:Link:Enterprise:NotificationsEnabled` | Notification rules/history/worker/RASA adapter |
| `Tara:Link:Enterprise:ScheduledReportsEnabled` | Scheduled report CRUD/worker/download |
| `Tara:Link:Enterprise:DashboardEnabled` | Enterprise dashboard/usage APIs |
| `Tara:Link:Enterprise:AutomationEnabled` | Lifecycle automation APIs/worker |
| `Tara:Link:Webhooks:SecretEncryptionKey` | Required (min 24 chars) when creating/rotating webhook secrets |
| `Tara:Link:Webhooks:AllowPrivateNetworks` | Default false; explicit allowlist still required per subscription |
| `Tara:Integrations:Rasa:Enabled` / `BaseUrl` | Real HTTP RASA adapter only when explicitly enabled and configured; otherwise test double |

Local Development sandbox/E2E configuration enables these flags. Production configuration files do not.

## 5. Dependencies and Assumptions

- Depends on L1-L3 services (outbox, snapshot/LKG, analytics export, notification pipeline, permission policies, link/domain/destination/rule/QR/bulk APIs).
- Assumes a single Management API process for process-local quota gating and single-instance hosted workers during the local phase; multi-node leases/serialization are operational backlog (`LINK-OPS-001..011` + L4 ops items).
- Assumes a secure secret store provides `Tara:Link:Webhooks:SecretEncryptionKey` in deployed environments; rotation procedure for this key is not automated in L4.
- Assumes external recipients/servers verify HMAC signatures and deduplicate by `X-Tara-Event-Id`; delivery is at-least-once.
- RASA endpoint contract is not available in this repository/environment; the adapter is a port with a clearly labelled standard test double.

## 6. Definition of Done for Local Phase

- `dotnet build TARA.slnx -c Release` succeeds.
- Unit/API/OpenAPI contract tests pass; proxy/PoC integration and PoC tests pass; vulnerability scan clean.
- L4 Playwright E2E and L1/L2/L3 regression E2E pass with real Chrome/Management API/Proxy/Vite harness.
- Console production build passes; TypeScript SDK local build + 3 tests pass.
- OpenAPI snapshot re-exported and matches generated contract.
- Required L4 documents and updates written; statuses use the approved vocabulary and do not claim staging/production readiness.
- Local commits only; no push/merge/tag/Production change/external-system change.
