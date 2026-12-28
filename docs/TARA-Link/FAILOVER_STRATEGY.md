# Failover Strategy (L3)

## 1. Principles

- **Fail closed:** if no eligible destination remains, redirect fails with `503 Service Unavailable` and branded FA/EN error page (`no_destination`, `Cache-Control: no-store`); never redirect to disabled, expired, unhealthy, unknown or invalid destinations.
- **Fallback only on failover:** `IsFallback` destinations are excluded from normal primary selection and are considered only when no primary candidate is eligible (or manual destination unavailable).
- **Same eligibility for fallback:** fallback destinations must pass enabled/schedule/URL/health checks exactly like primaries; an unhealthy fallback yields `503`.
- **No hot-path dependency:** decisions are computed from the in-memory immutable snapshot; health state is embedded/bounded by `ValidForSeconds`; no SQL/Redis/RabbitMQ/LLM call occurs in redirect hot path.
- **No silent config corruption:** invalid routing snapshot is rejected by Management publish validation; Data Plane keeps previous LKG.

## 2. Eligibility Order

For a link with routing configured:

1. Link-level guards (L1/L2): method/GET/POST, enabled, start/expiry, quarantine exclusion, blocklist, access policy (CIDR/device/browser/OS/country/bot; GeoIP fail-closed), rate limit, password grant, usage limits/confirmation.
2. Destination eligibility:
   - `IsEnabled=false` → `destination_disabled`.
   - `ValidFromUtc` in future → `destination_not_started`.
   - `ValidUntilUtc` past → `destination_expired`.
   - Missing/invalid URL → `destination_url_missing`.
   - Health-aware link + destination has health policy: state missing/Unknown → `health_unknown`; stale (older than `ValidForSeconds`) → `health_stale`; `Disabled` → `health_disabled`; `Unhealthy` → `health_unhealthy`; `Degraded` with `RequireHealthy=true` excluded (reason from health eligibility).
3. Rules (priority/id order) match and target an eligible destination → `rule_match`.
4. Active experiment: `Running` (in schedule) or `Completed` with winner → eligible variant destination.
5. Primary destination selection by policy algorithm among eligible non-fallback destinations.
6. No primary candidate → fallback candidates ordered by priority/id → `fallback` decision reason.
7. Still none → `no_destination` / `503`.

## 3. Failover Scenarios

| Scenario | Primary A | Primary B | Fallback F | Result |
| --- | --- | --- | --- | --- |
| Normal | Healthy | Healthy | Healthy | Policy picks A or B |
| Primary unhealthy | Unhealthy | Healthy | Healthy | B (failover, no fallback used) |
| All primaries unhealthy | Unhealthy | Unhealthy | Healthy | F (`fallback`) |
| Primary unhealthy, fallback unhealthy | Unhealthy | Unhealthy | Unhealthy | `503 no_destination` |
| Primary stale health (no fresh probe) | Stale | Healthy | Healthy | B (`health_stale` exclusion for A) |
| Health-aware off | Unhealthy | Healthy | Healthy | Policy ignores health (A by priority); health status still visible in simulator/telemetry |
| Manual target unavailable | — | — | Healthy | F if eligible else `503 manual_destination_unavailable` |
| Quarantined link | — | — | — | Link excluded from snapshot / next publish; resolver returns link status policy (not routed) |

- Note: snapshots carry health state captured at publish; changing health status in Management becomes effective in resolver on next snapshot publish (LKG/rollback semantics preserved). Manual probe/override updates state/history immediately in Management and simulator; publish required for Data Plane.
- Degraded behavior: `Degraded` destinations are routed only when link policy `RequireHealthy=false`; when true they are excluded just like Unhealthy.
- Recovery: destination returns to routing eligibility once probe succeeds `RecoveryThreshold` times (or manual override to Healthy) and a snapshot reflects the new state; cooldown only delays probes.

## 4. Error and Observability

- Proxy metrics: `tara_link_routing_decisions_total{reason,algorithm}`, `tara_link_no_destination_total{fallback_reason}`, existing error/redirect metrics.
- Click event/outcome for failed decision: outcome `NoDestination`, result category `routing`, routing metadata includes destination/rule/experiment/reason/policy version for traces; no destination URL or secrets stored in trace metadata.
- Error page includes HTTP status and generic FA/EN message only; no internal IDs or stack traces.
- Simulator exposes full eligibility (`DestinationDecisions` with exclusion reasons) so operators can pre-validate failover before publish.

## 5. Tests

- Unit (`LinkRoutingEngineTests`): priority/eligibility, schedule windows, health failover, fallback only on failover, all unhealthy => none/503 reason, stale/unknown/stale exclusion, degraded requireHealthy behavior, manual unavailable fallback, disabled raw destination fallback.
- API (`LinkL3ApiTests`): validate endpoint compiles rules/destinations; health override/history/probe disabled rejection; simulator zero side effects.
- Proxy (`LinkL3ResolverProxyTests`): health-aware failover to healthy secondary, fallback selection, all-unhealthy `503` EN/FA branded page, access policy before routing, usage confirmation redirects to routed destination, rule/experiment/stable decisions.
- E2E (`link-l3.spec.ts`): simulator matched/unmatched, experiment lifecycle, health override, publish + real proxy redirect for rule/winner, trace ingestion/history.

## 6. Residual Risks / Pending

- Real multi-node snapshot propagation timing, real external/downstream health probe lab, TLS/HTTP2 edge cases, and staging failover drill remain Pending under `LINK-OPS` staging validation. No such item is claimed passed.
