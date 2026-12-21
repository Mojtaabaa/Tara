# TARA Windows Service deployment

Run scripts from an **elevated** PowerShell session. See [P1-18 installer runbook](../../docs/Development/P1-18-installer.md).

```powershell
.\Install-TaraProxyService.ps1
.\Update-TaraProxyService.ps1
.\Uninstall-TaraProxyService.ps1 -BackupRoot D:\TARA-backups
```