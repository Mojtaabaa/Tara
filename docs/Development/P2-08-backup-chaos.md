# P2-08 — Backup, restore, chaos (TC-P2-08)

SRS: بازیابی نسخه و گواهی؛ قطع SQL / Node / Control Plane.

## Backup / restore

| Script | Purpose |
| --- | --- |
| `scripts/Backup-TaraSandbox.ps1` | Zip `sandbox` (routes, LKG, appsettings) |
| `scripts/Restore-TaraSandbox.ps1` | Restore zip; preserves prior sandbox as `sandbox-pre-restore-*` |
| `deployment\WindowsService\TaraWindowsService.Common.ps1` | `Backup-TaraSandbox` folder copy during service uninstall |

**Certificates** are not in SQL: backup PFX / document thumbprints in Console. Enterprise import: `Import-TaraNodeClientCertificate.ps1`.

## Automated evidence

| Script | Scenario |
| --- | --- |
| `Run-P2ChaosSmoke.ps1` | API stopped → proxy stays live → API restart |
| `Run-P2ChaosExtendedSmoke.ps1` | API down + proxy A stopped → proxy B (N-1); LocalDB stop → proxy live; SQL restart → API recovery |
| `Run-P2RestoreDrillSmoke.ps1` | Corrupt LKG → restore zip → route works |

Pilot gate:

```powershell
.\scripts\Run-P1PilotGate.ps1 -IncludeP2ChaosSmoke -IncludeP2ChaosExtended -IncludeP2RestoreDrill
```

## Production drill (quarterly)

1. `Backup-TaraSandbox.ps1` on each proxy node.
2. Controlled drain + remove one node from VIP (`P2-01-vip-production-runbook.md`).
3. Restore sandbox on lab host from production zip; verify read-only route smoke.
4. Failover drill: `Invoke-TaraControlPlaneFailover.ps1` (`P2-03-active-passive.md`).
5. Archive smoke JSON from pilot gate + ops-audit JSONL.

## SQL outage

- **Data plane** continues on LKG when Control Plane or SQL is unavailable (`Run-P2ChaosExtendedSmoke.ps1`).
- **Management** requires SQL; plan Active-Passive API host or SQL HA outside TARA product scope.