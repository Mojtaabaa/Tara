#Requires -Version 5.1
<#
.SYNOPSIS
    Diagnoses IIS 502 on /api/* when the console cannot reach Management API.
.EXAMPLE
    .\Diagnose-TaraConsoleApiProxy.ps1 -InstallRoot C:\inetpub\Tara -ApiBaseUrl http://127.0.0.1:5116
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [string] $ApiBaseUrl = 'http://127.0.0.1:5116',
    [string] $ConsolePath
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\TaraWindowsService.Common.ps1"
$settings = Get-TaraInstallSettings
if (-not $InstallRoot) { $InstallRoot = $settings.DefaultInstallRoot }
if (-not $ConsolePath) { $ConsolePath = Join-Path $InstallRoot 'TARA.Console' }

$apiBase = $ApiBaseUrl.TrimEnd('/')
$mgmtService = $settings.ManagementServiceName

Write-Host '=== TARA console /api proxy diagnostics ==='
Write-Host "  InstallRoot:  $InstallRoot"
Write-Host "  API base:     $apiBase"
Write-Host "  Console path: $ConsolePath"
Write-Host ''

function Test-HttpStatus {
    param([string] $Url, [int] $TimeoutSec = 10)
    try {
        $r = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec $TimeoutSec
        return [pscustomobject]@{ Ok = $true; Code = [int]$r.StatusCode; Detail = 'OK' }
    }
    catch {
        $code = $null
        if ($_.Exception.Response) { $code = [int]$_.Exception.Response.StatusCode }
        return [pscustomobject]@{ Ok = $false; Code = $code; Detail = $_.Exception.Message }
    }
}

$svc = Get-Service -Name $mgmtService -ErrorAction SilentlyContinue
if (-not $svc) {
    Write-Host "[FAIL] Service '$mgmtService' is not installed."
}
else {
    Write-Host "[$(if ($svc.Status -eq 'Running') { 'OK' } else { 'FAIL' })] Service '$mgmtService' status: $($svc.Status)"
}

$live = Test-HttpStatus "$apiBase/health/live"
Write-Host "[$(if ($live.Ok -and $live.Code -eq 200) { 'OK' } else { 'FAIL' })] GET $apiBase/health/live -> $(if ($live.Code) { $live.Code } else { 'no response' })"
if (-not $live.Ok) {
    Write-Host "       $($live.Detail)"
    Write-Host '       Fix Management API / SQL / sandbox before IIS can proxy /api.'
}

Import-Module WebAdministration -ErrorAction SilentlyContinue
$rewriteOk = Test-TaraIisUrlRewriteModule
Write-Host "[$(if ($rewriteOk) { 'OK' } else { 'FAIL' })] IIS URL Rewrite module"

$arrOk = Test-TaraIisApplicationRequestRouting
Write-Host "[$(if ($arrOk) { 'OK' } else { 'WARN' })] IIS Application Request Routing (ARR)"

if ($arrOk) {
    $appcmd = Join-Path $env:windir 'system32\inetsrv\appcmd.exe'
    $proxyXml = & $appcmd list config -section:system.webServer/proxy 2>$null
    $enabled = $proxyXml -match 'enabled="true"'
    Write-Host "[$(if ($enabled) { 'OK' } else { 'FAIL' })] ARR server proxy enabled"
    if (-not $enabled) {
        Write-Host '       Run: .\Enable-TaraIisArrProxy.ps1'
    }
}

$webConfig = Join-Path $ConsolePath 'web.config'
if (-not (Test-Path -LiteralPath $webConfig)) {
    Write-Host "[FAIL] Missing $webConfig — run Install-TaraIisConsole.ps1"
}
else {
    $xml = Get-Content -LiteralPath $webConfig -Raw
    $targetsApi = $xml -match [regex]::Escape($apiBase)
    Write-Host "[$(if ($targetsApi) { 'OK' } else { 'WARN' })] web.config mentions API base '$apiBase'"
    if ($xml -notmatch '<proxy enabled="true"') {
        Write-Host '[WARN] web.config missing <proxy enabled="true" /> — re-run Install-TaraIisConsole.ps1'
    }
}

Write-Host ''
Write-Host 'Direct API login test (bypasses IIS):'
Write-Host "  POST $apiBase/api/v1/auth/login"
$loginBody = '{"username":"admin@tara.local","password":"Admin123!"}'
try {
    $login = Invoke-WebRequest -Uri "$apiBase/api/v1/auth/login" -Method POST `
        -ContentType 'application/json' -Body $loginBody -UseBasicParsing -TimeoutSec 15
    Write-Host "[OK] API login HTTP $($login.StatusCode) (credentials valid for pilot user)"
}
catch {
    $code = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 'n/a' }
    Write-Host "[$(if ($code -eq 401) { 'OK' } else { 'FAIL' })] API login HTTP $code (401 = API up, wrong user; 502/000 = API down)"
}

Write-Host @'

If health/login work on 127.0.0.1 but https://your-site/api/... returns 502:
  1. Install ARR and run Enable-TaraIisArrProxy.ps1
  2. Re-run Install-TaraIisConsole.ps1 -ManagementApiBaseUri matching Kestrel port
  3. Recycle TARA.Console-AppPool

'@