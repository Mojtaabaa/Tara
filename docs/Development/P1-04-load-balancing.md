# P1-04 — Load balancing policies (dev config)

YARP policies configured in `sandbox/TARA.Proxy.Host/appsettings.Development.json`:

| Route prefix | Policy | Cluster |
|--------------|--------|---------|
| `/lb/rr/` | RoundRobin | `cluster-lb-rr` |
| `/lb/lr/` | LeastRequests | `cluster-lb-lr` |

Smoke (with mocks on 5101/5102):

```powershell
.\scripts\Run-P1BalancingSmoke.ps1
```