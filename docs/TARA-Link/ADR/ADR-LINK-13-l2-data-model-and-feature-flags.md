# ADR-LINK-13: L2 Data Model, Feature Flags, Trusted Proxy & Cache Boundaries

- **Status:** Accepted for L2 development (2026-12-28)
- **Related:** D-01, D-04, D-05, D-06, D-10, ADR-LINK-05, ADR-LINK-06, ADR-LINK-10

## Context

L2 adds sensitive link controls, advanced analytics/retention, bulk jobs, moderation, Redis-backed
distributed controls/cache and optional trusted-proxy support for Management API. Any change must keep
normal redirect path independent of SQL/Redis/RabbitMQ, preserve MVP snapshots/LKG compatibility and
keep schema changes additive.

## Decisions

1. **Additive snapshots:** `LinkResolverLink` gains optional default fields (`HasPassword`,
   `PasswordUpdatedTicks`, `UsageLimit`, `UsedCount`, `AccessPolicy`, `RateLimitPerMinute`,
   `RateLimitDistributed`, `RateLimitFailOpen`) serialized with `WhenWritingDefault`. Existing schema
   version 1 snapshots retain identical canonical hash/serialization; no password hash or secret is
   ever included. Published snapshot still drives normal-link redirect.
2. **Sensitive link execution:** Password-protected and usage-limited links use resolver forms and
   internal Management API endpoints authenticated with `X-Tara-Link-Node-Key`
   (`Tara:Link:Resolver:ApiKey`, falling back to analytics ingest key). Password verification uses SQL
   hash; usage uses SQL conditional atomic update + `UsageConsumptions` idempotency key. Missing
   Management API/feature flag = fail-closed 503/404.
3. **Feature flags (default false unless noted):**
   `Tara:Link:Qr:Enabled`, `Password:Enabled`, `Usage:Enabled`, `AccessPolicy:Enabled`,
   `BotDetection:Enabled`, `GeoIp:Enabled`, `Bulk:Enabled`, `Analytics:RabbitMq:Enabled`,
   `Cache:Enabled`, `RateLimit:Distributed:Enabled`, `Retention:Enabled` (default true for safety of
   existing retention behavior), `Jobs:WorkerEnabled` (default true), `Analytics:RollupsEnabled`
   (default true). Capabilities endpoint exposes flags so UI hides disabled features.
4. **Management API trusted proxy:** Independent section `Tara:Management:ForwardedHeaders`, disabled
   by default, reuses fail-closed `TaraForwardedHeadersPolicy` (`KnownProxies`, `KnownNetworks`,
   `ForwardLimit`, header toggles). It never reads/trusts `Tara:ForwardedHeaders` automatically.
5. **Redis cache:** Optional response cache only for non-sensitive analytics/reporting responses
   (`Provider=Memory|Redis`, default disabled); keys include environment/access scope/invalidation
   version; Redis failures increment error metrics and fall back to source; link/security/analytics
   mutations invalidate environment version; no secrets/hashes cached.
6. **Moderation:** Environment blocklist (`Domain`/`UrlPrefix`) enforced on link create/update;
   quarantined links are excluded from snapshot compilation and reported with status `Quarantined`;
   abuse reports and resolution are audited via outbox, never contain password/hash.
7. **Additive persistence:** New tables/columns only; migrations
   `20261227201046_L2_LinkAdvancedFeatures` and `20261227202823_L2_LinkModeration`; defaults backfilled
   for existing `EnvironmentSettings` (`AnalyticsAggregateRetentionMonths=24`,
   `AccessPolicyJson='{}'`). No destructive column/table change.

## Consequences

- Rollback by feature flag is immediate for protected/bulk/analytics features; schema remains
  backward compatible with previous binary for additive columns/tables.
- Production still requires configured secret store keys (node key, grant signing key), approved
  Redis/RabbitMQ/GeoIP source and staging evidence per `LINK-OPS`.
- L3/L4 remain out of scope.
