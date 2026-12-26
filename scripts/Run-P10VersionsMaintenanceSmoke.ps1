#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$apiBase = 'http://127.0.0.1:5116/api/v1'
$sandbox = Join-Path $Root 'sandbox'
$envId = '11111111-1111-1111-1111-111111111101'

Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

dotnet build "$Root\src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj" -c Release | Out-Null
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:TARA_SANDBOX_ROOT = $sandbox
$env:Tara__UseInMemoryDatabase = 'true'
$env:Tara__InMemoryDatabaseName = "tara-p10-$([Guid]::NewGuid().ToString('N'))"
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

    $anonSettings = Invoke-RestMethod -Method Get -Uri "$apiBase/console/settings"
    if ($null -eq $anonSettings.dashboardSla) { throw 'console/settings missing dashboardSla' }

    $login = Invoke-RestMethod -Method Post -Uri "$apiBase/auth/login" -ContentType 'application/json' `
        -Body (@{ username = 'admin@tara.local'; password = 'Admin123!' } | ConvertTo-Json -Compress)
    $token = $login.accessToken
    $headers = @{ Authorization = "Bearer $token" }

    $versions = Invoke-RestMethod -Method Get -Uri "$apiBase/environments/$envId/versions" -Headers $headers
    if ($null -eq $versions) { throw 'versions list null' }

    $windows = Invoke-RestMethod -Method Get -Uri "$apiBase/environments/$envId/maintenance/windows" -Headers $headers
    if ($null -eq $windows) { throw 'maintenance/windows null' }

    $activeVersion = 'none'
    try {
        $active = Invoke-RestMethod -Method Get -Uri "$apiBase/environments/$envId/publish/active" -Headers $headers
        $activeVersion = $active.version
    }
    catch {
        if ($_.Exception.Response.StatusCode.value__ -ne 404) { throw }
    }
    Write-Host "[PASS] versions=$($versions.Count) windows=$($windows.Count) active=$activeVersion"
}
finally {
    Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__UseInMemoryDatabase -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__InMemoryDatabaseName -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__Pilot__SeedDefaults -ErrorAction SilentlyContinue
}

Write-Host 'P10 versions/maintenance/console-settings smoke finished.'