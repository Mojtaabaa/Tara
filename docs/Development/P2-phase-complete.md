# Phase 2 — SRS complete (evidence index)

Phase 2 acceptance items from `02_SRS.md` are covered by the following automation and runbooks.

| ID | Evidence |
| --- | --- |
| P2-01 | `Run-P2HaLabSmoke.ps1` (N-1 lab); `Test-TaraVipBackends.ps1`; `P2-01-vip-production-runbook.md` |
| P2-02 | `P2-02-node-sync.md`, node agent + APIs |
| P2-03 | `Invoke-TaraControlPlaneFailover.ps1`, `ops-audit` JSONL, `P2-03-active-passive.md` |
| P2-04 | `Invoke-TaraRollingProxyUpgrade.ps1`, `Run-P2OpsDrainSmoke.ps1`, `P2-04-rolling-upgrade.md` |
| P2-05 / P2-06 | `P2-05-06-resilience.md`, `Run-P2ResilienceSmoke.ps1` |
| P2-07 | Balancing policies + `P2-07-balancing.md` |
| P2-08 | Backup/restore scripts, chaos smokes, `P2-08-backup-chaos.md` |
| Node mTLS | `P2-node-mtls.md`, `Import-TaraNodeClientCertificate.ps1`, `Run-P2NodeMtlsSmoke.ps1` |

## Recommended pilot gate (Phase 2 sign-off)

```powershell
.\scripts\Run-P1PilotGate.ps1 `
  -IncludeSmoke `
  -IncludeP2Smoke `
  -IncludeP2HaLab `
  -IncludeP2MtlsSmoke `
  -IncludeP2DrainSmoke `
  -IncludeP2ChaosSmoke `
  -IncludeP2ChaosExtended `
  -IncludeP2RestoreDrill
```

Production cutover additionally archives `Test-TaraVipBackends` output and failover `ops-audit` files.

**Phase 3** may start per `02_SRS.md` (gateway security, rate limits, outbox, …).