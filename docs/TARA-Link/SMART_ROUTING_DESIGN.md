# Smart Routing Design (L3)

> Status: Implemented at Development scope on `feature/tara-link-l3` (2026-12-28).  
> Production not approved; `LINK-OPS-001..011` remain independent Pending operational validation.

## 1. Goals and Non-goals

- **Goals:** deterministic multi-destination routing, declarative safe rules (AND/OR/NOT/group), priority/order, weighted and stable selection algorithms, A/B experiments with honest analytics, active health checks with failover/fallback and fail-closed `503`, zero-side-effect simulator, privacy-safe routing traces, permission-aware Vue/Vuetify UI, backward-compatible snapshot/LKG/rollback.
- **Non-goals (L4 or later):** dynamic expressions/scripts, geo-fencing with external lookups, ML-driven routing, cross-link global experiments, arbitrary HTTP methods in health probes, non-HTTP destination protocols.

## 2. Architecture

- **Shared pure engine:** `src/Shared/TARA.Contracts/Links/LinkRoutingEngine.cs` and `LinkRoutingContracts.cs`. No ASP.NET, EF Core or database dependencies. Both Management simulator and Proxy resolver call the same `LinkRoutingEngine.Evaluate(document, link, context, state)` so preview and production decisions match.
- **Management Control Plane:** destinations, policy, rules, experiments, conversions, health policies/state/history, simulator, traces/history queries. All mutations are environment/tenant scoped, ETag/If-Match protected where mutable, audited through `LinkRoutingHistory` + outbox (`tara.link.routing.*`).
- **Snapshot:** `LinkSnapshotCompiler` compiles destinations, routing policy, rules, running/completed experiments and current health state into the existing versioned `LinkResolverDocument` (additive optional fields on `LinkResolverLink` and `LinkResolverSettings.AllowedHeaders`). Validation on compile blocks broken references, invalid rule ASTs and manual policy without destination.
- **Data Plane:** `LinkResolverMiddleware` selects the destination with the shared engine before applying query policy/CSP/redirect. Access policies, password, usage, rate limits and request-method/health enforcement keep their existing ordering: eligibility → access/security/rate/usage flows → routing selection → destination URL validation/query policy → redirect. Usage confirmation consumes only after routing/preflight succeeds; single-use SQL semantics remain authoritative.
- **LKG / rollback:** routing fields travel in the same signed/checksummed snapshot and LKG versioning. Rollback republishes the previous configuration version; no separate routing file exists.
- **Legacy compatibility:** simple single-destination links keep the legacy canonical snapshot shape (`Destinations`/`RoutingPolicy` omitted unless routing features are actually configured), so L1/L2 snapshots and canonical hashes remain unchanged.

## 3. Destination Model

- Up to 20 destinations per link (`LinkDestinationService.MaxDestinationsPerLink`), at least one destination must remain at all times.
- Fields: name, target URL (validated http/https, no self-redirect), priority `0..1,000,000` (lower wins), weight `1..1,000,000`, enabled, default, fallback, primary, UTC start/expiry window (`End > Start`), optional health policy, description, tags (max 20), metadata (max 20 key/value pairs).
- Exactly one primary and one default are kept by service invariants. Disabling the last enabled destination and deleting the last destination are rejected (`422` policy violation). Deleting the default promotes the best remaining destination. Deleting a destination referenced by a rule/variant is rejected (`409 destination_in_use`).
- Destination `HealthCheckPolicyId` may reference an environment policy or a tenant-scoped policy accessible to the link tenant.
- L1 link create/update creates/updates the primary/default destination row (`Priority=0`, `Weight=100`) so old clients and new UI stay consistent.

## 4. Routing Decision Pipeline

1. **Link validity/access:** link enabled/window/quarantine/blocklist/access policy/rate limit/password/usage remain enforced first (L1/L2).
2. **Destination eligibility:** enabled, start/expiry window, non-empty valid target URL, and health eligibility when health-aware. Excluded destinations receive reasons (`destination_disabled`, `destination_not_started`, `destination_expired`, `destination_url_missing`, `health_unhealthy`, `health_unknown`, `health_disabled`, `health_stale`).
3. **Rules:** enabled rules ordered by `Priority` then `Id` (deterministic tie-break), schedule `StartUtc/EndUtc` checked; first matching rule whose target is eligible wins (`rule_match`). Disabled/out-of-schedule/non-matching/unavailable-target rules are traced and skipped. Rules always take precedence over experiments when they match.
4. **Experiment:** if a `Running` experiment exists, scheduled and in window, stable weighted assignment by `VisitorKey + experiment.Id + Salt` selects an eligible variant (`experiment_variant`); a `Completed` experiment with `WinnerVariantId` selects the winner if eligible (`experiment_winner`). Paused/Stopped/Draft/RolledBack experiments do not split; fall through to policy.
5. **Policy algorithm:** primary (non-fallback) eligible candidates ordered by `Priority` then `Id`.
6. **Fallback:** only if no primary candidate exists (or manual destination unavailable), eligible fallback destinations are considered in priority order (`fallback`).
7. **No destination:** fail closed with `no_destination`; proxy returns `503` branded error (FA/EN, RTL/LTR), `Cache-Control: no-store`. Never silently falls back to a disabled/unhealthy destination or redirects to an empty URL.

## 5. Algorithms

