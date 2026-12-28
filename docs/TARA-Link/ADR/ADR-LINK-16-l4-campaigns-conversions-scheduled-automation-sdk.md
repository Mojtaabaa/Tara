# ADR-LINK-16: L4 Campaigns, Conversions, Scheduled Reports, Automation and SDK Surface

- **Status:** Accepted (implemented at L4 local development scope, 2026-12-28)
- **Extends:** `ADR-LINK-11-events-webhooks-integrations.md`, `ADR-LINK-08-api-conventions-feature-flag.md`

## Context

L4 additionally required campaign/UTM management, conversion tracking separate from L3 experiment conversions, scheduled reports (including CSV/XLSX), lifecycle automation, developer docs and .NET/TypeScript SDKs, all on the existing data/analytics/export/notification architecture without new packages.

## Decisions

1. **Campaign lifecycle API-driven.** `LinkCampaignRecord` with Draft/Scheduled/Active/Paused/Completed/Archived transitions validated by service (ETag/If-Match), default UTM parameters, link attach/detach via additive `Link.CampaignId`/`ApplicationId`/`Owner`. Campaign start/end auto-transition is not scheduled in L4.
2. **UTM builder deterministic preview.** `POST /link-campaigns/utm/preview` computes normalized URL with applied/conflicting parameters and existing-query preservation; apply default UTM updates attached link query policy; no redirect hot-path logic added.
3. **Goal conversions separate from experiment conversions.** New `LinkGoalConversions` table with link/campaign/experiment/variant attribution, `last_click`/`first_click`, 30-day default attribution window, late flag, external-conversion-id/idempotency-key idempotency, visitor-key SHA-256 only, per-visitor hourly anti-abuse cap. Analytics reports `ConversionAvailable=false`/null rate (`Not Available`) when valid conversions/denominator are absent.
4. **Scheduled reports reuse existing export/notification pipelines.** `LinkScheduledReportService` supports Daily/Weekly/Monthly/Custom frequencies, timezone validation, Environment/Tenant/Campaign scopes, CSV/XLSX, DownloadOnly/Rasa channels, runs/downloads, ETags. Non-campaign scopes reuse `LinkAnalyticsExportService`; campaign scope reuses campaign report rows + CSV/XLSX with spreadsheet cell sanitization; Rasa channel enqueues notifications through the notification port/test double. Run content stored in DB; retention/cleanup Pending.
5. **Lifecycle automation is conservative and config-gated.** `LinkAutomationService` disables expired links, emits expiring events once per link/hour via inbox claim, optionally archives after configured days, detects policy violations and optionally quarantines, identifies inactive links (report-only) and never auto-purges. Runs from hosted worker and admin endpoint. Effective policy merge mirrors the stricter environment/tenant merge.
6. **SDKs without new dependencies.** `.NET 10` SDK `TARA.Link.Client` added to solution uses only existing `Microsoft.Extensions.DependencyInjection.Abstractions`; provides typed core methods, DI registration, API key/bearer providers, ETag/idempotency headers, ProblemDetails mapping (`TaraLinkApiException`), safe retries only (GET or idempotent writes with `Idempotency-Key`). TypeScript SDK `sdk/tara-link-js` has zero npm dependencies, global `fetch`, AbortSignal, ProblemDetails mapping, same safe retry policy, server-side-only warning. Neither package is published; TS dist/node_modules ignored.
7. **Components/UI and docs.** L4 Vue/Vuetify pages use shared `composables/useLinkL4.ts`, capability/permission-aware navigation, EN/FA locales with RTL/LTR, dark/light, responsive table wrappers, and explicit disabled/forbidden/read-only states. Developer docs page surfaces quick start/auth/scopes/signature/SDK/event catalog from `/link-enterprise/info`.

## Consequences

- Campaign/conversion/report features deliver enterprise workflows without changing the resolver hot path or L3 experiment semantics.
- Honest analytics and test-double semantics are preserved in DTOs/UI/E2E.
- Limitations: campaign clock transitions, report run retention/object storage, multi-node automation/delivery duplicates, strict DB uniqueness for conversion idempotency, and real external RASA/report delivery validation remain Pending operational/staging work.
