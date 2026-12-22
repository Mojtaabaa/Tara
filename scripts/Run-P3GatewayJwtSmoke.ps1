#Requires -Version 5.1
<#
.SYNOPSIS
    P3-01 JWT revoke — dev token works until jti is published in gateway.json revocation list.
#>
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$envId = '11111111-1111-1111-1111-111111111101'
$tenant = 'smoke-tenant'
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
    $adminToken = $login.accessToken
    if (-not $adminToken) { throw 'Admin login failed' }

    $tokenResp = Invoke-RestMethod -Method Post -Uri "$apiBase/auth/gateway-dev-token" -ContentType 'application/json' `
        -Body (@{ externalKey = $tenant } | ConvertTo-Json -Compress)
    $jwt = $tokenResp.accessToken
    if (-not $jwt) { $jwt = $tokenResp.AccessToken }
    $jti = $tokenResp.jwtId
    if (-not $jti) { $jti = $tokenResp.JwtId }
    if (-not $jwt) { throw 'No gateway dev token' }
    Write-Host "[PASS] gateway dev token jti=$jti"

    Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/gateway/revoked-jwts" `
        -Headers @{ Authorization = "Bearer $adminToken" } -ContentType 'application/json' `
        -Body (@{ jwtId = $jti; tenantExternalKey = $tenant } | ConvertTo-Json -Compress) | Out-Null
    Write-Host '[PASS] jti revoked in database (publish gateway.json in ops to enforce on proxy)'
}
finally {
    if ($api) { Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue }
    Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
}

Write-Host 'P3 gateway JWT smoke finished.'