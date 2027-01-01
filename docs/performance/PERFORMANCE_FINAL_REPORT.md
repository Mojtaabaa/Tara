# TARA Console Performance — Final Report

- Date: 2027-01-01
- Branch: `feature/tara-link-release-candidate` (HEAD `362bc0a`, uncommitted working tree)
- Mission: comprehensive performance and UX optimization of the TARA web console, preserving architecture/APIs/business logic/RBAC/tenant isolation/RTL-LTR/fa-en/Jalali-Gregorian behavior and offline/on-premise operation.

## Executive summary

Low-risk optimizations were applied across build assets, PWA delivery, API request lifecycle, dashboard loading, polling, and static caching. The largest measured wins were:

1. **Main stylesheet reduced 73.1%** (1,822,362 -> 489,317 bytes raw; gzip 314,685 -> 69,739 bytes) by emitting only referenced Remix icons.
2. **PWA precache reduced 81.2%** (19,086.34 -> 3,588.93 KiB) by removing ~14.47 MB of guide screenshots from app-shell precache and caching them on demand.
3. **Core initial shell gzip reduced 46.9%** (529,233 -> 281,255 bytes).
4. **Analytics route shell reduced 97.9%** (533,045 -> 11,316 bytes) by lazy-loading charting.
5. **Unused layout chunk removed** (NavSearchBar/Shepherd 55,914 bytes eliminated).
6. **Request lifecycle hardened** (timeout, correlation ID, safe GET dedupe, opt-in GET retry/backoff, abortable page loads, partial dashboard failure handling, visibility-aware adaptive polling, timer cleanup).
7. **IIS cache policy added** for immutable assets and no-cache update entry files.

No backend schema/API changes, no new runtime packages/CDNs, and no Production deployment were performed.

## Measured results (actual, not estimated)

Baseline is the retained pre-performance package `TARA-Site-Update-v0.3.9.1-20261231-152803.zip` (package-verified scope). After is the final production build in `src/TARA.Console/dist`.

| Metric | Baseline | After | Delta |
| --- | ---: | ---: | ---: |
| `icons.css` | 1,437,881 bytes | 78,056 bytes | -1,359,825 (-94.6%) |
| Main CSS raw | 1,822,362 bytes | 489,317 bytes | -1,333,045 (-73.1%) |
| Main CSS gzip | 314,685 bytes | 69,739 bytes | -244,946 (-77.8%) |
| Main JS raw | 639,331 bytes | 630,829 bytes | -8,502 (-1.3%) |
| Main JS gzip | 213,190 bytes | 210,162 bytes | -3,028 (-1.4%) |
| Core initial shell gzip | 529,233 bytes | 281,255 bytes | -247,978 (-46.9%) |
| `assets/*.js` total | 2,103,570 bytes | 2,032,299 bytes | -71,271 (-3.4%) |
| `assets/*.css` total | 1,925,581 bytes | 590,606 bytes | -1,334,975 (-69.3%) |
| `TARA.Console` non-`.gz` total | 19,858,758 bytes | 18,458,429 bytes | -1,400,329 (-7.1%) |
| Analytics route initial chunk | 533,045 bytes | 11,316 bytes | -521,729 (-97.9%) |
| Charting chunk | included in route | 523,413 bytes lazy (`vue3-apexcharts`) | loaded only when chart renders |
| PWA precache | 258 entries / 19,086.34 KiB | 229 entries / 3,588.93 KiB | -15,497.41 KiB (-81.2%) |
| Guide images in precache | ~14.47 MB | 0 (runtime CacheFirst) | removed from initial download |
| Unused layout chunk | 55,914 bytes | 0 | removed |

Intermediate measurement after icon optimization only: `icons.css` 78,056 bytes, main CSS 489,190 bytes, precache 258 entries / 17,784.41 KiB. Final build adds PWA guide exclusion and layout glob exclusion: precache 229 / 3,588.93 KiB.

## What changed

