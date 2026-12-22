# P2-01 — VIP / L4 production runbook

SRS: HA ورودی VIP/L4، Active-Active؛ قطع یک Node → ظرفیت **N-1**.

## Architecture

| Layer | Responsibility |
| --- | --- |
| **L4 / VIP** | Customer NLB (Windows NLB, F5, HAProxy TCP, cloud LB) in front of proxy listeners |
| **TARA.Proxy** | Active-Active data plane; each node syncs snapshot from Control Plane |
| **DNS** | Public hostname → VIP only (not individual proxy IPs) |
| **Control Plane** | Management API + Console on admin network (not behind proxy VIP) |

Health probe target (recommended): `GET /health/ready` on each proxy backend (HTTP 200 = in pool, 503 = drain/out).

## Windows Server NLB (example)

1. Install NLB feature on two+ proxy hosts (or dedicated NLB hosts).
2. Create cluster with **unicast** mode; add both proxy nodes.
3. Port rule: **TCP 5080** (or **443** if TLS terminates on proxy).
4. Affinity: **None** (TARA handles session affinity when configured).
5. Probe: HTTP to `/health/ready` on each node (if NLB version supports host-specific probes, otherwise use external monitor + manual disable).

## Pre-cutover validation

On an admin workstation with curl:

```powershell
.\scripts\Test-TaraVipBackends.ps1 `
  -VipBaseUrl 'https://tara.contoso.local' `
  -BackendHealthUrls @(
    'http://10.0.1.11:5080/health/ready',
    'http://10.0.1.12:5080/health/ready'
  )
```

## Node loss (operations)

1. Console → verify both nodes heartbeat + same applied version.
2. `POST http://<node>/ops/drain` (or rolling script — `P2-04-rolling-upgrade.md`).
3. Remove backend from NLB pool or stop `TARA.Proxy` service.
4. Confirm VIP traffic on remaining nodes (`Test-TaraVipBackends` or synthetic monitor).
5. Re-admit: start service, wait `/health/ready` 200, add to pool.

## Lab automation

`Run-P2HaLabSmoke.ps1` simulates N-1 on ports 5081/5082. Production evidence = this runbook + `Test-TaraVipBackends` results archived per change window.