#Requires -Version 5.1
<#
.SYNOPSIS
    Local TS SDK integration lab: builds the TypeScript SDK locally (ignored dist) and exercises it against a real
    local Management API process (in-memory DB) for auth, CRUD, idempotency, ETag, disable, error contracts, cancellation.
#>
param([switch] $SkipSdkBuild, [switch] $SkipDotnetBuild)

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$Node = 'C:\Program Files\nodejs\node.exe'
$Npm = 'C:\Program Files\nodejs\npm.cmd'
if (-not (Test-Path $Node)) { $Node = (Get-Command node.exe).Source }
$Artifacts = Join-Path $Root 'artifacts\TARA-Link-RC-Lab'
New-Item -ItemType Directory -Path $Artifacts -Force | Out-Null
$WorkDir = Join-Path $env:TEMP ('tara-link-rc-sdk-lab-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $WorkDir -Force | Out-Null

if (-not $SkipDotnetBuild) {
    dotnet build (Join-Path $Root 'TARA.slnx') -c Release -v minimal | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }
}
if (-not $SkipSdkBuild) {
    $tsc = Join-Path $Root 'src\TARA.Console\node_modules\typescript\bin\tsc'
    & $Node $tsc -p (Join-Path $Root 'sdk\tara-link-js\tsconfig.json')
    if ($LASTEXITCODE -ne 0) { throw 'TypeScript SDK build failed' }
}

$mgmtDll = Join-Path $Root 'src\ControlPlane\TARA.Management.API\bin\Release\net10.0\TARA.Management.API.dll'
$sdkModule = Join-Path $Root 'sdk\tara-link-js\dist\index.js'
$driver = Join-Path $PSScriptRoot 'rc-sdk-lab-driver.mjs'
$logFile = Join-Path $Artifacts 'rc-ts-sdk-result.json'
try {
    & $Node $driver --root $Root --work-dir $WorkDir --management-dll $mgmtDll --sandbox-root (Join-Path $Root 'sandbox') --sdk-module $sdkModule --port 5293 2>&1 | Tee-Object -FilePath $logFile
    if ($LASTEXITCODE -ne 0) { throw "TS SDK lab failed with exit code $LASTEXITCODE" }
    Write-Host "[PASS] TS SDK local integration lab completed. Evidence: $logFile"
}
finally {
    try {
        Get-NetTCPConnection -LocalPort 5293 -State Listen -ErrorAction SilentlyContinue |
            Select-Object -ExpandProperty OwningProcess -Unique |
            ForEach-Object { Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue }
    } catch { }
    Copy-Item (Join-Path $WorkDir '*.log') $Artifacts -Force -ErrorAction SilentlyContinue
    Remove-Item -Recurse -Force $WorkDir -ErrorAction SilentlyContinue
}
