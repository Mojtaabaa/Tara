# P1-06 — Strict health (fail-closed)

| Component | Detail |
|-----------|--------|
| Policy | `TaraHealthyOnly` in `TARA.Health` — excludes `Unknown` and `Unhealthy` when active checks are enabled |
| Config | `AvailableDestinationsPolicy: TaraHealthyOnly` on LB clusters in `sandbox/TARA.Proxy.Host/appsettings.Development.json` |
| Exhaustion | No eligible destination → HTTP **503** (no panic-forward) |

Smoke (active probes, then stop both mocks):

```powershell
.\scripts\Run-P1HealthSmoke.ps1
```

See also `docs/ADR/ADR-05-strict-health-503.md`.