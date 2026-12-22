# P2-03 — Active-Passive (backlog note)

MVP documents the **operational pattern**; automated failover CLI is not yet productized.

## Intended model

- **Active** Management API + proxy nodes serve traffic.
- **Standby** hosts keep sandbox + binaries in sync; API connection string points to same SQL; services **stopped** until promotion.

## Manual promotion (today)

1. Drain/stop active proxy tier (`P2-04-rolling-upgrade.md`).
2. Start services on standby (`services.msc` or `Start-Service TARA.Proxy`).
3. Update DNS/VIP to standby endpoints.
4. Verify `/health/ready` and console publish version.

Future: `Invoke-TaraControlPlaneFailover.ps1` with guarded steps and audit log.