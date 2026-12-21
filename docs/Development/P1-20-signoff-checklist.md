# TC-P1-20 — Pilot sign-off checklist

| Role | Name | Date | Decision |
| --- | --- | --- | --- |
| Product Owner | | | ☐ Go ☐ No-Go ☐ Waiver |
| Architect | | | ☐ Go ☐ No-Go ☐ Waiver |
| Security | | | ☐ Go ☐ No-Go ☐ Waiver |
| QA | | | ☐ Go ☐ No-Go ☐ Waiver |

## Automated evidence

| Check | Evidence path / command | ☐ |
| --- | --- | --- |
| CI green on `main` | GitHub Actions `CI` workflow | ☐ |
| Local gate script | `scripts/Run-P1PilotGate.ps1 -IncludeConsole` JSON artifact | ☐ |
| Unit + integration tests | `dotnet test TARA.slnx -c Release` | ☐ |

## Functional smoke

| Scenario | Script / doc | ☐ |
| --- | --- | --- |
| Routing | `Run-P1RoutingSmoke.ps1` | ☐ |
| Strict health / 503 | `Run-P1HealthSmoke.ps1` | ☐ |
| Load balancing | `Run-P1BalancingSmoke.ps1` | ☐ |
| RBAC | `ManagementApiRbacTests` | ☐ |
| Telemetry | `ProxyTelemetryTests` | ☐ |

## Operations

| Scenario | Doc | ☐ |
| --- | --- | --- |
| Install / upgrade / uninstall proxy service | `P1-18-installer.md` | ☐ |
| Sandbox preserved on upgrade | `sandbox-configuration.md` | ☐ |

## Waivers (if any)

| ID | Description | Approved by | Date |
| --- | --- | --- | --- |
| | 24h soak deferred | | |
| | | | |