# Phase 1 — implementation status

| ID | Status | Evidence |
| --- | --- | --- |
| P1-01 | Done | CI, `P1-01-solution-ci.md` |
| P1-02 | Done | `P1-02-routing.md`, `Run-P1RoutingSmoke.ps1` |
| P1-03 | Done | `P1-03-clusters.md`, API + EF |
| P1-04 | Done | `P1-04-load-balancing.md` |
| P1-05 | Done | `P1-05-weighted-round-robin.md`, unit tests |
| P1-06 | Done | `P1-06-health-strict.md` |
| P1-07 | Done | `P1-07-request-limits.md`, `Tara:Limits` |
| P1-08 | Done | `P1-08-websocket-streaming.md`, smoke scripts |
| P1-09 | Done | `P1-09-session-affinity.md`, compiler + smoke |
| P1-10 | Done | `P1-10-forwarded-headers.md` |
| P1-11 | Done | EF migrations, no SQL on proxy path |
| P1-12/13 | Done | `P1-12-13-snapshot-lkg.md` |
| P1-14 | Done | `P1-14-destination-disable.md` |
| P1-15 | Done | `P1-15-rbac-audit.md` |
| P1-16 | Done | Console clusters/routes/config, `P1-16-console.md` |
| P1-17 | Done | `P1-17-telemetry.md` |
| P1-18 | Done | `P1-18-installer.md`, site package |
| P1-19 | Done | Export/import + **draining** metadata (`P1-19-export-import.md`) |
| P1-20 | Gate ready | `P1-20-pilot-gate.md` — **24h soak** remains lab sign-off |

```powershell
.\scripts\Run-P1PilotGate.ps1 -IncludeConsole -IncludeSmoke
# optional:
.\scripts\Run-P1StreamingSmoke.ps1
.\scripts\Run-P1SessionAffinitySmoke.ps1
```

**Phase 2** starts with P2-01 (VIP/HA) per backlog.