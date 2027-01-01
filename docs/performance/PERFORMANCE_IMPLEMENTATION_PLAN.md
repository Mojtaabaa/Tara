# Performance Implementation Plan

- Date: 2027-01-01
- Workstream: TARA Console performance and perceived-UX optimization
- Backlog identifier: no separate backlog ID was supplied with the mission; work is tracked under this performance workstream in the current working tree only.
- Constraints: preserve existing architecture/APIs/business logic/RBAC/tenant isolation/locales/RTL/LTR/Jalali-Gregorian behavior; no new libraries/CDNs; no risky schema/migration or Production changes; no commit/push/deploy without approval.

## Dependencies

- Existing Vite 7 + Vue 3.5 + Vuetify 3.10 console stack.
- Existing `@iconify-json/ri` / `@iconify-utils` used by `build:icons`.
- Existing VueUse, ofetch, Workbox PWA plugin, and IIS console deployment config.
- Backend remains ASP.NET Core 10 / YARP / EF Core / SQL Server; no new packages.

## Assumptions

- `index.html`, `sw.js`, and `registerSW.js` are the update entry points and must not be cached long-term by IIS.
- Content-hashed files under `assets/` are immutable for a given build.
- Guide screenshots are on-demand documentation assets; first offline access after the guide page was visited is acceptable, but they must load at runtime with caching.
- Client memory cache must be scoped per environment/user role and cleared on auth changes.
- Runtime metrics require a running Management API + SQL Server + browser/load environment; they are not inferred from build output.

## Phases

| Phase | Item | Priority | Status | Changed / affected files | Acceptance |
| --- | --- | --- | --- | --- | --- |
| 0 | Baseline capture and retained artifact measurement | P0 | Done | `docs/performance/PERFORMANCE_BASELINE.md` | Baseline numbers traceable to retained package and build output |
| 1 | Deterministic icon subset CSS generation | P0 | Done | `src/TARA.Console/src/plugins/iconify/build-icons.ts`, `icons.css` | Only referenced Remix icons emitted; build succeeds; `icons.css` drops from 1,437,881 to 78,056 bytes |
| 2 | Remove guide screenshots from PWA app-shell precache; add runtime CacheFirst | P0 | Done | `src/TARA.Console/vite.config.ts` | Precache no longer contains `guide/images/**`; runtime caching entry added; precache size reduced |
| 3 | Exclude layout components from meta-layouts recursive glob | P1 | Done | `src/TARA.Console/vite.config.ts` | Only `default`/`blank` route layouts mapped; unused `NavSearchBar`/Shepherd chunk eliminated |
| 4 | API client hardening: timeout, correlation ID, auth-safe GET dedupe, controlled GET retry helper | P1 | Done | `src/TARA.Console/src/utils/api.ts` | Mutations not retried; opt-in GET retry with backoff/jitter/`Retry-After`/abort; explicit `AbortSignal` calls not shared |
| 5 | Shared `useAsyncData` with cancellation, cache TTL, SWR, stale-scope reset | P1 | Done | `src/TARA.Console/src/composables/useAsyncData.ts` | Key changes never display previous environment data; cache cleared on session changes; unmount aborts requests |
| 6 | Dashboard partial-failure rendering + SWR cache + auth-scoped key | P0 | Done | `src/TARA.Console/src/composables/useTaraDashboard.ts`, `pages/index.vue`, `stores/auth.ts` | `Promise.allSettled`; partial errors recorded; previous snapshot preserved; refresh feedback; cache cleared on login/logout |
| 7 | Visibility-aware adaptive polling | P1 | Done | `src/TARA.Console/src/composables/useAdaptivePolling.ts`, `pages/links/jobs.vue`, `composables/useSlaWebhookAlert.ts` | Polling pauses hidden, resumes on visible, prevents overlap, backs off on failure; jobs poll 3s active / 15s idle |
| 8 | Independent health probes + stale data retention | P1 | Done | `src/TARA.Console/src/pages/health.vue` | Live/ready load independently with per-probe refresh indicators, retry, cancellation, cached state not shown cross-scope |
| 9 | Analytics request waterfall/cancellation/lazy chart | P0 | Done | `src/TARA.Console/src/pages/analytics.vue` | Summary/tenants/history run concurrently with abort; history range reloads only history; charting loaded asynchronously with fixed-height placeholder |
| 10 | List/jobs/go-live cancellation and partial loading | P1 | Done | `src/TARA.Console/src/pages/links/list.vue`, `pages/links/jobs.vue`, `components/TaraAdminGoLiveChecklist.vue` | Superseded list requests abort; unmount aborts; hidden go-live checklist skips fetch; go-live progress uses `Promise.allSettled` |
| 11 | Timer cleanup | P2 | Done | `src/TARA.Console/src/components/AppLoadingIndicator.vue` | Interval and reset timeout cleared on unmount; route loader uses design token class |
| 12 | IIS cache-control policy | P1 | Done | `src/TARA.Console/public/web.config`, `src/TARA.Console/dist/web.config` | Hashed assets long-lived; fonts/branding 30 days; HTML/SW entry files disable cache |
| 13 | Backend query audit and safe query changes | P2 | Audit only (changes deferred) | `PERFORMANCE_AUDIT.md` | No schema/SQL changes without approval; sampled read paths already use `AsNoTracking()`/projections |
| 14 | Runtime Web Vitals/API/SQL profiling and load tests | P2 | Deferred / NOT VERIFIED | To be performed on approved non-Production environment | Requires live services and approved load tooling |

## Tests and verification

Executed:

- `npm.cmd run typecheck` -> passed.
- `npm.cmd run build` -> passed (exit 0, 1m21s).
- Final package build with `-SkipConsoleBuild` -> passed; package path/SHA-256 recorded in `PERFORMANCE_TEST_REPORT.md`.
- `dotnet test tests/TARA.UnitTests/TARA.UnitTests.csproj -c Release --no-restore` -> 226 passed, 1 failed (`LinkL3HealthProbeTests` timing-sensitive loopback timeout assertion); isolated rerun passed 1/1. No backend source was changed in this workstream.

Not executed / not verified:

- Browser E2E/Playwright against live services (service availability constraint).
- Lighthouse/Core Web Vitals, API p95, SQL logical reads, production-like load test.
- Production deployment (explicitly out of scope without approval).

## Rollback

- All changes are uncommitted working-tree changes; reverting the listed files restores prior behavior.
- The previous UI/UX site update package remains available at `artifacts/TARA-Site-Update-v0.3.9.1-20261231-152803.zip`.
- `web.config` cache changes can be rolled back by restoring the prior `public/web.config` and rebuilding the console package.
- No database or API contract rollback is required because no schema/contract changes were made.
