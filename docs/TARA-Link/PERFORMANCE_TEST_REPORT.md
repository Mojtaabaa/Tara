# Performance Test Report — TARA Link L1.1

> Date: 2026-12-27 (UTC)  
> Result: **Local bounded load profiles executed and PASSED (0 failures)**  
> Scope: local lab capacity smoke only — **not production sizing**, no TLS/WAN/HA cluster load, no k6 high-scale run.

## 1. Tooling & Method

- `k6` was not installed on this host (`Get-Command k6` empty); no new package was added. Existing `scripts/Run-P6K6CapacitySmoke.ps1` remains available for environments with k6.
- Implemented a dependency-free Node.js load client: `scripts/link-load-client.mjs` + runner `scripts/Run-TaraLinkL1LoadTest.ps1`.
- Runner starts real built processes:
  - `TARA.Management.API.dll` on `127.0.0.1:5296` (InMemory DB, isolated temp sandbox, Link enabled, PublicScheme http, Production approval disabled).
  - `TARA.Proxy.Host.dll` on `127.0.0.1:5281` (Link Resolver enabled, analytics disabled, rate limit disabled for pure resolver capacity, Node Agent disabled).
- Creates and verifies domain `go.load.test`, creates slug `load` -> `http://dest.load.test:5299/landing?course=load`, publishes snapshot v1, confirms `302` via Host header, then runs keep-alive HTTP/1.1 clients with warmup 2 s followed by measured window.
- Every response must be `302` with Location containing `course=load`; latency measured per request; no failures tolerated (`failedRequests == 0`).

