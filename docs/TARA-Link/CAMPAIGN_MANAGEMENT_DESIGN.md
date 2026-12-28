# Campaign Management and UTM Design - TARA Link L4

> Status: Implemented, Automatically Tested, Locally Validated (E2E). Staging/Production not claimed.

## 1. Scope

Campaigns group links for UTM standardization, lifecycle state, and conversion-aware analytics. UTM builder previews/applies parameters to destination URLs only; redirect behavior and snapshots remain on the existing immutable snapshot pipeline (links changes require publish per existing workflow).

## 2. Data Model

`LinkCampaigns` (`LinkCampaignRecord`):
- `Id`, `EnvironmentId`, `TenantId`, optional `ApplicationId`
- `Name` (1-128, unique per environment/tenant scope as implemented), `Description`
- `Owner` (defaults to actor when omitted)
- `Status`: `Draft`, `Scheduled`, `Active`, `Paused`, `Completed`, `Archived`
- `StartUtc`, `EndUtc` (UTC)
- `TagsJson`, `GoalsJson`, `DefaultUtmJson` (source/medium/campaign/term/content + override flag)
- Audit fields + `RowVersion` ETag.

Links receive additive `CampaignId` (nullable). Attaching a link sets `LinkRecord.CampaignId`; detaching clears it. Campaign links list returns `LinkCampaignLinkDto` (`LinkId`, `Title`, `ShortUrl`, `ValidUntilUtc`, `Status`).

## 3. Lifecycle State Machine

Transitions via `POST /link-campaigns/{id}/{change}` with `If-Match`:
- `schedule`: Draft/Paused with future `StartUtc` -> Scheduled
- `activate`: Draft/Scheduled/Paused; rejects past `EndUtc` or future `StartUtc` -> Active
- `pause`: Active/Scheduled -> Paused
- `complete`: Active/Paused/Scheduled -> Completed
- `archive`: Completed/Paused/Draft -> Archived
- Invalid transitions return `409` `invalid_campaign_transition`; archived campaigns are not editable.
- Duplicate creates a Draft copy with default UTM/tags/goals.
- Events published: `tara.link.campaign.created`, `duplicated`, `status_changed`, `started` (on Active), `ended` (on Completed), `links_attached`.
- Start/end validation exists; automated background auto-start/stop of campaigns at scheduled times is **not** implemented as a scheduler in L4 (status transitions are API-driven). Scheduled report/automation workers do not change campaign status automatically.

## 4. UTM Builder

`POST /link-campaigns/utm/preview` (requires CampaignsManage + feature) with `baseUrl`, `utm` (`source`, `medium`, `campaign`, `term`, `content`, `override`), optional `existingQuery` map, `preserveExisting`:
- Normalizes/builds a URL with deterministic parameter ordering/encoding; preserves unrelated existing query parameters when `preserveExisting=true`.
- Reports `appliedParameters` and `conflictingParameters`; `override=true` permits replacing existing UTM values.
- Rejects invalid/non-http(s) base URLs and unsupported parameter shapes; no personal data validation beyond size/normalization - documentation warns not to put sensitive data in UTM parameters.
- `ApplyDefaultUtmAsync` (`POST /{id}/utm/apply`) applies campaign defaults to attached links (preserving existing UTM unless `override`); `AttachLinksAsync` can apply defaults immediately (`applyDefaultUtm=true`). Returning `LinkCampaignUtmApplyResultDto { updated }`.

## 5. Analytics

`GET /link-campaigns/{id}/analytics?fromUtc=&toUtc=` returns `LinkCampaignAnalyticsDto`:
- Total clicks, valid redirects, errors, approx. unique visitors, human/bot clicks, total/active/expired links.
- `ConversionAvailable`, `ConversionNote`, `Conversions`, `ConversionRatePercent`.
- Breakdowns by device, referrer, UTM source/medium/campaign, country, link, variant.
- Honesty rule: when no valid conversion events exist, `ConversionAvailable=false`, `ConversionRatePercent=null`; UI displays `Not Available` and an explanatory note. When conversion events exist but there are no valid redirects in the window, rate remains `null` (`Not Available`) rather than fabricating a percentage. Automated/E2E tests assert this.
- Analytics reads `LinkDailyStatistics`/`LinkClickEvents`/`LinkGoalConversions` scoped by environment/tenant.

## 6. Permissions, Flags, Isolation

- Endpoints require `links.campaigns.manage` (added to permission catalog and policies). Read-only users do not see campaign pages/actions (`LinkCapabilities.feature('campaigns')` + permission).
- Flags: `Tara:Link:Enterprise:Enabled` + `Tara:Link:Enterprise:CampaignsEnabled`.
- Tenant-scoped users only list/read/write campaigns in their tenant; cross-tenant link attach is rejected (`403`); analytics apply tenant scoping.
- UI pages: `/links/campaigns` (list/create/edit/status actions/duplicate), `/links/campaigns/{id}` (details, attach/detach, apply UTM, analytics), `/links/utm-builder`.

## 7. Limitations / Pending

- No campaign auto-transition scheduler by clock (manual/API transitions; automation worker covers links lifecycle, not campaign schedule).
- Campaign share links/public landing pages are not part of L4.
- External channel delivery/campaign publishing to ad platforms is not implemented (no external-system changes).
