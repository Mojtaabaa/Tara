# TARA Console Performance Audit

- Date: 2027-01-01
- Scope: Vite/Vue frontend build payload, network behavior, polling/timer lifecycle, loading UX, caching headers, and read-only backend query review.

## Frontend findings

### 1. Full icon CSS dominated the main stylesheet (high impact)

- `src/plugins/iconify/build-icons.ts` generated CSS for the entire Remix icon set.
- `src/plugins/iconify/icons.css`: 1,437,881 bytes.
- Main CSS: 1,822,362 bytes raw / 314,685 bytes gzip.
- The project uses only a small subset of `ri-*` icons in templates and TypeScript.

### 2. PWA precached documentation screenshots (high impact)

- `src/TARA.Console/vite.config.ts` matched `**/*.{js,css,html,ico,png,svg,webp,woff2}`.
- `public/guide/images/**` contains 10 large PNG diagrams (14,463,100 bytes).
- PWA precache was 258 entries / 19,086.34 KiB; most of it was documentation imagery not needed for the app shell.

### 3. Layout component glob pulled in unused Shepherd/NavSearchBar chunk (medium impact)

- `vite-plugin-vue-meta-layouts` defaults to `src/layouts/**/*.vue`, recursively including `src/layouts/components/*`.
- `NavSearchBar.vue` (unused by current layouts/pages) imports `shepherd.js` and was emitted as a 55,914-byte lazy chunk and precached.
- Only top-level `default.vue` and `blank.vue` are used as route layouts.

### 4. Charting was bundled with the analytics route chunk (medium impact)

- `vue3-apexcharts` added ~523 KB to the analytics route chunk (`analytics-*.js` was 533,045 bytes).
- The route could not render its card/data shell until the charting bundle was parsed.

### 5. API client had no timeout, correlation ID, or controlled retry/dedupe (medium impact)

- `src/TARA.Console/src/utils/api.ts` had no request timeout or `X-Correlation-Id` propagation and no safe-GET retry/backoff.
- 281 `$api` references exist across pages; each page implemented its own loading/error behavior.
- Several views could issue duplicate identical GETs during rapid navigation/filtering and had no cancellation path.

### 6. Dashboard used all-or-nothing `Promise.all` (medium impact)

- `useTaraDashboard` loaded five requests with `Promise.all`.
- A single failure rejected the entire snapshot and cleared all dashboard cards; no stale snapshot preservation, no cache TTL, no abort of stale environment switches.

### 7. Sequential/uncancelled page loads and hidden-tab polling (medium impact)

- `analytics.vue` loaded summary, tenants, and history sequentially; changing `historyHours` reloaded the whole page dataset.
- `links/list.vue` used a sequence guard but did not abort superseded requests.
- `useSlaWebhookAlert` ran a 60-second `setInterval` while the tab was hidden.
- `links/jobs.vue` polled every 3 seconds with only a visibility check, no overlap guard beyond a narrow condition, no backoff, and no interval adaptation when idle.
- `AppLoadingIndicator.vue` created timers without clearing the reset timeout on unmount.
- `TaraAdminGoLiveChecklist.vue` loaded clusters, routes, and active publish status serially and failed all counts on one error.

### 8. Missing static cache policy in IIS config (medium impact)

- `public/web.config` had MIME mappings and rewrites but no long-lived cache policy for content-hashed `assets/`, and no no-cache policy for HTML/service-worker entry files.

### 9. Minor findings (documented, not all changed)

- 6 `deep: true` watchers remain in template/form components; not on main hot path except `LinkForm` which was kept to preserve form validation behavior.
- `NavSearchBar.vue` file itself is still present on disk; it is no longer glob-bundled because layout components are excluded.
- `vuetify/styles` remains globally imported because the console depends on Vuetify utility/layout classes; removing it regresses spacing/layout classes (verified in earlier UI work).

## Backend audit findings (read-only)

Checked hot-path read services/controllers without making schema or query rewrites:

- `TARA.Management.API/Controllers/EnvironmentsController.cs`: list is projected with `AsNoTracking()`. Dependency counts execute multiple `CountAsync` calls only on delete confirmation.
- `TARA.Management.API/Controllers/ConsoleLogsController.cs`: paginated logs use `AsNoTracking()` and clamped `pageSize`.
- `TARA.Persistence/Health/EnvironmentRuntimeHealthService.cs`: uses `AsNoTracking()` for node/state/config/destination queries; builds destination inventory from cluster store plus recent probe rows.
- `TARA.Persistence/Links/LinkAnalyticsService.cs`: sampled read queries use `AsNoTracking()`; analytics summary loads filtered links with `Include(l => l.Domain)` and click events for the requested window.
- `TARA.Management.API/Analytics/AnalyticsRollupService.cs`: scheduled background rollup; one `ToListAsync` of environment IDs without `AsNoTracking()`. Not in request hot path.
- `TARA.Persistence/Links/LinkAnalyticsRollupService.cs` and `LinkAnalyticsService.cs` aggregate over click events; potential future index/rollup work requires real query plans and DBA review.

### Deferred backend opportunities (require approval / measurement)

1. Capture SQL query plans and logical reads for dashboard health, analytics summary/history, and link list endpoints.
2. Evaluate composite indexes on click-event `(EnvironmentId, OccurredUtc)` and link filters once actual data distribution is available.
3. Add projection/aggregation pushdown to SQL for analytics summary where LINQ currently materializes filtered event rows.
4. Consider response compression/caching at IIS/ASP.NET layer after verifying installed IIS modules and cache-safety requirements.
5. Do not add Redis/SQL hot-path dependencies or schema migrations without explicit approval.

## Constraints preserved

- No new runtime dependencies or CDNs.
- No changes to APIs, RBAC/tenant isolation, Jalali/Gregorian date formatting, fa/en locales, or RTL/LTR layout.
- No Production deployment or production load testing performed.
- Runtime Web Vitals/API/SQL metrics remain `NOT VERIFIED` until measured in a live environment.
