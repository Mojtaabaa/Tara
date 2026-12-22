# P2-01 — VIP / L4 HA lab (TC-P2-01)

Acceptance (SRS): قطع یک Node با ورودی افزونه؛ ظرفیت **N-1** تأیید شود.

## What TARA provides

- **Independent proxy nodes** — each runs `TARA.Proxy.Host` as `TARA.Proxy` with local `sandbox` / LKG.
- **Management** — register multiple nodes per environment; snapshot sync via Node Agent.
- **VIP/L4** — **not** part of the product binary; use customer NLB, F5, Windows NLB, or cloud LB in front of proxy Kestrel ports.

## Automated lab smoke (dev machine)

Simulates failover by stopping one of two proxies on different ports:

```powershell
.\scripts\Run-P2HaLabSmoke.ps1
```

| Step | Meaning |
|------|---------|
| Start `mock-1`, proxy **5081** and **5082** | Two data-plane nodes, same sandbox routes |
| Ping both nodes | Active-Active paths work |
| Stop 5081 | Single node loss |
| Ping 5082 | N-1 capacity |

Optional in pilot gate:

```powershell
.\scripts\Run-P1PilotGate.ps1 -IncludeP2Smoke -IncludeP2HaLab
```

## Production runbook

Full L4/VIP operations: **`P2-01-vip-production-runbook.md`** and `Test-TaraVipBackends.ps1`.

## Production-style checklist

1. Install two (or more) hosts with `Install-TaraSite.ps1` (same published config via Control Plane).
2. Place **VIP/L4** in front of proxy HTTP(S) listeners (e.g. `5080` or TLS-terminated 443).
3. Register each proxy in Console → nodes; verify heartbeat and applied version.
4. Drain/stop one Windows service `TARA.Proxy`; confirm VIP sends traffic only to healthy backends (active health from LB or TARA `/health/ready`).
5. Restore node; confirm re-admission to pool.

## DNS

- **Public** hostname points to VIP, not individual proxy IPs.
- Management API and Console remain on admin network (see `tara-architecture.html`).