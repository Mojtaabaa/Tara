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
| Local gate script | `scripts/Run-P1PilotGate.ps1 -IncludeFullPilot` → `artifacts/p1-pilot-gate-*.json` | ☐ |
| Sign-off bundle | `scripts/Collect-PilotSignOffEvidence.ps1 -RunFullGate -IncludeK6` | ☐ |
| k6 capacity (minimal) | `scripts/Run-P6K6CapacitySmoke.ps1` (skip if k6 missing) | ☐ |
| Unit + integration tests | Included in pilot gate (`dotnet test TARA.slnx -c Release`) | ☐ |

## Functional smoke

| Scenario | Script / doc | Done |
| --- | --- | --- |
| Routing | `Run-P1RoutingSmoke.ps1` | ☑ via gate optional `-IncludeSmoke` |
| Strict health / 503 | `Run-P1HealthSmoke.ps1` | ☑ via gate optional `-IncludeSmoke` |
| Load balancing | `Run-P1BalancingSmoke.ps1` | ☑ via gate optional `-IncludeSmoke` |
| RBAC | `ManagementApiRbacTests` | ☑ |
| Telemetry | `ProxyTelemetryTests` | ☑ |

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