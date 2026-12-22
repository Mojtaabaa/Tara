# Phase 2 — progress

| ID | Status | Notes |
|----|--------|--------|
| P2-02 | Done (MVP) | Node APIs, dev JWT, agent, ACK/ETag — see `P2-02-node-sync.md` |
| P2-04 | Done (MVP) | Readiness unhealthy on drain; heartbeat reports `Degraded` during shutdown |
| P2-01 | Partial | Node registration (Admin API + Console `nodes.vue`); VIP/L4 lab TBD |
| Runtime health | Done (MVP) | `GET /environments/{envId}/health` — nodes + destination inventory |
| P2-05 | Done (MVP) | Per-destination circuit breaker + cooldown — see `P2-05-06-resilience.md` |
| P2-06 | Done (MVP) | Bounded safe retry (`Tara:SafeRetry`) on 502/503/504 when `Tara.RetryAllowed` |
| Probe reports | Done (MVP) | YARP health via heartbeat → `ops.NodeDestinationHealth` → runtime health API |
| P2 smoke | Done | `scripts/Run-P2ResilienceSmoke.ps1`; pilot gate `-IncludeP2Smoke` |
| Health aggregate | Done (MVP) | Env status merges node sync + destination probe inventory |
| Site update package | Done | `Build-TaraSiteUpdatePackage.ps1` + `Update-TaraSite.ps1` |
| Outlier detection | Done (MVP) | Rolling error-rate / latency window → ejection + `OutlierEjected` health |

## Next backlog candidates

- Outlier detection — tune thresholds / smoke in pilot gate
- ~~Report circuit-open state in health API (proxy → heartbeat)~~ Done — `CircuitOpen` destination status
- P2-01 VIP/L4 lab and TC-P2-01
- mTLS for node role (OpenAPI `NodeMTLS`)