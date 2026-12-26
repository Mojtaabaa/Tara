#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$envId = '11111111-1111-1111-1111-111111111101'
$apiBase = 'http://127.0.0.1:5116/api/v1'
$sandbox = Join-Path $Root 'sandbox'

Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

dotnet build "$Root\src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj" -c Release | Out-Null
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:TARA_SANDBOX_ROOT = $sandbox
$env:Tara__UseInMemoryDatabase = 'true'
$env:Tara__InMemoryDatabaseName = "tara-p4-canary-plan-$([Guid]::NewGuid().ToString('N'))"
$env:Tara__Pilot__SeedDefaults = 'true'

$api = Start-Process dotnet -ArgumentList @(
    'run', '--project', (Join-Path $Root 'src\ControlPlane\TARA.Management.API'),
    '--launch-profile', 'http', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden -WorkingDirectory $Root

function Wait-Api {
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep 1
        if ([int](curl.exe -s -o NUL -w '%{http_code}' 'http://127.0.0.1:5116/health/live') -eq 200) { return $true }
    }
    return $false
}

try {
    if (-not (Wait-Api)) { throw 'API not live' }
    $login = Invoke-RestMethod -Method Post -Uri "$apiBase/auth/login" -ContentType 'application/json' `
        -Body (@{ username = 'admin@tara.local'; password = 'Admin123!' } | ConvertTo-Json -Compress)
    $headers = @{ Authorization = "Bearer $($login.accessToken)" }

    Invoke-RestMethod -Method Put -Uri "$apiBase/environments/$envId/releases" -Headers $headers `
        -ContentType 'application/json' -Body (@{
            routeId = 'path-service-b'; canaryClusterId = 'cluster-api-b-canary'; canaryWeightPercent = 15
        } | ConvertTo-Json -Compress) | Out-Null

    $plan = Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/publish/plan" -Headers $headers
    if ($plan.validationErrors -and $plan.validationErrors.Count -gt 0) {
        throw ("Plan validation errors: " + ($plan.validationErrors -join '; '))
    }
    Write-Host '[PASS] canary release plan with merged destinations'
}
finally {
    Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__UseInMemoryDatabase -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__InMemoryDatabaseName -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__Pilot__SeedDefaults -ErrorAction SilentlyContinue
}

Write-Host 'P4 canary publish smoke finished.'