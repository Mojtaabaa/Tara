# Cache-Aside & Invalidation Implementation Report

- Date: 2027-01-01
- Scope: Control Plane backend cache infrastructure and low-risk read integrations.
- Backlog ID: no standalone backlog ID supplied; tracked under the performance/caching workstream.
- Constraints: no new NuGet packages, no schema migrations, no Redis/RabbitMQ hot-path expansion, preserve APIs/RBAC/tenant isolation/offline behavior, no commit/deploy.

## Dependencies

- Existing .NET 10 / EF Core / SQL Server Control Plane.
- `System.TimeProvider` for deterministic TTL tests.
- Existing `IClusterStore`, `IRouteStore`, `IEnvironmentRuntimeHealthService`-style services, `ConsoleSettingsService`, `LinkCacheService`, and Management API controllers.
- No new packages added.

## Assumptions

- Master/configuration reads (`clusters`, `routes`, `environments`, `console settings`) are safe to cache for 1–2 minutes with explicit invalidation on writes.
- Management API health summary can be cached for at most 3 seconds; node/snapshot/cluster mutations invalidate it explicitly.
- Analytics proxy/history reads tolerate 10–15 seconds of staleness; short TTL is the primary freshness bound.
- `LinkCacheService` remains disabled by default and optional Redis behavior is unchanged; local single-flight protects in-process concurrency only.
- Multi-instance L1 invalidation via a durable bus/outbox is deferred pending architecture/infrastructure approval; the publisher abstraction is the extension point.

## Changed files

- `src/ControlPlane/TARA.Application/Abstractions/Caching.cs` (new)
- `src/ControlPlane/TARA.Persistence/Caching/KeyedAsyncLock.cs` (new)
- `src/ControlPlane/TARA.Persistence/Caching/MemoryAppCache.cs` (new)
- `src/ControlPlane/TARA.Persistence/Caching/InProcessCacheInvalidationPublisher.cs` (new)
- `src/ControlPlane/TARA.Persistence/DependencyInjection.cs`
- `src/ControlPlane/TARA.Persistence/Stores/ClusterStore.cs`
- `src/ControlPlane/TARA.Persistence/Stores/RouteStore.cs`
- `src/ControlPlane/TARA.Persistence/Health/EnvironmentRuntimeHealthService.cs`
- `src/ControlPlane/TARA.Persistence/Nodes/ProxyNodeSyncService.cs`
- `src/ControlPlane/TARA.Persistence/Snapshots/SnapshotPublishService.cs`
- `src/ControlPlane/TARA.Application/Console/ConsoleSettingsService.cs`
- `src/ControlPlane/TARA.Management.API/Controllers/EnvironmentsController.cs`
- `src/ControlPlane/TARA.Management.API/Controllers/AnalyticsController.cs`
- `src/ControlPlane/TARA.Persistence/Links/LinkCacheService.cs`
- `tests/TARA.UnitTests/Caching/MemoryAppCacheTests.cs` (new)
- `tests/TARA.UnitTests/Caching/CacheIntegrationTests.cs` (new)
- `docs/performance/CACHING_STRATEGY.md` (updated)
- `docs/performance/CACHING_IMPLEMENTATION_REPORT.md` (this file)

## What was implemented

1. **Cache-aside core (`IAppCache` / `MemoryAppCache`)**
   - Single-flight miss protection using reference-counted per-key `SemaphoreSlim` (`KeyedAsyncLock`).
   - Absolute/sliding TTL via `TimeProvider`.
   - Null cache policy.
   - Single-key, tag, and prefix invalidation.
   - Tag/prefix generation checks preventing stale in-flight fills after invalidation.
   - Bounded entry count with opportunistic expiration/eviction.
   - Metrics snapshot.
   - Config: `Tara:Cache:Enabled` (default `true`), `Tara:Cache:MaxEntries` (default `10000`).

2. **Explicit invalidation publisher**
   - `ICacheInvalidationPublisher` / `InProcessCacheInvalidationPublisher` applies key/tag/prefix invalidations locally.
   - Wired into `ProxyNodeSyncService` and `SnapshotPublishService` after successful writes.

3. **Integrated read caches**
   - Clusters, routes, environment runtime health, console settings, environment list, analytics history/summary/tenant usage.
   - `LinkCacheService` upgraded with per-key single-flight locking, single-key invalidation, bounded memory fallback, and preserved Redis optional fallback/versioned invalidation.

4. **Tests**
   - Unit tests for hits/misses, key/tag/prefix invalidation, stampede concurrency, in-flight invalidation race, null policy, expiration, disabled mode, publisher dispatch.
   - Integration tests for `ClusterStore`, `RouteStore`, and health summary caching/invalidation.

## Executed verification

| Command | Result |
| --- | --- |
| `dotnet build src/ControlPlane/TARA.Management.API/TARA.Management.API.csproj -c Release --no-restore` | PASS (0 errors) |
| `dotnet test ... --filter "FullyQualifiedName~TARA.UnitTests.Caching"` | PASS 8/8 |
| `dotnet test ... --filter "Caching|Routing|Configuration|Health|LinkL2Infrastructure"` | PASS 48/48 |
| `dotnet test ... --filter "ManagementApi|Nodes|LinkL2Infrastructure"` | PASS 21/21 |
| `dotnet test tests/TARA.UnitTests/TARA.UnitTests.csproj -c Release --no-build --nologo` | PASS 235/235 (52 s) |

## Not verified / deferred

- Live runtime hit ratio, latency, and memory footprint (NOT VERIFIED; no live workload run).
- Multi-instance L1 invalidation backplane/outbox: requires approved durable bus or schema change; `ICacheInvalidationPublisher` is ready for that implementation.
- Redis distributed caching remains disabled by default and was not enabled or load-tested.
- No schema migration, no new API contract, no deployment performed.
- Update package regenerated after backend caching changes: `artifacts/TARA-Site-Update-v0.3.9.1-20270101-135858.zip` (32,562,711 bytes; SHA-256 `029a13afc90de2d6030172479cc4d9a9f96e415783e1ddc485a03f36bed4b9c1`; 752 entries).
