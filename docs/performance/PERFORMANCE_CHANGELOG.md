# Performance Changelog

- Date: 2027-01-01
- Branch: `feature/tara-link-release-candidate` (uncommitted working tree)

## 2027-01-01 — Console performance and UX optimization

### Build / asset delivery

- `src/TARA.Console/src/plugins/iconify/build-icons.ts`: replaced full icon-set generation with deterministic source scan + referenced-only Remix icons CSS. `icons.css` 1,437,881 -> 78,056 bytes (175 rules).
- `src/TARA.Console/vite.config.ts`:
  - excluded `guide/images/**` (~14.47 MB documentation PNGs) from PWA precache; added Workbox `CacheFirst` runtime cache for `/guide/images/` (max 16 entries, 7 days).
  - excluded `components/**` from `vite-plugin-vue-meta-layouts` recursive layout glob; removed unused `NavSearchBar`/Shepherd chunk (55,914 bytes).
- `src/TARA.Console/src/pages/analytics.vue`: lazy-loaded `vue3-apexcharts` via `defineAsyncComponent` with fixed-height chart frames; split chart chunk from route shell (route shell 533,045 -> 11,316 bytes).
- `src/TARA.Console/public/web.config`: added IIS client-cache policies (assets 365 days; fonts/branding 30 days; `index.html`, `sw.js`, `registerSW.js` disabled cache).

### API / data loading

- `src/TARA.Console/src/utils/api.ts`: added 60s timeout, `X-Correlation-Id`, controlled `withApiRetry` helper (GET/HEAD only, exponential backoff + jitter + `Retry-After` + abort), safe-GET in-flight dedupe (skips explicit `AbortSignal` requests), preserved 401 session cleanup/redirect.
- `src/TARA.Console/src/composables/useAsyncData.ts` (new): reusable async state with cancellation, sequence guard, stale-key scope reset, TTL memory cache, stale-while-revalidate, opt-in retry, and `clearAsyncDataCache()`.
- `src/TARA.Console/src/stores/auth.ts`: clear client async cache on `setSession()` and `clearSession()`.
- `src/TARA.Console/src/composables/useTaraDashboard.ts`: dashboard now uses `useAsyncData` with 15s SWR cache, environment/role key, `Promise.allSettled` partial failure handling (`partialErrors`), previous snapshot preservation, cancellation, and retry.
- `src/TARA.Console/src/pages/index.vue`: uses `TaraErrorState` with retry and refreshing button state.
- `src/TARA.Console/src/pages/health.vue`: probes `/health/live` and `/health/ready` independently via `useAsyncData` with abortable fetch, per-probe refresh spinners, retry, and retained previous details.
- `src/TARA.Console/src/pages/analytics.vue`: summary/tenants/history loads run concurrently with `AbortController`; `historyHours` changes reload only history; unmount aborts active requests.
- `src/TARA.Console/src/pages/links/list.vue`: abort previous list/domain requests on new load and on unmount; preserve sequence guard.
- `src/TARA.Console/src/components/TaraAdminGoLiveChecklist.vue`: hidden checklist skips API calls; progress loads concurrently with `Promise.allSettled` without all-or-nothing failure.

### Polling / timers

- `src/TARA.Console/src/composables/useAdaptivePolling.ts` (new): visibility-aware adaptive polling with hidden-tab pause, immediate resume refresh, overlap prevention, failure backoff, optional dynamic interval and enabled watcher.
- `src/TARA.Console/src/pages/links/jobs.vue`: replaced raw `setInterval` with `useAdaptivePolling`; 3s polling while jobs active, 15s when idle, max 30s backoff; requires no active jobs; request overlap guard.
- `src/TARA.Console/src/composables/useSlaWebhookAlert.ts`: 60s timer stops when hidden, restarts with immediate tick on visibility; skips tick when hidden; cleans timer/listener on unmount.
- `src/TARA.Console/src/components/AppLoadingIndicator.vue`: clears interval and reset timeout on unmount; route loader uses token class.
- `src/TARA.Console/src/assets/styles/styles.scss`: added `.tara-route-loader` and `.tara-chart-frame` using design system tokens.

### Documentation

- Added `docs/performance/`: `PERFORMANCE_BASELINE.md`, `PERFORMANCE_AUDIT.md`, `PERFORMANCE_IMPLEMENTATION_PLAN.md`, `PERFORMANCE_STANDARD.md`, `PERFORMANCE_BUDGET.md`, `CACHING_STRATEGY.md`, `PERFORMANCE_TEST_REPORT.md`, `PERFORMANCE_CHANGELOG.md`, `PERFORMANCE_FINAL_REPORT.md`.

### Artifacts

- Final update package: `artifacts/TARA-Site-Update-v0.3.9.1-20270101-135858.zip` (32,562,711 bytes; SHA-256 `029a13afc90de2d6030172479cc4d9a9f96e415783e1ddc485a03f36bed4b9c1`).
- No commit, push, merge, tag, or Production deployment performed.
