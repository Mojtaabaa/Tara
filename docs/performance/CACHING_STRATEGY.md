# TARA Console Caching Strategy

- Date: 2027-01-01
- Scope: browser client cache, HTTP in-flight safety, Service Worker PWA cache, IIS static cache, and backend cache boundaries.

## 1. Client memory cache (`useAsyncData`)

- Location: `src/TARA.Console/src/composables/useAsyncData.ts`
- Cache key is supplied per feature; `useTaraDashboard` uses `dashboard:{environmentId}:{userRole}`.
- TTL is opt-in (`cacheTtlMs`); dashboard uses 15,000 ms with `staleWhileRevalidate: true` and `keepPreviousData: true`.
- Behavior:
  - Fresh cache hit returns data without a network request.
  - Expired cache entry shows stale data immediately and refreshes in the background (`refreshing = true`, `loading` only when no data exists).
  - Key changes reset data to initial value so previous environment/scope data is never displayed for a new scope.
  - `AbortController` cancels superseded/unmounted requests; late responses are ignored by sequence guard.
  - `clearAsyncDataCache()` clears both cache and in-flight registry; called from auth store `setSession()` and `clearSession()` to prevent cross-user/session leakage.
- Limits: per-runtime memory only; not persisted to localStorage; safe for tenant/environment isolation because caches are per key and cleared on auth change.

## 2. API request behavior (`src/utils/api.ts`)

- Timeout: 60,000 ms via ofetch.
- Correlation: adds `X-Correlation-Id` (UUID via `crypto.randomUUID` when available) if caller did not supply one.
- Safe GET/HEAD dedupe: identical method + URL + sorted query + response type + access token share one in-flight promise.
  - Requests with explicit `AbortSignal` are **not** shared so callers keep independent cancellation.
  - Dedupe entries are removed in `finally`; it is request coalescing, not a response cache.
- Retry: automatic ofetch retries are disabled (`retry: 0`). `withApiRetry()` is opt-in for idempotent calls, default 1 retry, exponential backoff + jitter, honors `Retry-After`, respects `AbortSignal`, and only retries network/timeout errors or HTTP 429/5xx.
- Mutations are never automatically retried.

## 3. Service Worker / PWA precache

- Config: `src/TARA.Console/vite.config.ts` (`VitePWA`, Workbox `generateSW`).
- Precache patterns: `**/*.{js,css,html,ico,png,svg,webp,woff2}`.
- Exclusion: `globIgnores: ['guide/images/**']` removes ~14.47 MB of documentation screenshots from app-shell precache (precache reduced to 229 entries / 3,588.93 KiB).
- Runtime cache: `\/guide\/images\//` -> `CacheFirst`, cache name `tara-guide-images`, max 16 entries, max age 7 days.
- Registration: `registerType: 'autoUpdate'`, navigate fallback `/index.html`.
- Resulting behavior: app shell and route assets are available offline after precache; guide screenshots fetch/cache on first use, are not downloaded on login/dashboard, and expire after 7 days.
- Cache is per-browser profile; no secrets are stored in Workbox caches.

## 4. IIS static cache headers (`public/web.config`)

| Path | Policy | Reason |
| --- | --- | --- |
| `assets/` | `Cache-Control` max-age 365 days | Vite content-hashed immutable files |
| `fonts/` | max-age 30 days | stable font assets |
| `branding/` | max-age 30 days | branding assets may change occasionally |
| `index.html` | cache disabled / no-cache | must pick up new asset hashes immediately |
| `sw.js` | cache disabled / no-cache | service worker update checks must see latest script |
| `registerSW.js` | cache disabled / no-cache | registration logic must not be stale |

The built `dist/web.config` is included in the site update package. Compression is already delivered by Vite's `.gz` files plus server configuration; dynamic compression is an ops follow-up and was not enabled in `web.config` to avoid requiring unverified IIS modules.

## 5. Backend / shared cache boundaries

- No Redis, distributed cache, or response cache was added. The Control/Data Plane contract and on-premise deployment are unchanged.
- Backend response caching/ETag, SQL query result caching, and analytics rollup optimizations require measured query baselines and approval before implementation.
- No API contract, auth cookie, or server-side state semantics were changed.

## Invalidation and rollback

- Client memory cache: TTL expiry, explicit `refresh()`, key change, component unmount abort, auth session set/clear.
- PWA: Workbox precache revision hashes invalidate changed assets on new build; guide image cache expires by age/max entries.
- IIS: new build emits new content hashes; `index.html`/SW no-cache ensures clients discover the new shell.
- Rollback: revert `vite.config.ts` / `public/web.config` / client composables and rebuild; no persisted cache migration required.

