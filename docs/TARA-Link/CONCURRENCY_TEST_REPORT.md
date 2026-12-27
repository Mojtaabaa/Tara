# Concurrency Test Report — TARA Link L1.1

> Date: 2026-12-27 (UTC)  
> Result: **7/7 SQL concurrency tests passed** (`LinkConcurrencyTests`), plus targeted Link/Node tests passed. Full suite at final run: `TARA.UnitTests 160 passed / 0 failed / 0 skipped`.

## 1. Test Environment

- Database: **real SQL Server LocalDB** (`(localdb)\mssqllocaldb`), unique database per fixture run (`TaraLinkConcurrency_<guid>`), EF Core migrations applied, `Tara:UseInMemoryDatabase=false`.
- Host: real `WebApplicationFactory<Program>` over ASP.NET Core TestServer; requests are concurrent HTTP requests through routing, controllers, EF Core SQL Server and middleware.
- Each test creates isolated environments/domains with unique GUID hosts/slugs to avoid cross-test interference.
- Fixture disposes the SQL database (`EnsureDeleted`) and clears SQL connection pools.
- Command:

```powershell
dotnet test tests/TARA.UnitTests/TARA.UnitTests.csproj -c Release --filter "FullyQualifiedName~LinkConcurrencyTests" --verbosity minimal
```

Final full-suite evidence: `dotnet test TARA.slnx -c Release --no-build --verbosity minimal` -> `TARA.UnitTests: Passed 160, Failed 0, Skipped 0`.

## 2. Scenarios and Assertions

| # | Test | Concurrency / Load | Verified Invariant | Result |
| --- | --- | --- | --- | --- |
| 1 | `Concurrent_custom_slug_creation_allows_exactly_one_link` | 20 parallel `POST /links` with same custom slug | Exactly 1 `201 Created`, 19 `409 Conflict`, 1 DB row for `(domain, slug)` | PASS |
| 2 | `Concurrent_generated_slug_creation_creates_unique_rows_without_collisions` | 50 parallel `POST /links` with auto-generated slug | All 50 `201 Created`, 50 distinct 8-char slugs, 50 rows, no unique collisions | PASS |
| 3 | `Concurrent_requests_with_same_idempotency_key_create_one_link_and_replay` | 20 parallel requests, same key, same payload/slug | 1 `201 Created` + 19 replayed `200 OK`, single link id, 1 row | PASS |
| 4 | `Concurrent_same_idempotency_key_with_different_payload_has_one_winner_and_conflicts` | 20 parallel requests, same key, differing payloads | 1 `201 Created`, 19 `409 Conflict`, 1 link row | PASS |
| 5 | `Concurrent_updates_with_same_etag_prevent_lost_update` | 2 parallel `PUT` with same ETag to different destinations | Exactly 1 `200 OK`, 1 `412 Precondition Failed`; final row equals winner | PASS |
| 6 | `Tombstone_create_restore_purge_races_never_allocate_duplicate_slug_and_keep_analytics` | Soft delete then race purge + restore + 8 create attempts on same slug, with historical click event | At most 1 active row for `(domain, slug)`; at most 2 total rows (tombstone/recreated); analytics click event preserved; statuses limited to legal conflict/precondition/no-content outcomes | PASS |
| 7 | `Concurrent_domain_registration_same_host_allows_only_one_owner_across_tenants_and_environments` | 4 parallel same-host creates across two tenants in same env; 2 parallel same-host creates across environments | Same-env: 1 `201`, 3 `409`; cross-env: 1 `201`, 1 `409`; 1 DB row per host | PASS |

Additional API-level concurrency/optimistic checks in the same suite:

- `LinkApiIntegrationTests.Idempotency_replays_same_response_and_rejects_payload_conflict` (PASS)
- ETag requirement/412/428 lifecycle checks in `LinkApiIntegrationTests` (PASS)
- Added security revalidation: cross-environment GET/PUT/DELETE returns 404; Viewer purge returns 403 (PASS)
- Node snapshot ETag regression: same reverse-proxy SHA with a new version must return a new ETag so link-only publishes reach Node Agents (PASS)

## 3. Hardening Changes Driven by Concurrency Testing

- Added per-idempotency-key semaphore/lock in `LinkService.CreateAsync` (`IdempotencyLocks`) to serialize same-key request races while relying on the SQL unique constraint for cross-process safety.
- On `DbUpdateException` / unique or concurrency failures, services clear failed tracked changes (`ChangeTracker.Clear()`) before throwing domain conflict/precondition results, preventing audit middleware from rethrowing or observing stale entities.
- Kept database unique indexes and filtered unique indexes as the final authority (no reliance on in-memory locks).
- Added `AtomicFile` write/read hardening discovered during HA/E2E runs (unique temp file, atomic replace retries, readers allow `FileShare.Delete`).

## 4. Limitations / Pending

- All tests run against one LocalDB instance on one host; no multi-instance SQL Always On/failover test.
- Load/stress concurrency of HTTP requests (RPS) is separately covered by `PERFORMANCE_TEST_REPORT.md`; 7 scenarios here are focused correctness under contention.
- No distributed lock or Redis is used (Redis remains forbidden in the L1 hot path).
