# TARA Console Performance Standard

- Date: 2027-01-01
- Applies to: `src/TARA.Console` frontend and read-only guidance for Control Plane/Data Plane contributors.

## Principles

1. **Preserve correctness and isolation first.** Performance work must not change APIs, business logic, RBAC, tenant isolation, environment scoping, Jalali/Gregorian date behavior, or fa/en RTL/LTR behavior.
2. **Measure before claiming.** Record actual build bytes and test results. Runtime metrics without measurement are marked `NOT VERIFIED`. Estimated numbers must never be presented as test results.
3. **Prefer low-risk, reversible optimizations.** No new runtime libraries/CDNs, no Production load tests, no risky schema/migration changes without approval.
4. **Keep the console usable on-premise/offline-friendly.** PWA precache must contain the app shell and loaded route assets, while on-demand documentation images are runtime-cached.

## Asset and icon standards

- Do not import the full Remix icon CSS. `npm run build:icons` scans frontend source and emits only referenced `ri-*` icons into `src/plugins/iconify/icons.css`.
- After adding/removing icons in templates/scripts, run `npm run build:icons` (or `npm run build`, via postinstall/build workflow) and verify icons in RTL/LTR, light/dark.
- Do not import Vuetify global styles differently without verifying utility/layout classes (`.d-flex`, spacing, emphasis classes rely on `vuetify/styles`).
- Heavy charting/editor libraries must be loaded lazily from the page/component that needs them (for example `defineAsyncComponent` for `vue3-apexcharts` in `analytics.vue`) and must reserve layout height to avoid CLS.
- Do not add new UI/icon libraries or CDNs without approval. Use Vuetify 3 + Remix Icons only.

## Network and API standards

- All console API calls go through `src/utils/api.ts` (`$api`), which provides:
  - 60-second request timeout,
  - `X-Correlation-Id` request header when not provided,
  - bearer token from the session cookie,
  - centralized 401 session cleanup and redirect,
  - in-flight dedupe for identical safe GET/HEAD requests without explicit `AbortSignal`,
  - opt-in `withApiRetry` for idempotent operations (GET/HEAD) with exponential backoff, jitter, `Retry-After`, and abort support.
- Mutations (POST/PUT/PATCH/DELETE) must not be automatically retried.
- Page/view-scoped requests must use an `AbortController`; superseded searches/filters/route changes and component unmount must abort in-flight requests.
- Long-lived browser caches must be scoped by environment/user role (or equivalent) and cleared on login/logout/session reset (`clearAsyncDataCache()` via auth store).
- Use `useAsyncData` for reusable loading/caching/SWR/cancellation behavior instead of duplicating ad-hoc loaders.
- `useTaraDashboard` uses `Promise.allSettled`; one failed widget/request must not blank unrelated cards. Preserve the last good snapshot while refreshing and include partial failure metadata.

## Polling standards

- Never use raw `setInterval` for page/background polling without visibility checks and cleanup.
- Use `useAdaptivePolling` for recurring reads:
  - pause while `document.visibilityState !== 'visible'`,
  - refresh immediately on returning to the tab,
  - prevent overlapping executions,
  - exponential backoff on failures,
  - configurable/idle-aware interval (for example jobs: 3 s active / 15 s idle; max backoff 30 s).
- Immediate one-shot timers/timeouts must be cleared on unmount (see `AppLoadingIndicator.vue`).

## Loading and error UX standards

- Initial loads show stable skeleton/loading indicators; refreshes show subtle refreshing state without replacing existing content.
- Errors must be actionable and preserve previous data where safe; use `TaraErrorState`/alerts and retry controls.
- Do not clear all dashboard/list content on a single failed sub-request; mark partial failures explicitly.
- Do not alter tenant/environment boundaries in cache keys or displayed data.

## Caching and static hosting standards

- Immutable hashed assets under `/assets/`: long-lived cache (365 days in `public/web.config`).
- `/fonts/`, `/branding/`: 30-day cache.
- `index.html`, `sw.js`, `registerSW.js`: no-cache/disable-cache so updates are picked up immediately.
- Service worker precache excludes `guide/images/**` (~14.5 MB); guide images use `CacheFirst` runtime cache (16 entries, 7 days).
- Do not put secrets, tokens, or user-specific API responses in shared caches or logs.

## Verification and reporting standards

- Before proposing performance changes: record baseline in `docs/performance/PERFORMANCE_BASELINE.md`.
- After changes: run `npm run typecheck` and `npm run build` from `src/TARA.Console`; record exact results in `PERFORMANCE_TEST_REPORT.md`.
- Run relevant backend unit/integration tests for any backend change; report failures honestly (including timing/flaky failures and isolated reruns).
- Runtime budgets (LCP/INP/CLS/API p95/SQL reads) are verified only with a live approved environment; otherwise mark `NOT VERIFIED`.
- Update `PERFORMANCE_CHANGELOG.md` and `PERFORMANCE_FINAL_REPORT.md`; do not commit/push/deploy without approval.
