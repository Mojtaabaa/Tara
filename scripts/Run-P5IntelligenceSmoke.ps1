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
$env:Tara__InMemoryDatabaseName = "tara-p5-intel-$([Guid]::NewGuid().ToString('N'))"
$env:Tara__Pilot__SeedDefaults = 'true'

$api = Start-Process dotnet -ArgumentList @(
    'run', '--project', (Join-Path $Root 'src\ControlPlane\TARA.Management.API'),
    '--launch-profile', 'http', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden -WorkingDirectory $Root

function Wait-Api {
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep 1
        $c = [int](curl.exe -s -o NUL -w '%{http_code}' 'http://127.0.0.1:5116/health/live')
        if ($c -eq 200) { return $true }
    }
    return $false
}

try {
    if (-not (Wait-Api)) { throw 'API not live' }
    $login = Invoke-RestMethod -Method Post -Uri "$apiBase/auth/login" -ContentType 'application/json' `
        -Body (@{ username = 'admin@tara.local'; password = 'Admin123!' } | ConvertTo-Json -Compress)
    $headers = @{ Authorization = "Bearer $($login.accessToken)" }

    $settings = Invoke-RestMethod -Uri "$apiBase/environments/$envId/intelligence/settings" -Headers $headers
    if ($null -eq $settings.environmentId) { throw 'Settings missing' }
    Write-Host '[PASS] intelligence settings'

    $replay = Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/intelligence/anomalies/replay" -Headers $headers `
        -ContentType 'application/json' -Body (@{
            samples = @(
                @{ value = 10; observedUtc = (Get-Date).ToUniversalTime().ToString('o') },
                @{ value = 12; observedUtc = (Get-Date).ToUniversalTime().ToString('o') },
                @{ value = 500; observedUtc = (Get-Date).ToUniversalTime().ToString('o') }
            )
        } | ConvertTo-Json -Depth 5 -Compress)
    if ($replay.sampleCount -lt 3) { throw 'Replay failed' }
    Write-Host '[PASS] anomaly replay'

    $tools = Invoke-RestMethod -Uri "$apiBase/environments/$envId/mcp/tools" -Headers $headers
    if ($tools.Count -lt 1) { throw 'MCP tools missing' }
    Write-Host '[PASS] MCP tools list'

    $rca = Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/intelligence/rca" -Headers $headers `
        -ContentType 'application/json' -Body (@{ symptom = 'high 5xx on canary' } | ConvertTo-Json -Compress)
    if (-not $rca.summary) { throw 'RCA missing' }
    Write-Host '[PASS] rule-based RCA'
}
finally {
    Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__UseInMemoryDatabase -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__InMemoryDatabaseName -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__Pilot__SeedDefaults -ErrorAction SilentlyContinue
}

Write-Host 'P5 intelligence smoke finished.'