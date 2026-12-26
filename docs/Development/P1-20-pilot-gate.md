# P1-20 — Pilot gate (MVP single-node)

| Field | Value |
| --- | --- |
| Backlog | P1-20 |
| Test case | TC-P1-20 |
| Scope | Automated evidence + manual soak/security sign-off |

## P1 MVP work items (evidence)

| ID | Status | Evidence |
| --- | --- | --- |
| P1-01 | Done | `P1-01-solution-ci.md`, `.github/workflows/ci.yml` |
| P1-02 | Done | `P1-02-routing.md`, `Run-P1RoutingSmoke.ps1` |
| P1-03 | Done | Cluster CRUD, sandbox API |
| P1-04 | Done | `P1-04-load-balancing.md`, `Run-P1BalancingSmoke.ps1` |
| P1-06 | Done | `P1-06-health-strict.md`, `Run-P1HealthSmoke.ps1` |
| P1-12/13 | Done | `P1-12-13-snapshot-lkg.md` |
| P1-15 | Done | `P1-15-rbac-audit.md` |
| P1-16 | Done | `P1-16-console.md` |
| P1-17 | Done | `P1-17-telemetry.md` |
| P1-18 | Done | `P1-18-installer.md`, `deployment/WindowsService/` |

## Automated gate (local / CI-aligned)

```powershell
cd C:\Projects\Tara
# Fast operator-product check (~5–10 min): build, test, console, P10, OpenAPI
.\scripts\Run-P1PilotGate.ps1 -IncludePilotCore
.\scripts\Run-P1PilotGate.ps1 -IncludeConsole
# full proxy smokes (Windows, mocks):
.\scripts\Run-P1PilotGate.ps1 -IncludeConsole -IncludeSmoke
# v0.3.7+ evidence (all phase smokes + integrations + OpenAPI snapshot drift):
.\scripts\Run-P1PilotGate.ps1 -IncludeFullPilot
```

Writes JSON under `artifacts/p1-pilot-gate-*.json`. Exit code `0` = automated **Go**.

Optional v0.3.4 checks: `-IncludeP3IntegrationsSmoke`, `-IncludeOpenApiSnapshot` (both enabled by `-IncludeFullPilot`).

CI on `main` / `Developer` runs restore (locked), build, and test on Ubuntu; console job builds Vue console.

## Manual items (not fully automatable in repo)

| Item | Owner | Notes |
| --- | --- | --- |
| 24h soak NFR-07 | QA | `P1-24h-soak-runsheet.md` |
| Windows Service install on Server 2022 | DevOps | `Install-TaraProxyService.ps1` elevated |
| Stakeholder security review | Security | Threat model + RBAC walkthrough |
| Pilot Go/No-Go meeting | PO / Architect | Fill `P1-20-signoff-checklist.md` |

## Recommendation template

- **Go (single-node pilot):** automated gate green, installer verified once, documented waivers for soak until lab window.
- **No-Go (HA production):** requires P2 N-1, VIP, and completed soak per `P0-gate-summary.md`.