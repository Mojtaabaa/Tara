#Requires -Version 5.1
<#
.SYNOPSIS
    Fetches /openapi/v1.json from a temporary Management API instance (in-memory DB).
#>
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$outFile = Join-Path $Root 'docs\API\management-openapi.v1.json'
$port = 5055
$base = "http://127.0.0.1:$port"

dotnet build (Join-Path $Root 'src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj') -c Release | Out-Null

$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:TARA_SANDBOX_ROOT = Join-Path $Root 'sandbox'
$env:Tara__UseInMemoryDatabase = 'true'
$env:Tara__Pilot__SeedDefaults = 'false'
$env:Tara__Integrations__RabbitMq__Enabled = 'false'

$api = Start-Process dotnet -ArgumentList @(
    'run',
    '--project', (Join-Path $Root 'src\ControlPlane\TARA.Management.API'),
    '-c', 'Release', '--no-build',
    '--urls', $base
) -PassThru -WindowStyle Hidden -WorkingDirectory $Root

function Wait-Live {
    for ($i = 0; $i -lt 60; $i++) {
        Start-Sleep -Seconds 1
        try {
            $r = Invoke-WebRequest -Uri "$base/health/live" -UseBasicParsing -TimeoutSec 3
            if ($r.StatusCode -eq 200) { return $true }
        }
        catch { }
    }
    return $false
}

try {
    if (-not (Wait-Live)) { throw 'Management API did not become live.' }
    New-Item -ItemType Directory -Path (Split-Path $outFile -Parent) -Force | Out-Null
    Invoke-WebRequest -Uri "$base/openapi/v1.json" -OutFile $outFile -UseBasicParsing
    Write-Host "Wrote $outFile"
}
finally {
    Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
}