| Algorithm | Behavior | State |
| --- | --- | --- |
| `FirstMatch` / `Priority` | First eligible candidate by priority then id | Stateless |
| `TimeBased` | Priority ordering (time-window scheduling handled by eligibility/rules/schedule fields) | Stateless |
| `HealthAware` | Priority ordering with `HealthAware=true` enforced | Stateless |
| `Manual` | Selects `ManualDestinationId` if eligible; otherwise fallback/503 | Stateless |
| `RoundRobin` | Per-node rotation over eligible primary candidates | Per-node memory |
| `WeightedRandom` | Weighted random using node RNG state; zero total weight falls back to priority | Per-node memory |
| `WeightedRoundRobin` | Smooth weighted round robin per node | Per-node memory |
| `ConsistentHash` / `StableVisitor` | Weighted rendezvous hash over `VisitorKey`; deterministic across nodes/restarts | Stateless |
| `Percentage` | Hash bucket over `VisitorKey|linkId|percentage` using weight ranges; missing visitor key falls back to priority deterministically | Stateless |

- RoundRobin/WeightedRandom/WeightedRoundRobin counters are per-node in-memory (`InMemoryLinkRoutingSelectionState`), reset on process restart; documented behavior. Stable/ConsistentHash, Percentage and experiments are node-independent.
- Unknown algorithm values are rejected by Management API and normalized to priority fallback in the engine for defensive safety.

## 6. Context Inputs (Data Plane)

- `Country`: only when `Tara:Link:GeoIp:Enabled=true` using approved offline GeoIP; otherwise `null` (rules needing country do not match; fail-closed, no external lookup).
- `Language`: first `Accept-Language` value; `Device/Browser/OS`: existing deterministic UA classifier; `UserAgent`: raw UA string when allowed.
- `IpAddress`: connection IP (trusted proxy chain respected via existing policy), `TrustedNetwork`: CIDR match against `Tara:Link:Routing:TrustedNetworks`.
- `ReferrerDomain`: host of `Referer`; query params/headers dictionary (headers restricted to `Tara:Link:Routing:AllowedHeaders`/snapshot `AllowedHeaders`; default `x-tara-segment`, `x-tara-cohort`, `accept-language`).
- `VisitorKey`: existing daily HMAC-SHA256 visitor key (no new fingerprinting). Experiments and stable algorithms do not persist raw visitor identifiers.
- `UtcNow`, `CorrelationId` (`HttpContext.TraceIdentifier`), optional simulator `HealthOverrides`.

## 7. Health, Events and Traces

- Health-aware links exclude destinations with health policy unless status is `Healthy` (or `Degraded` when `RequireHealthy=false`); missing/stale state is treated as Unknown and excluded. Details: `DESTINATION_HEALTH_DESIGN.md`, `FAILOVER_STRATEGY.md`.
- Click events carry additive routing metadata (`DestinationId`, `RuleId`, `ExperimentId`, `VariantId`, `DecisionReason`, `PolicyVersion`, `CorrelationId`) and remain off the redirect hot path: the proxy enqueues to the existing bounded asynchronous analytics sink. No hot-path SQL write.
- Routing traces are query projections over ingested `LinkClickEvents` (`GET /link-routing/traces`); simulator writes nothing. Traces contain IDs/reason/version/resolution/outcome/correlation only, no query values, headers, UAs or secrets. `PolicyVersion` is the snapshot version used by the resolver.
- Routing history (`LinkRoutingHistory`) stores audited configuration changes (`destination_created`, `rule_updated`, `experiment_winner_selected`, `health_override`, etc.) + outbox events.

## 8. Concurrency, Validation and Security

- ETags/If-Match (`428` missing, `412` stale) on destination/rule/policy/experiment/health-policy updates and deletes; `DbUpdateConcurrencyException` mapped to `412`.
- Unique constraints/indexes for composite keys, experiment name per link, conversion idempotency key per environment.
- No dynamic code, no regex evaluation, no arbitrary expression parsing: only whitelisted field/operator AST. Rule AST depth/conditions bounded by configurable limits.
- Outbound health probes use connect-time validated IP pinning, allowlist-only private access, metadata/loopback blocking, bounded redirects/timeout/size/concurrency (see `DESTINATION_HEALTH_DESIGN.md`).
- All endpoints authorize with `links.routing.view`, `links.routing.manage`, `links.routing.publish`, or `links.analytics.view`; feature flags default off and gate every controller action (`404 link_feature_disabled`).

## 9. Performance and Failure Modes

- Engine is allocation-conscious pure C#; unit benchmark evaluates 20,000 rule+algorithm decisions well under budget (asserted in `LinkRoutingEngineTests`).
- Failure isolation: analytics ingestion failure never blocks redirects; health worker failure logs and retries; snapshot invalid/incomplete retains previous LKG version; no eligible destination returns `503`.
- Config flags:
  - Management: `Tara:Link:Routing:Enabled`, `Tara:Link:Routing:ExperimentsEnabled`, `Tara:Link:Routing:AllowedHeaders`, `Tara:Link:Routing:TrustedNetworks`, `Tara:Link:Routing:MaxRuleDepth`, `Tara:Link:Routing:MaxRuleConditions`, `Tara:Link:Health:Enabled`, `Tara:Link:Health:ProbeWorkerEnabled`, `Tara:Link:Health:MaxConcurrentProbes`, `Tara:Link:Health:WorkerIntervalSeconds`.
  - Proxy: `Tara:Link:Routing:Enabled`, `Tara:Link:Routing:TrustedNetworks`.

## 10. Related Documents

- `ROUTING_RULES_CATALOG.md`, `DESTINATION_HEALTH_DESIGN.md`, `FAILOVER_STRATEGY.md`, `AB_TESTING_DESIGN.md`, `PHASE_L3_REPORT.md`, `ADR/ADR-LINK-09-routing-experiments-health.md`, `ADR/ADR-LINK-14-l3-routing-implementation.md`.
