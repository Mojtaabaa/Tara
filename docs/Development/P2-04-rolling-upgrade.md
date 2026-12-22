# P2-04 — Rolling upgrade and drain

## Proxy drain endpoint

On each proxy (loopback only):

- `POST /ops/drain` — marks readiness unhealthy (`/health/ready` → 503) while keeping `/health/live` alive until shutdown completes.

Used before stopping the Windows service during upgrades.

## Rolling upgrade (single service)

```powershell
# From extracted site-update package root:
.\deployment\WindowsService\Invoke-TaraRollingProxyUpgrade.ps1 `
  -InstallRoot "C:\inetpub\Tara" `
  -RepoRoot "C:\TaraUpdate\TARA-Site-Update-v0.1.3-*"

# Or via site update wrapper:
.\Update-TaraSite.ps1 -InstallRoot "C:\inetpub\Tara" -IncludeManagementApi `
  -RollingProxyUpgrade -ProxyHealthBaseUrl "http://127.0.0.1:5080"
```

Steps performed: ready check → drain → wait for unhealthy ready → `Update-TaraProxyService.ps1` (stop/replace/start) → ready check.

For **multiple physical nodes**, run the script on each host (or automate per-node) while VIP/LB excludes drained backends (`P2-01-vip-ha-lab.md`).

## Configuration rollback (control plane)

Re-activate a previously published snapshot version (rewrites LKG + `EnvironmentStates`):

```http
POST /api/v1/environments/{environmentId}/publish/rollback/{version}
Authorization: Bearer {admin-token}
```

Nodes pull the active version via snapshot sync after rollback.

## Production settings

- `HostOptions.ShutdownTimeout` — default 30s on proxy (`Program.cs`).
- Drain + LB health: point VIP health probe at `/health/ready` to respect drain.