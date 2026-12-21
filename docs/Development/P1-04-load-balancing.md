# P1-04 — Load balancing policies (dev config)

YARP policies configured in `sandbox/TARA.Proxy.Host/appsettings.Development.json`:

| Route prefix | Policy | Cluster |
|--------------|--------|---------|
| `/lb/rr/` | RoundRobin | `cluster-lb-rr` |
| `/lb/lr/` | LeastRequests | `cluster-lb-lr` |
| `/lb/random/` | Random | `cluster-lb-random` |
| `/lb/p2c/` | PowerOfTwoChoices | `cluster-lb-p2c` |
| `/lb/wrr/` | WeightedRoundRobin (custom) | `cluster-lb-wrr` |

Smoke (with mocks on 5101/5102):

```powershell
.\scripts\Run-P1BalancingSmoke.ps1
```