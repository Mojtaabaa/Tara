#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$envId = '11111111-1111-1111-1111-111111111101'
$apiBase = 'http://127.0.0.1:5116/api/v1'
$sandbox = Join-Path $Root 'sandbox'

Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

function Invoke-StatusCode([string] $Method, [string] $Uri, [hashtable] $Headers = @{}) {
    $args = @('-s', '-o', 'NUL', '-w', '%{http_code}', '-X', $Method, $Uri)
    if ($Headers.Authorization) { $args += @('-H', "Authorization: $($Headers.Authorization)") }
    return [int](curl.exe @args)
}

dotnet build "$Root\src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj" -c Release | Out-Null
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:TARA_SANDBOX_ROOT = $sandbox
$env:Tara__UseInMemoryDatabase = 'true'
$env:Tara__InMemoryDatabaseName = "tara-p5-remedial-$([Guid]::NewGuid().ToString('N'))"
$env:Tara__Pilot__SeedDefaults = 'true'

$api = Start-Process dotnet -ArgumentList @(
    'run', '--project', (Join-Path $Root 'src\ControlPlane\TARA.Management.API'),
    '--launch-profile', 'http', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden -WorkingDirectory $Root

function Wait-Api {
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep 1
        if ((Invoke-StatusCode GET 'http://127.0.0.1:5116/health/live') -eq 200) { return $true }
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
            routeId = 'path-service-b'; canaryClusterId = 'cluster-api-b-canary'; canaryWeightPercent = 5
        } | ConvertTo-Json -Compress) | Out-Null

    $activeBefore = Invoke-RestMethod -Uri "$apiBase/environments/$envId/publish/active" -Headers $headers
    $proposed = Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/intelligence/remedial-actions" -Headers $headers `
        -ContentType 'application/json' -Body (@{ actionType = 'ROLLBACK_CANARY'; targetId = 'path-service-b' } | ConvertTo-Json -Compress)
    $approved = Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/intelligence/remedial-actions/$($proposed.id)/approve" -Headers $headers
    if ($approved.status -ne 'Approved') { throw 'Approve failed' }

    $executed = Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/intelligence/remedial-actions/$($proposed.id)/execute" -Headers $headers
    if ($executed.status -ne 'Executed') { throw 'Execute failed' }
    $activeAfter = Invoke-RestMethod -Uri "$apiBase/environments/$envId/publish/active" -Headers $headers
    if ($activeAfter.version -le $activeBefore.version) { throw 'Remedial execute did not republish' }
    Write-Host "[PASS] remedial rollback canary + republish v$($activeAfter.version)"
}
finally {
    Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__UseInMemoryDatabase -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__InMemoryDatabaseName -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__Pilot__SeedDefaults -ErrorAction SilentlyContinue
}

Write-Host 'P5 remedial republish smoke finished.'