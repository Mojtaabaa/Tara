# P0-04 — Performance baseline (PoC)

| Field | Value |
|-------|--------|
| Backlog | P0-04 |
| Test case | TC-P0-04 |
| Generated (UTC) | 2026-12-21 10:49:35 |
| Tool | `scripts/Run-P0Benchmark.ps1` |

## Environment

| Item | Value |
|------|--------|
| OS | Microsoft Windows 10 Enterprise |
| CPU | Intel(R) Core(TM) i5-3470 CPU @ 3.20GHz |
| RAM | 23.8 GB |
| .NET SDK | 10.0.202 |
| Workload | GET `/api/ping` JSON, no TLS, loopback |
| Iterations | 300 (warmup 30) |
| Proxy | YARP 2.3.0, path `/service-b` → mock |

## Latency (ms) — client-side (curl)

| Path | Min | Mean | P50 | P95 | P99 | Max |
|------|-----|------|-----|-----|-----|-----|
| Direct mock | 16.16 | 33.83 | 20.15 | 85.61 | 217.89 | 711.32 |
| Via YARP | 17.00 | 25.35 | 21.21 | 45.42 | 96.96 | 165.70 |
| **Overhead (proxy − direct)** | — | — | 1.06 | -40.19 | -120.93 | — |

## NFR-02 engineering targets (not contractual SLA)

| Metric | Target (SRS) | This run |
|--------|----------------|----------|
| Proxy overhead P95 | ≤ 5 ms | -40.19 ms |
| Proxy overhead P99 | ≤ 10 ms | -120.93 ms |

**Interpretation:** Loopback, tiny payload, single client, **curl process spawn** per request — high jitter. Overhead = difference of percentiles (not percentile of differences); negative tail values can occur when the direct path is noisier. **Do not treat this run as NFR-02 pass/fail.** Production baseline needs Windows Server 2022, TLS, agreed payload, and k6/NBomber per `06_Test_Plan.md`.

## Not measured in this script

- HTTP/2 explicit ALPN matrix (TC-P0-02 partial)
- 10k RPS / 20k connections (NFR-03)
- 24h soak (P1-20)

## Reproduce

```powershell
C:\Projects\Tara\scripts\Run-P0Benchmark.ps1 -Iterations 500 -Warmup 50
```