## 6. Control Plane backend cache implementation (2027-01-01)

### Core infrastructure

- `TARA.Application/Abstractions/Caching.cs`
  - `IAppCache` with `GetOrCreateAsync`, `Remove` (single-key), `RemoveByTag`, `RemoveByPrefix`, `GetMetrics`.
  - `CacheEntryOptions` (absolute/sliding TTL, tags, null caching policy).
  - `CacheTags` centralized environment/feature tag helpers.
  - `CacheInvalidationMessage` and `ICacheInvalidationPublisher` extension point for future outbox/bus backplane.
- `TARA.Persistence/Caching/MemoryAppCache.cs`
  - Thread-safe in-memory cache-aside with per-key `KeyedAsyncLock` single-flight stampede protection.
  - Tag/prefix invalidation with generation checks: if a tag/prefix is invalidated while a factory is in flight, the stale result is returned to that caller but is not written to cache.
  - Bounded entries (`Tara:Cache:MaxEntries`, default 10,000) with opportunistic expired/soonest-expiry eviction.
  - Metrics snapshot (hits, misses, stampede waiters, invalidations, evictions, errors, entry/tag counts).
  - `Tara:Cache:Enabled` config switch (default `true`); when disabled every call bypasses storage.
- `TARA.Persistence/Caching/InProcessCacheInvalidationPublisher.cs`
  - Applies explicit key/tag/prefix invalidation locally. It is the extension seam for a durable multi-instance backplane.

### Integrated read paths

| Cache | Key / tags | TTL | Explicit invalidation |
| --- | --- | --- | --- |
| `ClusterStore` list/item | `clusters:env:{id}:...` / `env:{id}:clusters` | 2 min | Create/Update/Delete remove cluster tag + health tag |
| `RouteStore` list/item | `routes:env:{id}:...` / `env:{id}:routes` | 2 min | Create/Update/Delete remove route tag |
| `EnvironmentRuntimeHealthService` summary | `health:env:{id}:summary` / `env:{id}:health` | 3 s | Node register/thumbprint/heartbeat/ack, snapshot publish/activate, cluster writes |
| `ConsoleSettingsService` | hashed settings path / `console:settings` | 60 s | `SaveAsync` removes console settings tag |
| `EnvironmentsController` list | `environments:list` / `environments` | 60 s | Create/Patch/Delete remove tag; Delete also removes env tags |
| `AnalyticsController` history / summary / tenant usage | `analytics:env:{id}:...` / `env:{id}:analytics` | 15 s / 10 s / 15 s | Short TTL (rollup/analytics refresh); delete env removes env tag |
| `LinkCacheService` | existing hashed env/scope/key/version keys | configured (default 30 s) | Environment version increment; added single-key `InvalidateKeyAsync`; per-key single-flight lock and bounded memory (5,000 entries); Redis optional/fallback retained |

`SnapshotPublishService` and `ProxyNodeSyncService` use `ICacheInvalidationPublisher` after successful database writes. `ClusterStore`/`RouteStore` invalidate directly on the injected `IAppCache` after successful `SaveChangesAsync`.

### Reliability behavior

- Cache factory failures are not cached; `MemoryAppCache` logs at debug level and propagates the exception to the caller.
- `LinkCacheService` keeps its existing catch-and-fallback behavior for Redis failures; requests never fail because Redis is unavailable.
- Explicit invalidation happens after successful DB commits/writes; TTL is the final consistency bound if an invalidation signal is missed.
- Health/inventory reads use short TTL (3 s) because node presence and destination probes are high-velocity.
- Multi-instance L1 invalidation is not enabled in this step: it needs an approved durable bus/outbox backplane (Redis/RabbitMQ/SQL schema change would require approval). `ICacheInvalidationPublisher` is the designed replacement point; `InProcessCacheInvalidationPublisher` handles the local instance now.
- Existing `integrations.Outbox` is not reused for cache broadcast because it has no ordered per-instance broadcast semantics and no migration is allowed in this step.

### Observability and future work

- `IAppCache.GetMetrics()` is available for a future admin-only cache status endpoint; no new public API was added in this step.
- No schema migrations or new NuGet packages were added.
- Runtime cache hit ratio/latency validation remains `NOT VERIFIED` until measured in a live environment.
