# Phase 6 — post-SRS (ops hardening)

| ID | Status | Notes |
|----|--------|--------|
| P6-01 | Done | `Run-P5RemedialRepublishSmoke.ps1` — propose/approve/execute + republish |
| P6-02 | Done | Maintenance windows API; publish/rollback blocked (**503**) |
| P6-03 | Done | `GET .../publish/active/gitops` export |
| P6-04 | Done | `-IncludeFullPilot` on `Run-P1PilotGate.ps1` |
| P6-05 | Open | 24h soak, VIP lab sign-off (`P1-20-signoff-checklist.md`) |
| P6-06 | Done | `Run-P6K6CapacitySmoke.ps1` + `scripts/k6/pilot-proxy-health.js` |
| P6-07 | Done | `Collect-PilotSignOffEvidence.ps1` — bundle JSON + checklist markdown |
| P6-08 | Done | **v0.3.4** — routes DB/API/console, config import v2, OIDC, analytics rollups (P9) + charts, RabbitMQ publisher + integrations status, OpenAPI CI snapshot |
| P6-09 | Done | `Run-P3IntegrationsStatusSmoke.ps1`, `Run-P9AnalyticsHistorySmoke.ps1`; pilot gate v0.3.4 checks in `-IncludeFullPilot` |

Migration: `P6_MaintenanceWindows`, **P8** `RouteMatchFields`, **P9** `AnalyticsRollups`.

Remedial republish **bypasses** maintenance (approved break-glass).

```powershell
.\scripts\Run-P1PilotGate.ps1 -IncludeP6Smoke
# or
.\scripts\Run-P1PilotGate.ps1 -IncludeFullPilot

# Sign-off bundle for stakeholders:
.\scripts\Collect-PilotSignOffEvidence.ps1 -RunFullGate -IncludeK6
```