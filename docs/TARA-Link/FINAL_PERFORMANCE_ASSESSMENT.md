# Final Performance Assessment - TARA Link RC (RC-09)

> Method: real local Management API + Proxy Host + destination server, loopback HTTP, Node.js constant-arrival-rate client (`scripts/link-constant-rate-client.mjs` via `Run-TaraLinkL1RateTest.ps1`), single machine (4 logical CPUs reported by process metrics), warmup 3 s / steady 8 s / cooldown 2 s, timeout 3000 ms. **Local loopback measurements only; not Production capacity.** Baseline prior numbers were from different durations/machine state; do not compare as exact apples-to-apples without noting differences.

## 1. Actual RC Results (Ordinary Redirect, Analytics Off, 1 Proxy)

| Target RPS | Achieved RPS | Scheduled / Completed | Dropped | OK / Failed | P50 ms | P95 ms | P99 ms | Max ms | Proxy CPU sec (delta) | Proxy WS MB after |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 100 | 100 | 800 / 800 | 0 | 800 / 0 | 1.24 | 1.71 | 2.30 | 12.04 | 4.09 | 101 |
| 500 | 500 | 4000 / 4000 | 0 | 4000 / 0 | 2.20 | 4.10 | 5.41 | 13.06 | 7.56 | 110.8 |
| 1000 | 1000 | 8000 / 8000 | 0 | 8000 / 0 | 3.93 | 10.69 | 13.33 | 15.35 | 9.38 | 99.5 |
| 2000 | 2000 | 16000 / 16000 | 0 | 16000 / 0 | 80.08 | 536.42 | 588.99 | 627.24 | 14.11 | 151.8 |

### Analytics On (1 Proxy, 1000 RPS)
| Target RPS | Achieved | OK / Failed | Dropped | P50 | P95 | P99 | Max |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1000 | 1000 | 8000 / 0 | 0 | 3.22 | 8.98 | 10.82 | 13.58 |

Evidence artifacts (ignored): `artifacts/TARA-Link-Load/rate-link-100rps...`, `500rps...`, `1000rps...analytics-off`, `2000rps...analytics-off`, `1000rps...analytics-on` (JSON includes process metrics, Prometheus samples, network, analytics health).

## 2. Analysis of 2000 RPS Degradation

- Reproduction: baseline reported severe collapse at 2000 RPS (P95 ~2657 ms) and failure at 5000 RPS. In RC local run, 2000 RPS was **achieved without errors/drops** under short 8 s steady window with 3000 ms timeout, but latency degraded sharply: P95 536 ms vs 10.7 ms at 1000 RPS (~50x), P50 80 ms, max 627 ms.
- Observed signals: Proxy process CPU delta 14.11 CPU seconds across ~11 s measured run (~1.3 cores consumed) on a 4-logical-CPU host shared with Management API, load generator and destination server; working set rose to ~152 MB after 2000 RPS run vs ~100-111 MB at lower rates; no request errors; analytics queue dropped=0, queue depth 0; Kestrel queued connections 0 in sampled before/after metrics.
- Likely local bottleneck: single-host CPU contention/scheduling and loopback client+server competition rather than a single SQL/Redis/RabbitMQ dependency (analytics off and hot path uses in-memory snapshot only). The latency curve (sharp queueing between 1000 and 2000 RPS) indicates saturation of available CPU/thread scheduling on the shared host; cannot separate load-generator capacity from Proxy/Kestrel capacity without a second host or cProfile/perf counters (not available in this environment).
- No runtime/IIS/Kestrel/SQL configuration changes were made because no isolated server-side evidence identified a safe tuning change; changing based only on loopback numbers would violate evidence-based rule.
- **Owner decision required**: treat 2000 RPS latency under local loopback as saturation threshold until dedicated multi-host staging load test (`LINK-OPS-008`) determines real capacity/SLO; 5000 RPS local test not executed (baseline failed; local environment not suitable for capacity guarantee).

## 3. Profile Coverage Matrix (RC-09 requested profiles)

| # | Profile | Executed in RC | Result / Status |
| --- | --- | --- | --- |
| 1 | Ordinary Redirect | Yes (100/500/1000/2000 RPS) | Locally measured above |
| 2 | Redirect without Analytics | Yes (same runs analytics off) | Locally measured above |
| 3 | Redirect with Analytics | Yes (1000 RPS analytics on) | Locally measured; 8000/8000 ok, P95 8.98 ms |
| 4 | Smart Routing | Not separately load-profiled in RC; L3 functional/proxy/E2E tests pass; existing baseline was functional | Pending dedicated staging profile |
| 5 | Round Robin | Same as above; per-node state limitation documented | Pending dedicated staging profile |
| 6 | Weighted Routing | Same | Pending dedicated staging profile |
| 7 | A/B Routing | Same | Pending dedicated staging profile |
| 8 | Health-Based Routing | Same | Pending dedicated staging profile |
| 9 | Password-Protected Link | Not load-profiled; L2 functional/proxy/E2E tests pass | Pending dedicated staging profile |
| 10 | Single-Use Link | Not load-profiled; SQL concurrency tests pass | Pending dedicated staging profile |
| 11 | Limited-Use Link | Not load-profiled; SQL concurrency tests pass | Pending dedicated staging profile |
| 12 | Concurrent Control Plane Activity | HA lab publish/rollback during local lab; `PublishDuringLoad` rate option not executed in RC run | Partially covered functionally; load profile Pending |

## 4. Acceptance Assessment

- No confirmed CPU/thread/memory/SQL/Redis/Kestrel tuning change made without measurement; no hot-path dependency introduced in RC (claims/leases only in Control Plane workers/quota paths).
- No unbounded queue growth observed in sampled analytics health/prometheus; memory after load did not demonstrate unbounded growth in short runs; 24h soak still Pending (`LINK-OPS-009`).
- 2000 RPS latency regression/saturation from baseline is reproduced/assessed but root isolation between load generator and server requires dedicated multi-host staging load test; **Pending owner decision / Staging validation**. Local results are not Production capacity guarantees.
- 5000 RPS and formal HTTPS/multi-host profiles not executed in RC; Pending `LINK-OPS-008`.
