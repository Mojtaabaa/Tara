# P1-18 — Windows Service installer and runbook

> **مسیر این فایل (مخزن):** `docs/Development/P1-18-installer.md`  
> **اسکریپت‌ها:** `deployment/WindowsService/` — خلاصه در `deployment/WindowsService/README.md`  
> **راهنمای HTML (کنسول):** `src/TARA.Console/public/guide/tara-technical-guide.html` → بخش «پیش‌نیاز و نصب»

## Scope

PowerShell installers under `deployment/WindowsService/` for the data-plane proxy (required) and management API (optional). Configuration stays in `sandbox/` and is **not** overwritten on upgrade (TC-P1-18).

| Script | Purpose |
| --- | --- |
| `Install-TaraProxyService.ps1` | Publish, seed sandbox (first run only), ACLs, create `TARA.Proxy` as `NT SERVICE\TARA.Proxy` |
| `Update-TaraProxyService.ps1` | Stop → replace binaries → start (sandbox preserved) |
| `Uninstall-TaraProxyService.ps1` | Remove service; optional sandbox backup/binary cleanup |
| `Install-TaraManagementApiService.ps1` | Optional control-plane service (`TARA.Management.API`) |

Service names match `UseWindowsService()` in host `Program.cs` files.

## Site install package (offline)

Build from repository (SDK + Node on build machine):

```powershell
cd C:\Projects\Tara\deployment\Package
.\Build-TaraSiteInstallPackage.ps1 -Version 0.1.0
```

Output: `artifacts\TARA-Site-Install-v0.1.0-<timestamp>\` and matching `.zip`. On the server, extract and run `Install-TaraSite.ps1` (see `deployment/Package/README-INSTALL.md` inside the package).

## Prerequisites

- Windows Server 2022+ or elevated Windows 10/11 for lab installs
- .NET 10 SDK on the build machine (publish step)
- Firewall/rules for proxy listen URL in `sandbox/TARA.Proxy.Host/appsettings*.json`

## Install (proxy)

```powershell
cd C:\Projects\Tara\deployment\WindowsService
.\Install-TaraProxyService.ps1
# custom root:
.\Install-TaraProxyService.ps1 -InstallRoot "D:\TARA"
```

Post-install:

- Set `TARA_SANDBOX_ROOT` is written to the service registry (`Environment` multi-string).
- Virtual service account receives **Read & Execute** on binaries and sandbox (ACLs are applied **after** `sc.exe create` + `obj= NT SERVICE\<name>` so Windows can resolve the identity).

If install fails with `IdentityNotMappedException` on `Grant-TaraServiceDirectoryAccess`, use package **v0.2.1+** or updated `deployment/WindowsService/*.ps1`, then re-run with `-Force`.

## Upgrade

```powershell
.\Update-TaraProxyService.ps1 -InstallRoot "C:\inetpub\Tara"
```

Rollback: stop service, restore previous binary folder from backup, start service. Sandbox is unchanged by upgrade.

## Uninstall

```powershell
# keep sandbox + binaries, remove service only:
.\Uninstall-TaraProxyService.ps1

# backup sandbox, remove service and binaries:
.\Uninstall-TaraProxyService.ps1 -BackupRoot "D:\TARA-backups" -RemoveBinaries
```

## Management API

Preferred production pattern: IIS for Console static files + optional API reverse proxy. For all-in-one lab hosts, use `Install-TaraManagementApiService.ps1` after configuring SQL in sandbox `appsettings.Production.json`.

## Verification (manual)

1. `Get-Service TARA.Proxy` → Running
2. `curl.exe http://127.0.0.1:5080/health/live` → 200 (adjust port to sandbox Kestrel URL)
3. Re-run `Update-TaraProxyService.ps1` and confirm `sandbox` timestamps unchanged
4. `dotnet test TARA.slnx -c Release --filter FullyQualifiedName~InstallerManifestTests`