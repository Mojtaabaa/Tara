# HA Validation Report — TARA Link L1.1

> Date: 2026-12-27 (UTC)  
> Result: **PASS — real multi-process HA lab executed** (`scripts/Run-TaraLinkL1HaLab.ps1`, run `ec6f61d4d5d8`)  
> Artifacts: `artifacts/TARA-Link-HA/ha-summary.json` and process logs in `artifacts/TARA-Link-HA/`

## 1. Topology (Real Processes, Not In-Process Simulation)

- **Management API**: actual `TARA.Management.API.dll` process on `127.0.0.1:5196`, Development mode, **SQL Server LocalDB** database `TaraLinkHa_ec6f61d4d5d8` with all EF migrations applied. InMemory was not used.
- **Proxy Node A**: actual `TARA.Proxy.Host.dll` process on `127.0.0.1:5181`, separate `TARA_SANDBOX_ROOT`, Node Agent enabled with Node Id `22222222-2222-2222-2222-222222222201`.
- **Proxy Node B**: actual `TARA.Proxy.Host.dll` process on `127.0.0.1:5182`, separate `TARA_SANDBOX_ROOT`, Node Agent enabled with Node Id `22222222-2222-2222-2222-222222222202` (inserted into `ops.ProxyNodes` with matching DevAuth credential).
- Node Agent intervals reduced to 5 seconds (minimum enforced by agent) for lab turnaround. Production defaults remain 15 s snapshot poll / 30 s heartbeat.
- Link Resolver enabled on both proxies; analytics ingestion and rate limiter disabled for the lab to isolate HA behavior.
- Traffic check: HTTP `GET /training` to each proxy port with `Host: go.ha.test`; expected `302` `Location: http://dest.ha.test:5199/landing?course=<N>`.

## 2. Executed Steps and Actual Results

| Step | What happened | Observed result |
| --- | --- | --- |
| Management API + SQL LocalDB | Started real API against isolated LocalDB DB, waited `/health/ready` 200 | PASS |
| Register two nodes | Default node A + second node B for `ops.ProxyNodes`; both login/heartbeat | PASS |
| Start both proxies | Both processes `/health/live` 200 | PASS |
| Domain + link | Created `go.ha.test`; verified via AdminApproval; created slug `training` -> `?course=1` | PASS (`Verified`, link created) |
| Publish v1 | Publish snapshot; both proxies pull via Node snapshot API and reload `links.json` | PASS: A 913 ms, B 86 ms, end-to-end 1,812 ms; LKG versions consistent |
| Update + publish v2 | Updated destination via `PUT` with ETag; publish version 2 | PASS: A 4,124 ms, B 70 ms, end-to-end 4,662 ms |
| Rollback to v1 | `POST /publish/rollback/1`; active version returns to 1 | PASS: A 4,772 ms, B 69 ms, end-to-end 5,061 ms; both serve `?course=1` |
| Publish after rollback (v3) | Updated destination to `?course=3`; publish returned version 3 | PASS: A 4,807 ms, B 80 ms, end-to-end 4,984 ms |
| Control-plane outage | Killed Management API process; sent 3 requests per proxy | PASS: 6/6 returned 302 to `?course=3`; API confirmed unreachable |
| Node restart from LKG with control plane down | Stopped Proxy A and restarted it while API was still down | PASS: live and served `?course=3` from persisted `links.json` in 91 ms; `/health/details` `snapshotVersion=3`, valid |
| Control-plane restart + publish v4 | Restarted API on same SQL DB; updated link to `?course=4`; publish version 4 | PASS: API `/health/ready` 200; A 1,407 ms, B 733 ms, end-to-end 2,686 ms; nodes reconnected and applied |
| Node failure (N-1) | Stopped Proxy B; requested link through Proxy A | PASS: A returned 302 `?course=4`; nodes listed via API |
| Node restart catch-up | Restarted Proxy B | PASS: live and caught up to version 4 in 107 ms |
| Invalid snapshot rejection | Tampered `links.json` on B (`course=4` -> `course=999`) without updating checksum | PASS: proxy log `Link snapshot rejected (checksum); keeping previous valid version 4.`; `/health/details` remained version 4 valid; proxy kept returning `?course=4` (not tampered); valid file restored and traffic stayed healthy |

Version numbers: `v1=1`, `v2=2`, `rollbackTo=1`, `v3=3`, `v4=4`.

## 3. Snapshot / Gateway / Links Consistency

After every successful publish/rollback propagation, the lab verified on both nodes that `TARA.Proxy.Host/lkg/links.json` envelope `version` equals `active.json` `version` and the published snapshot version (`lkgConsistent=true` in `ha-summary.json`). `/health/details` reported the same `snapshotVersion` and `snapshotValid=true`.

## 4. Defects Found and Fixed During HA Validation

1. **Node snapshot ETag ignored link-only changes.** Node snapshot ETag was `sha256` of reverse-proxy config only; updating a Link did not change it, so Node Agents received `304 Not Modified` and kept stale links. Fixed in `ProxyNodeSyncService`: ETag is now `"<version>-<sha256>"`, forcing pull for every immutable version (including rollback to an older version). Added regression test in `NodeSyncApiTests`.
2. **Node Agent cached ETag before applying snapshot.** `NodeManagementClient` set `_etag` before writing LKG/acking; a failed write could cause permanent 304. Fixed to commit ETag only after files and ack succeed.
3. **LKG watcher not started if `lkg` directory missing.** `LinkResolverPolicyProvider` now creates the LKG directory before constructing `FileSystemWatcher`; if creation fails it logs a warning as before.
4. **Concurrent LKG/snapshot replacement access denied.** `AtomicFile` uses unique temp files, write-through flush, retry on sharing/indexer locks and `FileShare.ReadWrite | Delete` for readers. Applied to link/gateway snapshot writers and readers.
5. **Environment variables were overridden by sandbox JSON files.** `AddTaraSandboxConfiguration` re-applies environment variables after sandbox JSON (standard precedence `appsettings < appsettings.Environment < environment`) so deployment overrides (e.g. `ConnectionStrings__TARA_DB`) work with `TARA_SANDBOX_ROOT`.

## 5. Limitations / Pending Production Validation

- Lab runs on one Windows host over loopback with HTTP; no real IIS/VIP/L4 load balancer, no real DNS/TLS, no multi-host network partition.
- SQL LocalDB single instance, not Always On/failover or backup/restore drill.
- Node polls at 5 s lab setting; worst-case propagation with production defaults is bounded by snapshot poll interval (15 s) + middleware watcher latency.
- Malformed snapshot test injected a checksum mismatch at runtime; full corrupt-file boot with fail-closed startup and operator recovery is partially covered (`node-restart-from-lkg-without-control-plane` covers valid LKG; invalid boot fallback readiness should be exercised in staging).
