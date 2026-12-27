# E2E Test Report — TARA Link L1.1

> Date: 2026-12-27 (UTC)  
> Phase: L1.1 — MVP Hardening, Operational Validation & Release Readiness  
> Result: **PASS (3/3 Playwright tests, 0 failed, 0 skipped)**  
> Final run: `e2e-results.json` stats `expected=3`, `unexpected=0`, `flaky=0`, duration `102,893.817 ms` (~1.7 min)

## 1. Scope & Method

Real-browser E2E was required (not build-only). The final suite launches the actual built artifacts:

- `TARA.Management.API` (`bin/Release/net10.0/TARA.Management.API.dll`) on `127.0.0.1:5116` with InMemory database and isolated temp sandbox.
- `TARA.Proxy.Host` (`bin/Release/net10.0/TARA.Proxy.Host.dll`) on `127.0.0.1:80` with Link Resolver enabled.
- Real Console Vite server on `127.0.0.1:5173` (`node vite --host 127.0.0.1 --port 5173 --strictPort`).
- Destination server `scripts/e2e-link-destination-server.mjs` on `127.0.0.1:5099`.
- System Chrome `147.0.7727.139` via Playwright `channel: 'chrome'` (Playwright browser download returned HTTP 403 from CDN in this environment; system Chrome is the approved compatible workaround).
- Host resolver rule in `playwright.config.ts`: `go.example.test -> 127.0.0.1`, `dest.example.test -> 127.0.0.1`.

Command:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1E2E.ps1 -SkipBuild
```

Test file: `src/TARA.Console/e2e/link-l1.spec.ts`  
Config: `src/TARA.Console/playwright.config.ts`

## 2. Automated Scenarios

| # | Scenario | Key assertions | Result |
| --- | --- | --- | --- |
| 1 | L1 MVP browser flow: auth, domain verification, links, redirect, analytics, restore/purge | Sign-in, permission-aware nav, domain create + AdminApproval verify, category/tag create, auto slug + expiry, duplicate link, custom slug link, publish snapshot, real browser redirect to destination page, 404 error page, edit destination + republish, copy short URL to clipboard, disable -> publish -> 410 + error page, enable -> publish -> redirect, analytics ingestion visible via Management API, 21-link pagination + search, soft delete confirmation, only-deleted filter, restore, second delete, purge guard disabled until irreversible acknowledgement, purge removal, four UI states (fa/en × light/dark with RTL/LTR), 390×844 mobile overflow check, console/network diagnostics | PASS |
| 2 | Feature-flag disabled UI simulation | Intercepts `/api/v1/link-capabilities` with `enabled=false`; verifies Link navigation is absent after login; captures screenshot | PASS |
| 3 | Permission-based navigation + backend enforcement | Viewer login; Link nav present but create/settings hidden; `/links/list` visible; `/links/create` shows permission-denied state; backend `POST /links` as Viewer returns 403 | PASS |

Test describe block is `serial`; one worker. The feature-flag test uses route interception for the UI disabled state; backend flag-off behavior is covered separately by `LinkFeatureDisabledTests` in the .NET suite (Link endpoints return 404, capabilities returns `enabled=false`).

## 3. Redirect, Error & Direction Coverage

- Real redirect: `http://go.example.test/training` (through real Proxy Host + resolver) -> `http://dest.example.test:5099/landing?course=42`, then after edit/publish `?course=43`. Browser landed on the destination HTML and `TARA_LINK_DESTINATION_OK` was visible.
- Invalid slug: `http://go.example.test/does-not-exist-e2e` returned HTTP `404`, English error page (“Page not found”) with `html dir="ltr"`.
- Disabled link after publish: returned HTTP `410` with “This link is disabled” page; re-enabled + republished returned redirect again.
- Analytics: after real proxy redirects, Management API `link-analytics/summary` reported `clicksToday >= 1`.
- Purge confirmation: confirm button was disabled until “I understand this action is irreversible.” was checked; permission gating for Viewer was verified.
- URL/slug direction and UI direction: Persian renders `lang="fa" dir="rtl"`; English renders `lang="en" dir="ltr"`. Slug values remain lowercase ASCII URL-safe in both locales.
- Theme: dark/light state verified by `.v-application.v-theme--dark` / `html.v-theme--dark`.

## 4. Console, Network and Page Diagnostics

The browser test attaches listeners for `console` errors, `pageerror`, failed requests (excluding `ERR_ABORTED`), and HTTP `>= 500` responses. Final assertions require:

- `pageErrors == []`
- `serverErrors == []`
- `failedRequests == []`
- no unexpected console errors

Two intentional resource console errors were whitelisted because the test deliberately visits a missing link (`404`) and a disabled link (`410`). No unexpected console errors, page errors, failed requests or 5xx server errors occurred in the final run.

## 5. Screenshots (actual artifacts)

Generated under `artifacts/TARA-Link-E2E/screenshots/`:

| File | State |
| --- | --- |
| `01-dashboard-en-light.png` | Link dashboard, EN light |
| `02-domains-verified-en-light.png` | Verified short domain list, EN light |
| `03-link-detail-en-light.png` | Link detail, EN light |
| `04-destination-after-redirect.png` | Destination page after real redirect |
| `05-link-error-404.png` | Branded 404 error page |
| `06-analytics-en-light.png` | Click reports, EN light |
| `07-list-fa-light.png` | Links list, FA RTL light |
| `07-list-fa-dark.png` | Links list, FA RTL dark |
| `07-list-en-light.png` | Links list, EN LTR light |
| `07-list-en-dark.png` | Links list, EN LTR dark |
| `08-list-mobile-en-light.png` | Links list at 390×844, EN light |
| `09-feature-flag-disabled.png` | Simulated Link feature flag disabled |
| `10-viewer-list-en-light.png` | Viewer links list (no create/settings in nav) |

Other artifacts in `artifacts/TARA-Link-E2E/`: `e2e-results.json`, `management-api.log`, `proxy-host.log`, `console-vite.log`, `destination-server.log`, `publish-1.json`, `final-lkg/`.

## 6. Accessibility & Responsive Basics

Verified by assertions and screenshots:

- Document `lang` and `dir` for FA/EN.
- Form controls have labels/placeholders and explicit `data-testid` hooks; dialogs expose named action buttons; permission-denied alert is rendered as an alert.
- Mobile viewport `390×844`: Link page `<main>` and card have horizontal overflow `< 20px` (assertion passes; the existing Console shell has minor outer document overflow not caused by the Link page).
- Keyboard-only navigation, screen-reader announcement audit, and axe/WCAG automated scan were **not** executed in this phase and remain recommended before Production.

## 7. Defects Found and Fixed During E2E

- Link edit `If-Match` failure: DTO ETag serialized as `eTag` while Console read `etag`; fixed with `[property: JsonPropertyName("etag")]` in Link contracts.
- Navigation menu group was built using route paths that did not resolve under the Console router; changed to named routes.
- i18n compilation errors from unescaped `@` and `{**catch-all}` tokens in locale files; escaped/rewritten.
- Snapshot LKG atomic write could fail with `UnauthorizedAccessException` while Proxy watched/read the file; added retry-capable `AtomicFile` and reader share modes.
- Missing `Tara:Analytics:ProxyBaseUri` config in the E2E temp sandbox caused `/analytics/summary` 503; configured in isolated test sandbox only.

## 8. Limitations

- Runs on loopback with HTTP and host-resolver rules, not real DNS/TLS/WAN/VIP.
- Production Console build is tested separately (`npm run build`); E2E uses Vite dev server for the Console UI.
- No visual regression baseline or automated WCAG axe audit yet.
