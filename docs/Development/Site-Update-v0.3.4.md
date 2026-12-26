# Site update v0.3.4 (console + Management API)

Offline package: `Build-TaraSiteUpdatePackage.ps1 -Version 0.3.4`

## What changed (operator-visible)

- **Routes** CRUD in console; publish/export use DB routes when any exist.
- **Configuration import** accepts `schemaVersion` **1** or **2** (`routes` object on v2).
- **OIDC** organizational login on console when `Tara:Oidc:Enabled`.
- **Analytics** history table + charts; background rollups require SQL migration **P9**.
- **Integrations** RabbitMQ publisher (optional); admin status card on Configuration.
- User/technical guides and `sandbox-configuration.md` updated.
- Package `docs/`: `openapi.yaml`, generated `management-openapi.v1.json`, API readme.

## SQL migrations (run once per environment)

Usually **no manual step**: on API start in `Production`, pending EF migrations apply automatically (see `README-INSTALL.md`).

If the API must not start until DBA review, run from a machine with SDK:

```powershell
dotnet ef database update `
  --project src\ControlPlane\TARA.Persistence `
  --startup-project src\ControlPlane\TARA.Management.API
```

Required ids (this release): **P8_RouteMatchFields**, **P9_AnalyticsRollups** (and any earlier not yet applied).

## Sandbox keys to review (not overwritten by update ZIP)

| Area | Keys |
|------|------|
| Analytics | `Tara:Analytics:ProxyBaseUri`, `HistoryEnabled`, `HistoryPollSeconds`, `HistoryRetentionDays` |
| Integrations | `Tara:Integrations:RabbitMq:*` (leave `Enabled: false` until broker is ready) |
| OIDC | `Tara:Oidc:Enabled`, `Authority`, `ClientId`, `ClientSecret`, `AdminRoles` |

See `docs/sandbox-configuration.md` inside the package and `sandbox/TARA.Management.API/appsettings.Production.json` template on build machine.

## Deploy steps

1. Backup SQL + `sandbox\`.
2. `Expand-Archive` update ZIP → `Apply-OrderedUpdate.ps1 -InstallRoot <root>`.
3. Apply migrations → start `TARA.Management.API` → proxy unchanged unless binaries included.
4. Hard-refresh console (Ctrl+F5); verify **Analytics** history and **Configuration → Event integrations**.

## Smoke (optional, build machine)

```powershell
.\scripts\Run-P3IntegrationsStatusSmoke.ps1
```