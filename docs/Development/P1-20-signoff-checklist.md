# TC-P1-20 — Pilot sign-off checklist

| Role | Name | Date | Decision |
| --- | --- | --- | --- |
| Product Owner | | | ☐ Go ☐ No-Go ☐ Waiver |
| Architect | | | ☐ Go ☐ No-Go ☐ Waiver |
| Security | | | ☐ Go ☐ No-Go ☐ Waiver |
| QA | | | ☐ Go ☐ No-Go ☐ Waiver |

## Automated evidence

| Check | Evidence path / command | Done |
| --- | --- | --- |
| CI green on `main` | GitHub Actions `CI` workflow | ☐ (verify on remote) |
| Local gate (core) | `Run-P1PilotGate.ps1 -IncludePilotCore` → `artifacts/p1-pilot-gate-20261226-core.json` (Go) | ☑ |
| Local gate (full) | `Run-P1PilotGate.ps1 -IncludeFullPilot` → `artifacts/p1-pilot-gate-full-20261226f.json` (Go) | ☑ |
| Site update on console host | e.g. `https://tara.viannacloud.ir` + `Site-Update-v0.3.8.md` | ☑ (operator) |
| Soak spot automation | `Run-SoakSpotCheck.ps1` + `Record-SoakObservation.ps1` | ☑ scripts |
| Sign-off bundle | `artifacts/pilot-signoff-bundle-20261226-102132.json` (core Go) | ☑ |
| k6 capacity (minimal) | `scripts/Run-P6K6CapacitySmoke.ps1` (skip if k6 missing) | ☐ |
| Unit + integration tests | Included in pilot gate (`dotnet test TARA.slnx -c Release`) | ☑ (+ ReleaseRollback integration) |

## Functional smoke

| Scenario | Script / doc | Done |
| --- | --- | --- |
| Routing | `Run-P1RoutingSmoke.ps1` | ☑ via gate optional `-IncludeSmoke` |
| Strict health / 503 | `Run-P1HealthSmoke.ps1` | ☑ via gate optional `-IncludeSmoke` |
| Load balancing | `Run-P1BalancingSmoke.ps1` | ☑ via gate optional `-IncludeSmoke` |
| RBAC | `ManagementApiRbacTests` | ☑ |
| Telemetry | `ProxyTelemetryTests` | ☑ |
| Integrations / outbox status | `Run-P3IntegrationsStatusSmoke.ps1` | ☑ via `-IncludeFullPilot` |
| Environment routes CRUD | `Run-P8RoutesSmoke.ps1` | ☑ via `-IncludeFullPilot` |
| Analytics history API | `Run-P9AnalyticsHistorySmoke.ps1` | ☑ via `-IncludeFullPilot` |
| OpenAPI snapshot drift | `Export-ManagementOpenApi.ps1` + git diff | ☑ via `-IncludePilotCore` / `-IncludeFullPilot` |
| P10 versions / maintenance / console SLA | `Run-P10VersionsMaintenanceSmoke.ps1` | ☑ |
| Soak 24h evidence | `artifacts/soak-observations.jsonl` + `Collect-PilotSignOffEvidence.ps1 -RunSoakSpotCheck` | ☐ |

## Operations

| Scenario | Doc | Done |
| --- | --- | --- |
| Install / upgrade / uninstall proxy service | `docs/Development/P1-18-installer.md` | ☐ (lab install on Server 2022) |
| Sandbox preserved on upgrade | `sandbox-configuration.md` | ☑ documented + `Update-TaraProxyService.ps1` |

## Soak

| Item | Doc | Done |
| --- | --- | --- |
| 24h soak run sheet | `P1-24h-soak-runsheet.md` | ☐ (requires lab window) |

## Waivers (if any)

| ID | Description | Approved by | Date |
| --- | --- | --- | --- |
| | 24h soak deferred | | |
| | | | |