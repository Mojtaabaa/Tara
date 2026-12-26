#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$envId = '11111111-1111-1111-1111-111111111101'
$apiBase = 'http://127.0.0.1:5116/api/v1'
$sandbox = Join-Path $Root 'sandbox'

dotnet build "$Root\src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj" -c Release | Out-Null
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:TARA_SANDBOX_ROOT = $sandbox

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
    $token = $login.accessToken

    $history = Invoke-RestMethod -Method Get -Uri "$apiBase/environments/$envId/analytics/history?hours=24" `
        -Headers @{ Authorization = "Bearer $token" }
    if ($null -eq $history) { throw 'history response null' }

    $summaryNote = 'proxy-offline'
    try {
        $summaryResp = Invoke-WebRequest -Method Get -Uri "$apiBase/environments/$envId/analytics/summary" `
            -Headers @{ Authorization = "Bearer $token" } -UseBasicParsing
        $summaryNote = ($summaryResp.Content | ConvertFrom-Json).requestCount
    }
    catch [System.Net.WebException] {
        $resp = $_.Exception.Response
        if ($null -eq $resp -or [int]$resp.StatusCode -ne 503) { throw }
    }
    Write-Host "[PASS] analytics history count=$($history.Count) summary=$summaryNote"
}
finally {
    Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
}

Write-Host 'P9 analytics history smoke finished.'