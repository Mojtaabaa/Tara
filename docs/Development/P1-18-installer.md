# P1-18 — Windows Service installer and runbook

> **مسیر این فایل (مخزن):** `docs/Development/P1-18-installer.md`  
> **اسکریپت‌ها:** `deployment/WindowsService/` — خلاصه در `deployment/WindowsService/README.md`  
> **راهنمای HTML (کنسول):** `src/TARA.Console/public/guide/tara-technical-guide.html` → بخش «پیش‌نیاز و نصب»

## Scope

PowerShell installers under `deployment/WindowsService/` for the data-plane proxy (normally required; optional for console-only hosts via `-SkipProxy`) and management API (optional). Configuration stays in `sandbox/` and is **not** overwritten on upgrade (TC-P1-18).

| Script | Purpose |
| --- | --- |
| `Install-TaraProxyService.ps1` | Publish, seed sandbox (first run only), ACLs, create `TARA.Proxy` as `NT SERVICE\TARA.Proxy`, verify `/health/live` |
| `Update-TaraProxyService.ps1` | Backup → stop → replace binaries → start → verify health; automatic rollback on failure (sandbox preserved) |
| `Uninstall-TaraProxyService.ps1` | Remove service; optional sandbox backup/binary cleanup |
| `Install-TaraManagementApiService.ps1` | Optional control-plane service (`TARA.Management.API`) with health check |
| `Update-TaraManagementApiService.ps1` | Backup → stop → replace binaries → start → verify health; automatic rollback on failure |

Service names match `UseWindowsService()` in host `Program.cs` files.

Site-level package entry points (`deployment/Package/`):

| Script | Purpose |
| --- | --- |
| `Build-TaraSiteInstallPackage.ps1` | Build offline install ZIP; version defaults to `TaraMetadata.ApiContractVersion`; sanitized sandbox seed (no Development config/LKG) |
| `Build-TaraSiteUpdatePackage.ps1` | Build offline update ZIP; version defaults to `TaraMetadata.ApiContractVersion`; no sandbox payload |
| `Install-TaraSite.ps1` | Fresh/repair install with `-Preview`, preflight checks, package SHA-256, optional SQL/ports/TLS/Management API and `-SkipProxy` |
| `Update-TaraSite.ps1` | Auto-detects installed services, merges missing config keys from `config-defaults\sandbox` (preserves existing values), backups to `<InstallRoot>\backup`, updates selected components, verifies health, rolls back on failure |
| `Apply-OrderedUpdate.ps1` | Simple update wrapper with component detection and `-Preview` |
| `Run-TaraCleanInstall.ps1` | Backup sandbox, remove services, repair ACLs, run full install (supports `-Preview`) |
| `Run-TaraUninstallSite.ps1` | Services-only or full uninstall (`-RemoveIis`, `-RemoveBinaries`, `-RemoveConsole`, `-RemoveSandbox`, `-Force`, `-Preview`, `-SkipProxy`, `-SkipManagementApi`) |

## Site install package (offline)

Build from repository (SDK + Node on build machine):

```powershell
cd C:\Projects\Tara\deployment\Package
.\Build-TaraSiteInstallPackage.ps1
# optional override:
.\Build-TaraSiteInstallPackage.ps1 -Version 0.3.9.1
```

Output: `artifacts\TARA-Site-Install-v<version>-<timestamp>\` and matching `.zip`. On the server, extract and run `Install-TaraSite.ps1 -Preview` then `Install-TaraSite.ps1` (see `deployment/Package/README-INSTALL.md` and `START-HERE-FA.txt` inside the package).

## Prerequisites

- Windows Server 2022+ or elevated Windows 10/11 for lab installs
- .NET 10 SDK on the build machine (publish step)
- ASP.NET Core Runtime 10.0 on the server (checked by install preflight)
- IIS URL Rewrite 2.x + ARR when using `-ConfigureIis` (checked by install preflight; override only with `-AllowMissingIisModules`)
- SQL Server reachable for `-SqlConnectionString` / `-SqlConnectionStringFile` (or LocalDB for lab only)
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

## Install / update scenarios

```powershell
# Preview full install (no changes, no Administrator required)
.\Install-TaraSite.ps1 -InstallRoot C:\inetpub\Tara -IncludeManagementApi -ConfigureIis -Preview

# Fresh install with SQL and HTTPS
.\Install-TaraSite.ps1 -IncludeManagementApi -ConfigureIis -IisHostName tara.example.local `
  -IisEnableHttps -IisSslThumbprint '<thumbprint>' -SqlConnectionStringFile C:\TaraSecrets\sql.txt

# Console host only (no local proxy service; API on another host)
.\Install-TaraSite.ps1 -SkipProxy -ConfigureIis -ManagementApiBaseUri https://tara-api.example.local:5116

# Repair/resume existing services
.\Install-TaraSite.ps1 -InstallRoot C:\inetpub\Tara -IncludeManagementApi -Force

# Simple update (auto-detects installed services; backup + health + rollback)
.\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara -Preview
.\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara
```

Management API applies EF migrations automatically on startup in Production; installer preflight checks SQL connectivity when a connection string is supplied. Default Production seed still contains pilot placeholders and LocalDB; installer prints `[TARA-CFG-002..004]` warnings without echoing secrets.

## Upgrade proxy only

```powershell
.\Update-TaraProxyService.ps1 -InstallRoot "C:\inetpub\Tara"
```

The script backs up binaries before replacement, verifies `/health/live`, and rolls back automatically (stop, restore previous binary folder, start) on failure. Sandbox is unchanged by upgrade.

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
3. `curl.exe http://127.0.0.1:5116/health/live` → 200 when Management API is installed
4. Re-run `Update-TaraProxyService.ps1` and confirm `sandbox` timestamps unchanged
5. `dotnet test TARA.slnx -c Release --filter FullyQualifiedName~InstallerManifestTests`