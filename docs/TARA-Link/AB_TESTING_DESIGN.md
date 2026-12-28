# A/B Testing Design (L3)

## 1. Goals

- Split traffic between destination variants deterministically per visitor using stable hashing without introducing new fingerprinting or storing raw visitor identity.
- Provide honest analytics: redirect/error/unknown metrics and conversion metrics are shown only when valid events exist; missing conversions are explicitly `Not Available` (no fabricated conversion rates or winner claims).
- Manual winner selection after pause/stop; rollback always available; at most one running experiment per link.

## 2. Data Model

- `link_experiments` (EF entity `LinkExperimentRecord`): environment, tenant, link, name (unique per link), description, status (`Draft|Running|Paused|Stopped|Completed|RolledBack`), metric (default `Redirects`), start/end UTC, winner variant ID, server-generated random salt (crypto RNG hex), audit timestamps, ETag/rowversion.
- `link_experiment_variants` (`LinkExperimentVariantRecord`): experiment, name, destination ID (must belong to link), weight `1..1,000,000`, `IsControl` (exactly one), `IsEnabled`.
- `link_conversion_events` (`LinkConversionEventRecord`): environment, tenant, link, experiment, variant, event name, visitor key hash (SHA-256, never raw), optional value (≤256), optional idempotency key (unique per environment), occurred/received UTC.
- `links.ClickEvents` adds `ExperimentId`, `VariantId` metadata for redirect/error events ingested asynchronously from Proxy; no SQL on hot path.

## 3. Lifecycle

```text
Draft --start--> Running --pause--> Paused --resume--> Running
  |                 |                 |                 |
  |                 +----- stop -----> Stopped <-------+
  |                 |                 |
  +--- winner? no   +-- rollback --> RolledBack (clears winner)
```

- `Draft`: editable, deletable (`DELETE` Draft only, If-Match required). Starting requires ≥2 enabled variants, weights valid, end date not passed, and no other Running experiment for link; incompatible => `409 experiment_already_running` / validation `400`.
- `Running`: only one running per link enforced; not editable; cannot select winner (`409 experiment_running`); cannot delete.
- `Paused`/`Stopped`: editable (Paused only per current rule: Draft/Paused editable); conversions still accepted until rollback/final? Conversions blocked only for Draft/RolledBack; winner selection allowed from Paused/Stopped/Completed? Winner allowed after pause/stop (Draft/Running/RolledBack rejected), enables one variant and marks `Completed`, sets `WinnerVariantId`.
- `RolledBack`: clears winner, refuses conversions (`409 experiment_inactive`), traffic returns to normal policy/rules after next publish.
- Each transition is audited in `LinkRoutingHistory` (`experiment_started`, `experiment_paused`, `experiment_winner_selected`, etc.) and outbox `tara.link.routing.experiment_*`.

## 4. Assignment

- Running experiment: `SelectWeightedByHash(variants, VisitorKey, $"{experiment.Salt}:{experiment.Id:N}")` — SHA-256 over `salt|experimentId|visitorKey` mapped to weighted buckets. Same visitor key gets same variant across requests and nodes; changing weights/salt reassigns deterministically.
- Only enabled weighted variants whose destination is eligible (enabled/schedule/health per link policy) participate. If no eligible variant assignment, the engine falls through to policy (does not force an unhealthy destination) and records reason.
- Missing VisitorKey (rare proxy contexts without IP/UA, or simulator deterministic key) uses deterministic fallback semantics defined by algorithm; experiment with missing key falls through safely (no random assignment on hot path).
- Completed experiment: winner variant destination used when eligible (`experiment_winner`); otherwise normal rules/policy.
- Paused/Stopped/Draft/RolledBack: experiment does not affect routing (rules/policy apply).
- Rules take precedence over experiments in the decision pipeline (a matching rule wins before experiment evaluation).

## 5. Conversions and Attribution

- Endpoint `POST /environments/{env}/links/{linkId}/experiments/{experimentId}/conversions` (`links.update`/write; experiment feature required):
  - Body `eventName` required 1..128; `visitorKey` required for attribution; optional `variantId`, `value` ≤256, `idempotencyKey` ≤128.
  - If idempotency key already exists in environment: replay returns existing event with `Duplicate=true` and `200`; reuse with different link/experiment => `409 conversion_idempotency_conflict`.
  - Visitor key must map by stable hash to the experiment's assigned variant. If `variantId` supplied it must match assignment and belong to experiment else `400`.
  - Stores only SHA-256 visitor hash; no raw visitor key persisted or returned.
  - Draft/RolledBack => `409 experiment_inactive`.
  - Concurrent duplicate with same idempotency key handled via unique index + re-read (duplicate flag).
- Conversion values optional; analytics reports `conversions` counts summed per variant only when ≥1 valid conversion event exists in the queried window.

## 6. Analytics Honesty Rules

`GET .../experiments/{experimentId}/analytics?fromUtc&toUtc` (`links.analytics.view`; default last 30 days):

- `ConversionAvailable = conversions.Count > 0`; otherwise `ConversionNote = "Not Available — no valid conversion events recorded"` and conversion counts are not presented as rates. UI displays `Conversions: Not Available` chip and `Not Available` per variant.
- Redirect counts use success outcomes (`Redirected`, `UsageConsumed`); errors = non-success events; unique visitors approximate distinct VisitorKeys present in events (not persisted raw); observed traffic % = variant redirects / total redirects.
- Dimensions: by device, country, day (using existing ClickEvent dimensions).
- No statistical significance or automatic winner claim is generated; winner selection is explicit operator action.

## 7. UI and API

- Pages: `/links/experiments` — list, create/edit variants/weights/control/destinations, lifecycle actions, analytics panel, conversion form, winner selection, rollback, delete draft.
- API endpoints under `/links/{linkId}/experiments`: list/create, get/update/delete (ETag), `POST /{id}/{start|pause|resume|stop|rollback}`, `POST /{id}/winner`, `GET /{id}/analytics`, `POST /{id}/conversions`.
- Feature flags: `Tara:Link:Routing:Enabled` + `Tara:Link:Routing:ExperimentsEnabled`; permission `links.routing.manage` for mutations/winner/transitions, `links.analytics.view` for analytics, `links.routing.view` for reads.
- Compiled experiment appears in snapshot only when `Running` or `Completed` with winner (Draft/Paused/Stopped/RolledBack excluded).

## 8. Tests / Evidence

- Unit `LinkRoutingEngineTests.Experiments_assign_stably_reject_when_paused_and_honor_winner_and_schedule` (stable assignment, 50/50 split bounds, paused/not-yet-started/winner/rollback semantics).
- API `LinkL3ApiTests.Experiments_lifecycle_analytics_conversions_and_guards` (validation duplicates, one running, edit/winner guards, Not Available analytics, conversion idempotency/attribution mismatch, pause→winner→Completed, rollback clears winner/blocks conversions, delete draft ETag).
- Proxy `LinkL3ResolverProxyTests.Experiment_splits_stably_and_never_uses_non_variant_destinations_while_running`.
- E2E `link-l3.spec.ts` real UI experiment lifecycle + conversion analytics + proxy resolver after publish.
- Real high-volume statistical validation and staging analytics pipeline verification remain Pending operational evidence.
