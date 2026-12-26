# Site update v0.3.6 (console operator product — waves 1–3)

Offline package:

```powershell
.\deployment\Package\Build-TaraSiteUpdatePackage.ps1 -Version 0.3.6
```

## What changed (operator-visible)

- **Dashboard:** KPI SLA coloring, welcome inbox, Admin setup wizard, Viewer daily checklist.
- **Configuration:** published version history + rollback (production approval header when required).
- **Maintenance / gateway / releases:** console pages wired to Management API + in-page help.
- **Analytics / activities / errors:** CSV export.
- **Tenant operator** role: limited nav; gateway writes Admin-only.
- **Settings:** self-service registration toggle + **dashboard SLA thresholds** (availability %, P95 ms).
- **Admin go-live (wave 1):** home checklist, analytics setup banner, maintenance templates, publish flow hints.
- **Admin operations (wave 2):** version compare API + UI, rollback dialog copy, canary ramp hints, gateway scenario banner, activity filters for Admin.
- User guides baseline for `customer.viannacloud.ir` (extended in **Site-Update-v0.3.7.md**).
- Contract **0.3.6**; OpenAPI snapshot under `docs/API/management-openapi.v1.json`.

## Deploy steps

1. Backup SQL + `sandbox\`.
2. Expand update ZIP → `Apply-OrderedUpdate.ps1 -InstallRoot <root>`.
3. Start Management API (migrations apply in Production when configured).
4. Hard-refresh console (Ctrl+F5); verify **Dashboard**, **Configuration → versions**, **Settings → SLA**.

## Smoke (build machine)

```powershell
.\scripts\Run-P10VersionsMaintenanceSmoke.ps1
.\scripts\Export-ManagementOpenApi.ps1
.\scripts\Run-P1PilotGate.ps1 -IncludeFullPilot
```

See `docs/Development/P1-20-signoff-checklist.md` for pilot evidence collection.