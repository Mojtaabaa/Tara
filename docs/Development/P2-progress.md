# Phase 2 — progress

| ID | Status | Notes |
|----|--------|--------|
| P2-02 | Done | Node APIs, dev JWT, agent, ACK/ETag — `P2-02-node-sync.md` |
| P2-04 | Done | Drain, rolling script, publish rollback — `P2-04-rolling-upgrade.md` |
| P2-01 | Done | Lab smoke + production VIP runbook + `Test-TaraVipBackends.ps1` |
| Runtime health | Done | `GET /environments/{envId}/health` |
| P2-05 | Done | Circuit breaker — `P2-05-06-resilience.md` |
| P2-06 | Done | Safe retry + idempotency — `Run-P2ResilienceSmoke.ps1` |
| P2-07 | Done | `IpHash`, `ConsistentHash`, `WeightedLeastRequests`, WRR — `P2-07-balancing.md` |
| P2-03 | Done | `Invoke-TaraControlPlaneFailover.ps1` + `P2-03-active-passive.md` |
| P2-08 | Done | Backup/restore/chaos smokes — `P2-08-backup-chaos.md` |
| Node mTLS | Done | DB + UI + enterprise import — `P2-node-mtls.md` |

**Phase 2 SRS:** complete — index `P2-phase-complete.md`.

## فاز ۳

شروع مجاز — `02_SRS.md` فاز ۳.

Pilot (فاز ۲):

`Run-P1PilotGate.ps1 -IncludeSmoke -IncludeP2Smoke -IncludeP2HaLab -IncludeP2MtlsSmoke -IncludeP2DrainSmoke -IncludeP2ChaosSmoke -IncludeP2ChaosExtended -IncludeP2RestoreDrill`