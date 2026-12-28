#Requires -Version 5.1
<#
.SYNOPSIS
    Local two-process TARA Link RC lab: two Management API processes sharing one SQL Server LocalDB database,
    validating distributed hard quotas, atomic worker claiming, outbox/webhook/notification exactly-once processing
    under multi-process contention, and worker process down/restart recovery.
#>
param(
    [switch] $SkipBuild,
    [int] $Api1Port = 5291,
    [int] $Api2Port = 5292
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$Node = 'C:\Program Files\nodejs\node.exe'
if (-not (Test-Path $Node)) { $Node = (Get-Command node.exe).Source }
$Artifacts = Join-Path $Root 'artifacts\TARA-Link-RC-Lab'
New-Item -ItemType Directory -Path $Artifacts -Force | Out-Null
$WorkDir = Join-Path $env:TEMP ('tara-link-rc-lab-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $WorkDir -Force | Out-Null
$DbName = 'TaraLinkRcLab_' + [guid]::NewGuid().ToString('N')
$SqlCmd = 'C:\Program Files\Microsoft SQL Server\Client SDK\ODBC\170\Tools\Binn\SQLCMD.EXE'
if (-not (Test-Path $SqlCmd)) { $SqlCmd = (Get-Command sqlcmd.exe -ErrorAction SilentlyContinue).Source }

if (-not $SkipBuild) {
    dotnet build (Join-Path $Root 'TARA.slnx') -c Release -v minimal | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }
}

$mgmtDll = Join-Path $Root 'src\ControlPlane\TARA.Management.API\bin\Release\net10.0\TARA.Management.API.dll'
$driver = Join-Path $PSScriptRoot 'rc-link-lab-driver.mjs'
$logFile = Join-Path $Artifacts 'rc-lab-result.json'

try {
    & $Node $driver --root $Root --work-dir $WorkDir --db-name $DbName --management-dll $mgmtDll --sandbox-root (Join-Path $Root 'sandbox') --api1-port $Api1Port --api2-port $Api2Port 2>&1 | Tee-Object -FilePath $logFile
    $code = $LASTEXITCODE
    if ($code -ne 0) { throw "RC lab driver failed with exit code $code" }
    Write-Host "[PASS] TARA Link RC multi-process lab completed. Evidence: $logFile"
}
finally {
    foreach ($port in @($Api1Port, $Api2Port)) {
        try {
            Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue |
                Select-Object -ExpandProperty OwningProcess -Unique |
                ForEach-Object { Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue }
        }
        catch { }
    }
    if ($SqlCmd) {
        try {
            & $SqlCmd -S '(localdb)\mssqllocaldb' -E -Q "IF DB_ID(N'$DbName') IS NOT NULL BEGIN ALTER DATABASE [$DbName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$DbName]; END" | Out-Null
        }
        catch { }
    }
    Copy-Item (Join-Path $WorkDir '*.log') $Artifacts -Force -ErrorAction SilentlyContinue
    Remove-Item -Recurse -Force $WorkDir -ErrorAction SilentlyContinue
}
