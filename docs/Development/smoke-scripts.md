# Smoke and gate scripts

Run from repository root (`C:\Projects\Tara`).

## Pilot gate (aggregated)

```powershell
# Fast local check (build, test, console, P10, OpenAPI) — ~5–10 min
.\scripts\Run-P1PilotGate.ps1 -IncludePilotCore

.\scripts\Run-P1PilotGate.ps1 -IncludeFullPilot
.\scripts\Collect-PilotSignOffEvidence.ps1 -RunFullGate -IncludeK6

# After deploy (e.g. https://tara.viannacloud.ir) — soak / sign-off
.\scripts\Run-SoakSpotCheck.ps1 -ConsoleUrl https://tara.viannacloud.ir -ApiBase https://tara.viannacloud.ir/api/v1
.\scripts\Record-SoakObservation.ps1 -ConsoleUrl https://tara.viannacloud.ir -Note "T+4h"
.\scripts\Collect-PilotSignOffEvidence.ps1 -GateReportPath artifacts\p1-pilot-gate-full-*.json `
  -DeployedSiteUrl https://tara.viannacloud.ir -DeployedPackageVersion 0.3.8 -RunSoakSpotCheck
```

| Switch | Script(s) |
| --- | --- |
| `-IncludeP8RoutesSmoke` | `Run-P8RoutesSmoke.ps1` |
| `-IncludeP3IntegrationsSmoke` | `Run-P3IntegrationsStatusSmoke.ps1` |
| `-IncludeP9AnalyticsSmoke` | `Run-P9AnalyticsHistorySmoke.ps1` |
| `-IncludeOpenApiSnapshot` | `Export-ManagementOpenApi.ps1` + git diff |
| `-IncludeP10Smoke` | `Run-P10VersionsMaintenanceSmoke.ps1` (versions, maintenance windows, console SLA settings) |

## Smoke script notes (v0.3.7)

- **Gateway LKG:** during proxy smokes, empty `sandbox\TARA.Proxy.Host\lkg\gateway.json` is temporarily hidden so `appsettings.Development.json` gateway routes apply (`Tara-SmokeGatewayLkg.ps1`).
- **P1 routing:** `path-service-b` requires `X-Api-Key: dev-gateway-key` (gateway security on sandbox route).
- **P2 resilience:** POST-without-idempotency runs before GET safe-retry (flaky counter is process-local).
- **P4 canary rollback:** in-memory Management API (`Tara__UseInMemoryDatabase`); kills stray API before start. Publish uses relational transactions only — in-memory smoke/API tests rely on `SnapshotPublishService` skipping `BeginTransaction` when non-relational.

## v0.3.7 API smokes (Management API only)

| Script | Verifies |
| --- | --- |
| `Run-P10VersionsMaintenanceSmoke.ps1` | `GET .../versions`, `.../maintenance/windows`, `GET /console/settings` (`dashboardSla`) |

## v0.3.4 API smokes (Management API only)

| Script | Verifies |
| --- | --- |
| `Run-P8RoutesSmoke.ps1` | Environment routes CRUD |
| `Run-P3IntegrationsStatusSmoke.ps1` | `GET /integrations/status` |
| `Run-P9AnalyticsHistorySmoke.ps1` | `GET .../analytics/history` (+ summary tolerates 503) |
| `Export-ManagementOpenApi.ps1` | writes `docs/API/management-openapi.v1.json` |

## Phase smokes (see `Run-P1PilotGate.ps1`)

P1 routing/health/balancing, P2 HA/chaos, P3 gateway, P4 canary/publish, P5 intelligence, P6 maintenance/GitOps/k6 — individual scripts live under `scripts/Run-P*.ps1`.