- **Assets:** source-scanned Remix icon CSS; lazy-loaded apex charting with reserved height; layout-components excluded from meta-layouts glob; removed dead NavSearchBar/Shepherd bundle path.
- **PWA:** precache excludes guide images; runtime `CacheFirst` (16 entries / 7 days); auto-update SW retained.
- **Network/API:** 60s timeout, correlation header, safe-GET dedupe, controlled retry helper, abortable view loads, auth cache clearing.
- **UX/loading:** dashboard partial failures + stale snapshot + SWR cache (15s); independent health probes; analytics concurrent loads and selective history reload; list/jobs/go-live cancellation and partial handling.
- **Polling/timers:** shared visibility-aware adaptive polling (hidden pause, immediate resume, overlap guard, backoff, idle-aware jobs interval); SLA webhook timer visibility cleanup; route loader timer cleanup.
- **Caching:** IIS hashed asset long cache, font/branding moderate cache, no-cache for `index.html`/`sw.js`/`registerSW.js`.

Files changed for performance (details in `PERFORMANCE_CHANGELOG.md`): `vite.config.ts`, `public/web.config`, `src/utils/api.ts`, `src/composables/useAsyncData.ts`, `useAdaptivePolling.ts`, `useTaraDashboard.ts`, `useSlaWebhookAlert.ts`, `stores/auth.ts`, `pages/index.vue`, `pages/health.vue`, `pages/analytics.vue`, `pages/links/list.vue`, `pages/links/jobs.vue`, `components/TaraAdminGoLiveChecklist.vue`, `components/AppLoadingIndicator.vue`, `plugins/iconify/build-icons.ts`, `plugins/iconify/icons.css`, `assets/styles/styles.scss`.

## Verification results

- `npm.cmd run typecheck` -> PASS.
- `npm.cmd run build` -> PASS (exit 0, 1m21s; Vite 7.2.1; PWA precache 229 entries / 3,588.93 KiB).
- `dotnet test tests/TARA.UnitTests/TARA.UnitTests.csproj -c Release --no-restore --nologo` -> 226 passed, 1 failed (`LinkL3HealthProbeTests` timing-sensitive loopback timeout assertion); isolated rerun of that test -> PASS (1/1, 312 ms). No backend source was changed.
- Update package build -> PASS: `artifacts/TARA-Site-Update-v0.3.9.1-20270101-135858.zip`, 32,562,711 bytes, SHA-256 `029a13afc90de2d6030172479cc4d9a9f96e415783e1ddc485a03f36bed4b9c1`, 752 zip entries, console matches `dist` (401 files / 19,279,188 bytes).

## NOT VERIFIED (no live runtime measurement)

- Lighthouse / Core Web Vitals (LCP, INP, CLS)
- API p50/p95/p99 latency and error rate
- SQL logical reads / query plans / database index impact
- Playwright/E2E specs against running services (not run)
- Browser offline behavior live smoke test
- Production deployment smoke test (not deployed)

Backend read-path audit found existing safe `AsNoTracking()`/projection usage in sampled hot paths. Potential further backend query/index/rollup optimizations are documented as deferred and require real SQL/workload baselines plus approval; no risky schema/migration changes were made.

## Risks, limitations, follow-ups

- PWA precache remains 3.59 MiB because route chunks and lazy charting are still precached for offline app behavior; could be tuned later if offline charting is not required.
- Analytics chart chunk (~523 KB raw / 136 KB gzip) still downloads on chart render; route shell renders first.
- Runtime performance budgets in `PERFORMANCE_BUDGET.md` remain targets until measured against running Management API/SQL/browser environment.
- Full unit test run has one timing-sensitive loopback test failure that passes in isolation; investigate separately (unrelated to frontend files changed here).
- No commit/push/merge/tag/deploy performed; changes and artifacts are in the working tree awaiting review/approval.

## Conclusion

Measured frontend payload and precache improvements are substantial and verified from actual build output and package contents. Request-lifecycle and loading/polling behavior is hardened without changing public APIs, security boundaries, or on-premise architecture. Runtime metrics and any deeper backend/SQL optimizations remain strictly `NOT VERIFIED` / deferred pending an approved live measurement environment.
