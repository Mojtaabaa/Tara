# P2-03 — Active-Passive failover (TC-P2-03)

SRS: سوییچ با **runbook** و عملیات **CLI مجاز** + audit.

## Roles

| Host | Services | Notes |
| --- | --- | --- |
| **Active** | `TARA.Management.API`, `TARA.Proxy`, IIS `TARA.Console` (optional) | Serves production |
| **Standby** | Same install layout; services **stopped** | Same SQL connection string; sandbox/LKG kept in sync (packages, backup) |

## Automated CLI

Script (elevated PowerShell on each host):

`deployment\WindowsService\Invoke-TaraControlPlaneFailover.ps1`

| Action | Where | Effect |
| --- | --- | --- |
| `Status` | Either | Service state + `/health/ready` |
| `DemoteActive` | Current active | Drain proxy → stop proxy, API, optional IIS |
| `PromoteStandby` | Standby | Start API → ready → start proxy → ready → optional IIS |

Audit log (JSONL, daily file):

`{InstallRoot}\ops-audit\operations-YYYYMMDD.jsonl`

### Cutover sequence

1. **Active:**  
   `.\deployment\WindowsService\Invoke-TaraControlPlaneFailover.ps1 -Action DemoteActive -IncludeIisConsole`
2. **Network:** Move VIP/DNS to standby IP (manual per your NLB/DNS runbook — `P2-01-vip-production-runbook.md`).
3. **Standby:**  
   `.\deployment\WindowsService\Invoke-TaraControlPlaneFailover.ps1 -Action PromoteStandby -IncludeIisConsole`
4. Verify Console login and published version; archive audit files from both hosts.

Use `-WhatIf` / `-Confirm` (default under `SupportsShouldProcess`) before destructive steps.

## Sync before failover

- Apply same site update package on standby (`Update-TaraSite.ps1`).
- `Backup-TaraSandbox.ps1` before major changes; `Restore-TaraSandbox.ps1` for drill (`Run-P2RestoreDrillSmoke.ps1`).

## API audit

Configuration changes through Console/API continue to land in SQL `audit.AuditLogs`. Operations CLI audit complements host-level promotion/demotion that bypasses the Management API.