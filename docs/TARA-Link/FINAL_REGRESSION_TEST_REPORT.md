# Final Browser E2E Regression Report - TARA Link RC (RC-05)

> Date: 2026-12-28
> Harness: real Chrome channel (`@playwright/test`), real local Management API (in-memory DB), real Proxy Host, real Vite console, destination server; combined run of all L1-L4 specs sharing one harness/database. Screenshots/artifacts under ignored `artifacts/TARA-Link-E2E/`.

## 1. E2E Isolation Fix

Baseline L4 report recorded combined-run failure in L3 UI admin flow: `[data-testid="health-row-Primary"]` resolved to 35 rows because L1/L2 specs left links with a destination named `Primary` in shared in-memory DB. Root cause: L3 spec assumed only its seeded link; health page testid is `health-row-<destinationName>` (also repeated `health-status-Primary`).

Fix in `src/TARA.Console/e2e/link-l3.spec.ts` (RC-05):
- Scoped row locator: `page.locator('[data-testid="health-row-Primary"]').filter({ hasText: linkTitle })` where `linkTitle = 'L3 Smart Link'`.
- Status assertions scoped inside that row: `primaryHealthRow.locator('[data-testid="health-status-Primary"]')`.
- No test skipped, no assertion removed, no artificial timeout, no "pick first element" workaround; other specs untouched. Combined shared-DB run now deterministic.

## 2. Actual Combined Run Result

Command: `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Run-TaraLinkL1E2E.ps1 -SkipBuild` (combined all specs, single worker, real Chrome)

**Result: 10 passed / 0 failed (5.8m)** — full suite covered:

| # | Spec / Test | Result |
| --- | --- | --- |
| 1 | L1 MVP browser flow: auth, domain verification, links, redirect, analytics, restore/purge | PASS |
| 2 | L1 feature flag disables Link API/navigation in simulated disabled environment | PASS |
| 3 | L1 permission-based navigation hides create / backend rejects viewer mutations | PASS |
| 4 | L2 UI: secure settings, moderation, QR designer/downloads | PASS |
| 5 | L2 browser resolver: password, single/limited use, schedule, policy, quarantine/release | PASS |
| 6 | L2 UI: bulk import/export, analytics exports, policies, permissions/locales | PASS |
| 7 | L3 UI admin flow + browser resolver: destinations, rules, simulator, experiments, health, history, trace | PASS |
| 8 | L3 UI permissions, locale/RTL, theme, responsive checks | PASS |
| 9 | L4 admin flow: dashboard, policies, quotas, apps/ownership, consumers, webhooks, notifications, campaigns, UTM, conversions, reports, docs | PASS |
| 10 | L4 permissions, tenant isolation, locale/RTL, theme, mobile checks | PASS |

This supersedes the baseline exploratory combined run failure; standalone suite evidence from L4 remains consistent (L1 3/3, L2 3/3, L3 2/2, L4 2/2).

## 3. Workflow Coverage

- **L1**: domain creation/DNS admin approval, link create/edit/duplicate/restore/purge, publish snapshot, redirect through Proxy, analytics visibility, feature-disabled environment API/UI, viewer mutation rejection.
- **L2**: password/single-use/limited-use rules atomic behavior, QR designer/download, bulk import/export, advanced analytics exports, security policies, moderation/quarantine/release, permission/locale checks.
- **L3**: multi-destination CRUD, rule builder (validation error + create), simulator matched/unmatched, experiment lifecycle/honest `Not Available` analytics/conversion/pause/winner, health override/history/policy, publish/rollback propagation, real proxy redirect with query, trace ingestion/history, config history.
- **L4**: dashboard KPIs/quota table, policy create/edit, quotas, applications/ownership/filter, API consumer create/secret-once/rotate (old key 401/new key 200)/usage, webhook loopback receiver private-host allowlist + independent HMAC verification + real outbox event delivery + delivery detail, notification rule/history `Simulated`/`rasa-testdouble` (no `Sent`), campaign create/details/attach/honest pre-conversion state, UTM builder preserving query/conflicts, conversion record/idempotency duplicate 200 single row/campaign count, scheduled report create/run/CSV download, developer docs event catalog, automation run; viewer read-only/forbidden; tenant API 403/no admin data; EN/FA RTL/LTR/light/dark + mobile overflow checks; console/page/server/network diagnostics clean (filtered expected 4xx/docs noise).

## 4. UI Quality / Accessibility

- Verified FA/EN, RTL/LTR (`dir` attribute assertions), dark/light themes, mobile 390px no main/card overflow, permission-aware controls, loading/empty/error states via page data-testids and screenshots (ignored artifacts/screenshots).
- Automated accessibility audit tooling (axe etc.) was not available/added without package approval; keyboard/screen-reader/axe audit remains Pending (documented limitation). No claim of WCAG certification.

## 5. Skipped/Remaining

- No Playwright tests skipped. Artifacts (JSON/HTML reports, screenshots, logs) ignored; no secrets in test screenshots (dev/test data only, one-time secrets are test values displayed only in local screenshots; artifacts not committed).
- Real external integrations (RASA/RabbitMQ/external webhook) not part of browser local harness; loopback only as documented.