Command example:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1LoadTest.ps1 -SkipBuild -Concurrency 50 -DurationSeconds 15 -WarmupSeconds 2
```

## 2. Actual Results

| Profile | Concurrency | Measured window | Total requests | Success | Failed | Throughput | Avg | P50 | P95 | P99 | Max |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `load-link-redirect-c50-20261227-180816.json` | 50 | 15 s (+2 s warmup) | 23,524 | 23,524 | 0 | 1,565.95 req/s | 31.90 ms | 29.00 ms | 54.59 ms | 82.17 ms | 149.32 ms |
| `load-link-redirect-c100-20261227-180853.json` | 100 | 20 s (+2 s warmup) | 31,813 | 31,813 | 0 | 1,587.62 req/s | 62.93 ms | 59.01 ms | 94.59 ms | 141.53 ms | 242.47 ms |

- Both runs: status distribution `{"302": <all>}`, error distribution `{}`.
- Observed throughput plateaued around ~1.56–1.59k req/s at 50→100 concurrency on this single-host loopback lab (Node client and server CPU-bound on same machine), with latency increasing from queueing at 100 concurrency.
- Artifact results: `artifacts/TARA-Link-Load/load-link-redirect-c50-20261227-180816.json`, `artifacts/TARA-Link-Load/load-link-redirect-c100-20261227-180853.json`.

## 3. HA Propagation Timing (from HA lab; 5 s poll lab config)

| Operation | Proxy A observed | Proxy B observed | End-to-end |
| --- | --- | --- | --- |
| Publish v1 (new link) | 913 ms | 86 ms | 1,812 ms |
| Update + publish v2 | 4,124 ms | 70 ms | 4,662 ms |
| Rollback to v1 | 4,772 ms | 69 ms | 5,061 ms |
| Publish after rollback v3 | 4,807 ms | 80 ms | 4,984 ms |
| API restart + publish v4 | 1,407 ms | 733 ms | 2,686 ms |
| Node restart from LKG | 91 ms (boot) | 107 ms (catch-up) | n/a |

Propagation is bounded by Node Agent snapshot poll (5 s in lab; default 15 s) and FileSystemWatcher debounce/read; not a hot-path latency.

## 4. Pending / Not Executed

- **500 / 1000 RPS and 10k capacity profiles**: Pending; requires staging/approved environment and k6 or dedicated load generator. Do not claim these from the local ~1.59k req/s loopback result.
- **Production-like TLS/WAN/HA load with analytics ingestion enabled**: Pending.
- **Distributed rate limiter / Redis (L2)**: not in scope, forbidden in L1 hot path.
- **Long-running performance soak (24 h)**: see `SOAK_TEST_REPORT.md`; 24 h execution Pending (only 30 s harness validation was run).

## 5. Interpretation

The local profiles demonstrate stable resolver throughput with zero errors under 50 and 100 concurrent keep-alive clients, and provide a repeatable baseline script. They are capacity smoke evidence only, not an SLA or production capacity sign-off.

## L1.2 Fixed Arrival Rate Performance Results (2026-12-27)

> Status: **Local constant-arrival-rate profiles executed with real Proxy Host process(es) and built artifacts; official staging/HTTPS/multi-host profiles remain PENDING.**  
> Tool: `scripts/link-constant-rate-client.mjs` + `scripts/Run-TaraLinkL1RateTest.ps1` (dependency-free Node open-loop scheduler; k6 not installed). Target RPS is fixed arrival rate, **not** concurrency/VU count. Warmup, steady state and cooldown phases are reported; benchmark metrics below are steady-state unless noted. Results in `artifacts/TARA-Link-Load/rate-*.json`.

### 1. Test Method & Metrics

- Each request is scheduled at a fixed interval (`1000 / TargetRps` ms), including when previous requests are still in flight (open loop); `MaxInflight` cap drops iterations if required (counted as `droppedIterations`), showing overload rather than hiding it.
- Every response must match expected status/redirect location (`302` + `course=load` for Link; `200` for YARP route); requests timed out at 5 s default.
- Per-run metrics captured: target/achieved RPS, scheduled/completed iterations, dropped iterations, successful/failed counts, error rate, status/error distribution, P50/P95/P99/max latency; process CPU time delta, working set, private memory, threads/handles; Prometheus runtime metrics (GC collections, GC heap allocated, thread-pool threads, Kestrel connections, Tara Link counters); analytics queue depth (immediate and after 1.5 s drain) and events dropped; publish-during-load API status; host adapter counters were also saved but are host-wide (not per-process) and not used for sizing claims.

### 2. Steady-State Results (local Windows single host, loopback HTTP)

| Scenario / run file | Target RPS | Achieved RPS | Dropped | OK / Fail | Error % | P50 ms | P95 ms | P99 ms | Max ms | Proxy CPU Δ s | Proxy RSS MB | GC collections (before→after) | ThreadPool threads (before→after) | Analytics queue (immediate→settled) | Events dropped | Other |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Link, 1 node, analytics off — `rate-link-100rps-1node-analytics-off-20261227-203629.json` | 100 | 100 | 0 | 1000 / 0 | 0 | 1.38 | 3.60 | 12.21 | 26.56 | 3.968 (steady+warmup+cooldown) | 97.3 | 3→4 | 5→5 | n/a (off) | 0 | 3 s warmup, 10 s steady, 2 s cooldown |
| Link, 1 node, analytics off — `rate-link-500rps-1node-analytics-off-20261227-203711.json` | 500 | 500 | 0 | 7500 / 0 | 0 | 2.23 | 4.60 | 7.86 | 30.60 | 7.359 | 95.2 | 3→18 | 5→12 | n/a (off) | 0 | 3 s warmup, 15 s steady, 2 s cooldown |
| Link, 1 node, analytics off — `rate-link-1000rps-1node-analytics-off-20261227-203746.json` | 1000 | 1000 | 0 | 15000 / 0 | 0 | 3.41 | 9.90 | 14.65 | 50.93 | 14.532 | 96.6 | 3→36 | 5→14 | n/a (off) | 0 | 3 s warmup, 15 s steady, 2 s cooldown |
| Link, 1 node, analytics off — `rate-link-2000rps-1node-analytics-off-20261227-204033.json` | 2000 | 2000 | 0 | 20000 / 0 | 0 | **2130.22** | **2657.57** | **2830.17** | 2910.70 | 20.406 | 265.2 | 3→17 | 5→20 | n/a (off) | 0 | 2 s warmup, 10 s steady, 1 s cooldown; severe queueing at local saturation |
| Link, 1 node, analytics **on** — `rate-link-500rps-1node-analytics-on-20261227-204258.json` | 500 | 500 | 0 | 5000 / 0 | 0 | 2.63 | 4.83 | 6.76 | 24.39 | 7.281 | 119.3 | 3→8 | 5→12 | 288→0 | 0 | post-fix dispatcher |
| Link, 1 node, analytics **on** — `rate-link-1000rps-1node-analytics-on-20261227-204523.json` | 1000 | 1000 | 0 | 10000 / 0 | 0 | 3.40 | 19.58 | 57.30 | 113.68 | 15.718 | 120.6 | 3→18 | 5→18 | 218→0 | 0 | post-fix dispatcher |
| Link, **2 proxy nodes**, 500 RPS — `rate-link-500rps-2node-analytics-off-20261227-204336.json` | 500 | 500 | 0 | 5000 / 0 | 0 | 1.98 | 5.29 | 14.73 | 62.95 | 8.625 (sum 2 procs) | 104.5 + 102.6 | 6→10 (sum) | 10→18 (sum) | 0→0 per node | 0 | client alternated targets across ports 5481/5482 |
| Link, 1 node, **publish during load** — `rate-link-500rps-1node-analytics-off-publish-20261227-204412.json` | 500 | 500 | 0 | 5000 / 0 | 0 | 2.65 | 5.53 | 13.84 | 41.66 | 7.282 | 105.4 | 3→8 | 5→11 | n/a | 0 | publish at T+7 s returned HTTP 200 version 2 in 119.17 ms; 0 request failures |
| **Mixed** 50% Link 302 + 50% YARP 200 — `rate-mixed-500rps-1node-analytics-off-20261227-204447.json` | 500 | 500 | 0 | 5000 / 0 (2500×302, 2500×200) | 0 | 3.10 | 9.91 | 14.46 | 47.90 | 12.328 | 123.2 | 3→15 | 5→14 | n/a | 0 | normal YARP route + Link resolver together |
| **YARP baseline** (Link resolver disabled, 500 RPS) — `rate-yarp-baseline-500rps-1node-analytics-off-20261227-203956.json` | 500 | 500 | 0 | 5000 / 0 | 0 | 3.08 | 16.13 | 31.93 | 59.18 | 17.578 | 110.4 | 3→30 | 4→10 | n/a | 0 | same YARP route to destination server |
| **YARP with Link resolver enabled** (non-link host passes through, 500 RPS) — `rate-yarp-with-link-500rps-1node-analytics-off-20261227-204712.json` | 500 | 500 | 0 | 5000 / 0 | 0 | 3.15 | 12.44 | 24.37 | 71.56 | 16.328 | 109.3 | 3→31 | 5→16 | n/a | 0 | comparable latency; no regression observed |
| Link, 5000 RPS local attempt — `rate-link-5000rps-1node-analytics-off-20261227-204559.json` | 5000 | 4114.4 (completed/5 s; includes failures) | 4429 | 1634 / 18938 | **93.46%** | 10566 | 12048 | 12086 | 12098 | 21.641 | 581.3 | 3→20 | 5→15 | n/a | 0 | 18,471 timeouts + 467 ECONNREFUSED; **local host capacity exceeded, not a valid capacity result** |

Notes:
- CPU delta/GC/ThreadPool are from Prometheus/process snapshots across the whole warmup+steady+cooldown run; RSS is after test (includes cold-start growth; soak required for leak detection).
- Network host adapter before/after was recorded in JSON but is not isolated to the Proxy; no per-process network metric is emitted by current instrumentation. GC/thread-pool Prometheus names are `dotnet_gc_collections_total` and `dotnet_thread_pool_thread_count_total` (not the older `process_runtime_*` name guessed in earlier scripts).
- `tara_link_requests_total` / `tara_link_redirects_total` counters matched traffic (e.g. 1000-steady 500 RPS profile: 7,500 steady + warmup/cooldown totals in JSON).

### 3. P95 / P99 and Bottleneck Analysis

- 100 → 500 → 1000 RPS: latency grows gently (P95 3.60 → 4.60 → 9.90 ms; P99 12.21 → 7.86 → 14.65 ms) while throughput increases proportionally; no dropped iterations/errors. Good linear region for local single-node lab.
- **2000 RPS local:** throughput target was scheduled 20,000 iterations in 10 s with 0 errors/drops, but P50 jumped to 2,130 ms and P95 2,657 ms; this is **not** healthy scaling. The open-loop scheduler queued work faster than the single host/process/Node client could complete; memory rose to 265 MB. Bottleneck in this lab is shared-host Node client + single Kestrel/Proxy process/GC/scheduler (not isolated on separate load generator/network). Treat 2000 RPS local as saturation evidence requiring staging investigation (separate load generator, CPU/GC profiling, Kestrel/thread-pool tuning, analytics/rate-limit config) before any capacity claim.
- **5000 RPS local:** host/backlog exceeded 5 s timeout and connection limits; 93.46% errors, 4,429 dropped scheduled iterations, 581 MB RSS. This is expected local capacity failure, not production behavior; official 5000 RPS must run in staging with adequate client/server capacity.
- **YARP baseline vs Link enabled (500 RPS):** P95 16.13 vs 12.44 ms, P99 31.93 vs 24.37 ms (no regression within noise; both 0 errors). This is the before/after comparison for normal YARP traffic; HTTPS/VIP/multi-host comparison remains Pending staging.
- **Analytics dispatcher bottleneck found and fixed:** before fix, at 500 RPS queue reached 4,095 immediately and 3,695 after 1.5 s (dispatcher capped at ~200 events/s due unconditional post-batch 1 s sleep). Fixed idle-only delay; after fix 500 RPS queue 288→0 and 1000 RPS queue 218→0, 0 event drops, no redirect latency regression. This validates the analytics active path at local 500/1000 RPS.
- **2-node / publish / mixed:** predictable linear behavior at 500 RPS with 0 errors; publish during load returned 200 v2 without failed requests (atomic LKG reload worked).

### 4. Pending Official Performance Work (staging)

- Execute fixed arrival rate 100 / 500 / 1000 / 2000 / 5000 RPS on real staging topology (separate load generator/k6 or Node client, HTTPS, real SQL, 1 node and 2 nodes, analytics on/off, normal YARP traffic, publish during load, compare LB with Link disabled/enabled).
- Capture per-node CPU/RAM/GC/thread pool/network (NIC counters on proxy hosts), analytics ingestion rate/DB growth and queue/drop counters; verify p95/p99 SLO thresholds with Product/Operations.
- Investigate 2000/5000 RPS saturation root cause with profiling before Production approval; do not claim production capacity from local loopback results.
