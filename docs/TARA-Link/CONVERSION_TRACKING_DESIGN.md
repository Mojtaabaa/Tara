# Conversion Tracking Design - TARA Link L4

> Status: Implemented, Automatically Tested, Locally Validated (E2E). Staging/Production not claimed.

## 1. Purpose and Separation from L3 Experiments

L3 introduced experiment conversions (`LinkExperimentConversions`) for A/B variant metrics. L4 adds goal conversions (`LinkGoalConversions`) for campaign/business outcomes with attribution to link, campaign and (when derivable from click events) experiment/variant. The two tables are intentionally separate; L4 analytics does not silently alter L3 experiment results.

## 2. Data Model

`LinkGoalConversions` (`LinkGoalConversionRecord`):
- `Id`, `EnvironmentId`, `TenantId`
- `LinkId`, `CampaignId`, `ExperimentId`, `VariantId` (all nullable; at least one of link/campaign required by API)
- `GoalType` (1-64 chars), `Value` (optional, <=256 chars; stored as string, no currency semantics imposed)
- `VisitorKeyHash` (SHA-256 of provided visitor key; raw visitor key not stored), `ExternalConversionId` (optional, unique per environment in practice enforced by query), `IdempotencyKey` (optional)
- `AttributionModel` (`last_click` default or `first_click`)
- `IsLate` (true when `OccurredUtc` is older than the attribution window cutoff at receipt)
- `AttributedClickEventId` (nullable click event used for attribution)
- `OccurredUtc`, `ReceivedUtc`.

## 3. Recording API

`POST /api/v1/environments/{environmentId}/link-conversions`
- Requires `links.update` permission, feature `ConversionsEnabled` + master `Enterprise:Enabled`.
- Request: `goalType`, `visitorKey`, optional `linkId`, `campaignId`, `externalConversionId`, `value`, `occurredUtc`, `attributionModel` (`last_click`/`first_click`), `attributionWindowDays` (1-90, default config `Tara:Link:Conversions:AttributionWindowDays=30`), `idempotencyKey`.
- Validation: non-empty goal/visitor; control chars/size limits; future `OccurredUtc` beyond 5 minutes rejected; link/campaign must be accessible and within scope; link+campaign tenant mismatch rejected; link or campaign required.
- Idempotency:
  - `externalConversionId` (unique within environment): if existing conversion has same link/campaign returns existing DTO with `200 OK`; if reused for a different link/campaign returns `409 conversion_idempotency_conflict`.
  - `idempotencyKey` unique within environment: replay returns existing DTO with `200 OK`.
  - New conversion returns `201 Created`.
- Anti-abuse: per-visitor SHA-256 hourly conversion cap (`MaxPerVisitorPerHour`, default 60) returns `429`/quota exception (`conversion_visitor_rate`).
- Attribution:
  - Searches `LinkClickEvents` for the visitor within `[occurred - windowDays, occurred]`; matches raw visitor key or its SHA-256 hash (event storage convention) and link/campaign constraints.
  - `last_click` picks the latest click; `first_click` picks the earliest. If no click is found, conversion is still recorded with `AttributedClickEventId=null` and `attributed=false`.
  - If link/campaign omitted, derives from attributed click/link where possible.
  - `ExperimentId`/`VariantId` are copied from attributed click when present.

## 4. Listing API

`GET /link-conversions?linkId=&campaignId=&page=&pageSize=` requires `links.analytics.view`; returns `IReadOnlyList<LinkGoalConversionDto>` scoped by environment/tenant, ordered by `OccurredUtc` desc. Pagination clamps 1-100.

## 5. Campaign/Enterprise Analytics

- `GET /link-campaigns/{id}/analytics` computes conversions within range and returns `ConversionAvailable`, `ConversionNote`, `Conversions`, `ConversionRatePercent`.
- Machine-readable DTO uses `null` rate when unavailable; UI renders `Not Available`.
- Enterprise dashboard exposes `GoalConversionsLast30d`.
- Conversion event `tara.link.conversion.recorded` published to outbox with redacted/summary payload (`conversionId`, `campaignId`, `linkId`, `goalType`, `attributed`, `isLate`); no visitor key/hash in event data.

## 6. Privacy and Security

- Raw visitor key is never persisted; only SHA-256 hash is stored and compared.
- No PII required: `value` should not contain personal data; documentation warns about UTM/value data minimization.
- Tenant/environment isolation and permission checks apply to record/list/analytics; cross-tenant link/campaign mismatch rejected.
- Idempotency checks are query-based (no unique index guarantee at DB level for all fields in L4); concurrent duplicate requests could race - multi-node/strict DB constraint is an operational follow-up. Tests cover sequential idempotency.

## 7. Feature Flags and UI

`Tara:Link:Enterprise:Enabled` + `ConversionsEnabled`. UI `/links/conversions` shows record form (only with `links.update`) and list/filter; disabled/forbidden states are explicit. Screenshots and E2E validate recording, dedupe, list and campaign rollup.
