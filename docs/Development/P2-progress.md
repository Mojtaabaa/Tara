# Phase 2 — progress

| ID | Status | Notes |
|----|--------|--------|
| P2-02 | Done (MVP) | Node APIs, dev JWT, agent, ACK/ETag — see `P2-02-node-sync.md` |
| P2-04 | Done (MVP+) | Drain endpoint `/ops/drain`, rolling script, publish rollback — `P2-04-rolling-upgrade.md` |
| P2-01 | Done (lab) | Node registration; `Run-P2HaLabSmoke.ps1` + `P2-01-vip-ha-lab.md` (TC-P2-01 N-1) |
| Runtime health | Done (MVP) | `GET /environments/{envId}/health` — nodes + destination inventory |
| P2-05 | Done (MVP) | Per-destination circuit breaker + cooldown — see `P2-05-06-resilience.md` |
| P2-06 | Done (MVP+) | Safe retry + idempotency guard؛ smoke POST در `Run-P2ResilienceSmoke.ps1` |
| Probe reports | Done (MVP) | YARP health via heartbeat → `ops.NodeDestinationHealth` → runtime health API |
| P2 smoke | Done | Resilience, HA lab, mTLS; pilot gate flags |
| Health aggregate | Done (MVP) | Env status merges node sync + destination probe inventory |
| Site update package | Done | `Build-TaraSiteUpdatePackage.ps1` + `Update-TaraSite.ps1` |
| Outlier detection | Done (MVP) | Rolling error-rate / latency window → ejection + `OutlierEjected` health |
| Node mTLS | Done (prod MVP) | DB thumbprint + Console UI; config fallback; `DisableJwtNodeLogin` — `P2-node-mtls.md` |
| P2-07 | Done (MVP) | `IpHash`, `ConsistentHash`, `WeightedLeastRequests`, WRR — `P2-07-balancing.md` |
| P2-03 | Doc / manual | `P2-03-active-passive.md` — automated CLI backlog |
| P2-08 | Partial | `Backup-TaraSandbox.ps1`, `Run-P2ChaosSmoke.ps1` — سناریوهای گسترده‌تر backlog |

## فاز ۲ — باقی‌مانده برای «کامل» SRS

| شناسه | باقی‌مانده |
| --- | --- |
| P2-01 | VIP/L4 production runbook با LB واقعی (فراتر از lab smoke) |
| P2-03 | CLI سوئیچ Active-Passive + audit |
| P2-08 | Chaos/restore drill گسترده (SQL، چند نود) |
| mTLS | CA سازمانی و بهره‌برداری HSM |

## فاز ۳

شروع پس از بستن موارد بالا — `02_SRS.md` فاز ۳ (rate limit، gateway security، outbox، …).

Pilot: `Run-P1PilotGate.ps1 -IncludeSmoke -IncludeP2Smoke -IncludeP2HaLab -IncludeP2MtlsSmoke -IncludeP2DrainSmoke -IncludeP2ChaosSmoke`