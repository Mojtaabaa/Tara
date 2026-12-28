# ADR-LINK-15: L4 Enterprise Policies, API Consumers, Events and Webhooks

- **Status:** Accepted (implemented at L4 local development scope, 2026-12-28)
- **Extends:** `ADR-LINK-11-events-webhooks-integrations.md` (implemented subset), `ADR-LINK-08-api-conventions-feature-flag.md`, `ADR-LINK-07-tenant-rbac-permissions.md`

## Context

L4 required enterprise integration capabilities (policies/quotas, API consumers, lifecycle events, webhooks, RASA notification boundary) while keeping the existing .NET 10 / YARP / snapshot-LKG / JWT-OIDC / RBAC architecture, no new packages, no redirect hot-path dependencies, and default-off feature flags. The L3 baseline was complete at `feature/tara-link-l3` (`99d6677`); L4 work is isolated in `feature/tara-link-l4`.

## Decisions

1. **Policies in an L4 additive model.** `LinkEnterprisePolicyRecord` stores an environment default (`TenantId=null`) and optional tenant override per environment. Effective merge cannot weaken higher scope: scalar limits use minimum, allowed domains/redirect codes/features intersect when both scopes set them, blocked destination domains union, service enablement requires both environment and tenant enabled. L1 tenant identity model is reused; no parallel tenant store. Managed with existing `links.tenants.manage` permission plus `Tara:Link:Enterprise:PoliciesEnabled`.
2. **Process-local quota gate, documented limitation.** `LinkEnterprisePolicyService.GetGate(environment, tenant)` serializes create checks within one Management API process. Multi-node quota correctness requires distributed gating and remains an operational backlog item.
3. **API consumers under `links.ApiConsumers`, scoped with existing permissions.** New table stores key prefix, SHA-256 hash, scopes, CIDRs, expiry, status/revocation, usage counters/buckets. Key format `tara_l4_<prefix>.<secret>`; raw secret returned once. `LinkApiConsumerAuthenticationMiddleware` runs after existing JWT/OIDC authentication and produces permission claims; `LinkControllerScope` enforces environment claim and tenant scoping. Rotation replaces key immediately; revocation is irreversible. No new identity system.
4. **Events reuse existing outbox/envelope.** `LinkEventPublisher` writes existing `LinkOutbox` rows with `LinkEventEnvelope` JSON (`EventVersion` as schema version). `LinkEventCatalog` documents proposed types and `IsSupported` accepts any `tara.link.*` for forward compatibility. Existing `OutboxDispatcherHostedService` invokes webhook fan-out and notification enqueue after broker publish attempt. Real RabbitMQ publish remains Pending (local uses `LoggingIntegrationBroker`).
5. **Webhooks with explicit SSRF and signing controls.** Secrets encrypted AES-GCM with a required configuration key (min 24 chars); signature HMAC-SHA256 over `{timestamp}.{eventId}.{payload}`, headers `X-Tara-Event-Id`, `X-Tara-Event-Type`, `X-Tara-Delivery-Id`, `X-Tara-Timestamp`, `X-Tara-Signature`. Shared `LinkAddressPolicy` blocks metadata/loopback/private by default; private requires global allow + subscription flag + exact host allowlist; validated IP is pinned via `SocketsHttpHandler.ConnectCallback`, auto-redirects disabled, bounded timeout/response. At-least-once delivery with bounded retry/backoff, per-subscription circuit breaker, dead-letter and audited manual replay. Delivery worker is sequential within a single scoped `DbContext`; multi-node claiming is Pending.
6. **RASA as configurable port with honest test double.** `ILinkRasaNotificationClient` with `ConfigurableRasaNotificationClient` (real HTTP only if `Tara:Integrations:Rasa:Enabled=true` + `BaseUrl`) and standard test double returning `Simulated`/`rasa-testdouble`. `Sent` is reserved for real provider success. Notification rules support event match, recipient references (no raw contact data), dedup/cooldown, bounded retries, history.
7. **Feature flags default off.** Master `Tara:Link:Enterprise:Enabled` plus per-capability flags and `Tara:Link:Webhooks:SecretEncryptionKey`/`AllowPrivateNetworks`; capabilities endpoint exposes flags only when master is on. Production config unchanged; flags enabled only in local dev/E2E temp config.
8. **OpenAPI and contracts.** L4 controllers declare explicit `ProducesResponseType` DTOs; additive DTO fields on existing `LinkDto`/`LinkListItemDto` (`ApplicationId`, `Owner`, `CampaignId`) preserve compatibility. Transformer documents ETag response headers for L4 resources; snapshot `docs/API/management-openapi.v1.json` re-exported and contract test enforces match.

## Consequences

- L4 functionality is additive and rollbackable by disabling flags; migration `L4_Enterprise` is additive (new tables/columns/indexes).
- Enterprise clients get scoped credentials, signed async events and quotas without hot-path coupling.
- Residual limitations are explicit: process-local quota/rate gates and workers, single-instance assumption, immediate key invalidation on rotation, no real RASA/RabbitMQ/staging validation, no independent security sign-off yet.
- Operational blockers `LINK-OPS-001..011` plus L4 staging/DR/security items remain Pending and release-blocking for Production.
