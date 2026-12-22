#Requires -Version 5.1
<#
.SYNOPSIS
    P2 node mTLS smoke — heartbeat on HTTPS with client certificate (no JWT).
#>
$ErrorActionPreference = "Stop"
$Root = Split-Path $PSScriptRoot -Parent
$NodeId = [Guid]::Parse("22222222-2222-2222-2222-222222222201")

function Get-HttpCode {
    param([string]$Url, [string[]]$ExtraArgs)
    $curlArgs = @("-s", "-o", "NUL", "-w", "%{http_code}") + $ExtraArgs + $Url
    return [int](curl.exe @curlArgs)
}

Write-Host "Building Management API and NodeMtlsSmoke (Release)..."
$apiProj = Join-Path $Root "src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj"
$smokeProj = Join-Path $Root "tools\NodeMtlsSmoke\NodeMtlsSmoke.csproj"
dotnet build $apiProj -c Release | Out-Null
dotnet build $smokeProj -c Release | Out-Null

$workDir = Join-Path $env:TEMP "tara-mtls-smoke-$PID"
New-Item -ItemType Directory -Path $workDir -Force | Out-Null

$certDir = Join-Path $workDir "certs"
$null = & (Join-Path $Root "scripts\New-TaraNodeDevCertificate.ps1") -NodeId $NodeId -OutputDirectory $certDir

$metaPath = Join-Path $certDir "node-$NodeId.meta.json"
if (-not (Test-Path -LiteralPath $metaPath)) {
    throw "Dev node certificate metadata was not written to $metaPath."
}
$meta = Get-Content -LiteralPath $metaPath -Raw | ConvertFrom-Json
$pfxPath = $meta.pfxPath
$thumbprint = $meta.thumbprint

$overridePath = Join-Path $workDir "mtls-override.json"
$override = @{
    Tara = @{
        NodeMtls = @{
            Enabled = $true
            AllowClientCertificateAuthentication = $true
            AllowInvalidClientCertificateChain = $true
            Bindings = @(
                @{
                    NodeId = $NodeId.ToString("D")
                    Thumbprint = $thumbprint
                }
            )
        }
    }
}
$overrideJson = $override | ConvertTo-Json -Depth 5
$utf8NoBom = New-Object System.Text.UTF8Encoding $false
[System.IO.File]::WriteAllText($overridePath, $overrideJson, $utf8NoBom)

$env:TARA_SANDBOX_ROOT = Join-Path $Root "sandbox"
$env:TARA_CONFIG_OVERRIDE = $overridePath

Get-NetTCPConnection -LocalPort 5117 -ErrorAction SilentlyContinue |
    ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }
Get-Process -Name "TARA.Management.API" -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

$api = Start-Process dotnet -ArgumentList @(
    "run", "--project", $apiProj,
    "--launch-profile", "api-node-mtls-smoke", "--no-build", "-c", "Release"
) -PassThru -WindowStyle Hidden -WorkingDirectory $Root

$liveUrl = "https://127.0.0.1:5117/health/live"
$ready = $false
for ($i = 0; $i -lt 40; $i++) {
    Start-Sleep -Seconds 1
    $probe = Get-HttpCode -Url $liveUrl -ExtraArgs @("-k")
    if ($probe -eq 200) {
        $ready = $true
        break
    }
}
if (-not $ready) {
    throw "Management API did not become ready on $liveUrl"
}

$heartbeatUrl = "https://127.0.0.1:5117/api/v1/nodes/$($NodeId.ToString('D'))/heartbeat"
$probeBody = Join-Path $workDir "heartbeat-probe.json"
'{"appliedVersion":0,"state":"Online"}' | Set-Content -LiteralPath $probeBody -Encoding ASCII -NoNewline
$unauthProbe = [int](curl.exe -sk -o NUL -w "%{http_code}" -X POST -H "Content-Type: application/json" --data-binary "@$probeBody" $heartbeatUrl)
if ($unauthProbe -ne 401) {
    throw "Pre-check: heartbeat without cert expected HTTP 401 on $heartbeatUrl but got $unauthProbe"
}
$pfxPath = (Resolve-Path -LiteralPath $pfxPath).Path
$smokeDll = Join-Path $Root "tools\NodeMtlsSmoke\bin\Release\net10.0\NodeMtlsSmoke.dll"

try {
    $code = 0
    $exitCode = 1
    $heartbeatOk = $false
    for ($attempt = 0; $attempt -lt 15; $attempt++) {
        $out = & dotnet $smokeDll $heartbeatUrl $pfxPath "tara-dev-node-cert" 2>&1
        $exitCode = $LASTEXITCODE
        $code = [int]($out | Select-Object -Last 1)
        if ($exitCode -eq 0 -and $code -in 200, 204) {
            $heartbeatOk = $true
            break
        }
        Start-Sleep -Seconds 1
    }
    if (-not $heartbeatOk) {
        throw "mTLS heartbeat expected HTTP 204 but got $code (exit $exitCode). Output: $out"
    }
    Write-Host "[PASS] mTLS heartbeat -> $code"

    & dotnet $smokeDll $heartbeatUrl "n/a" "--expect-unauth" | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "heartbeat without cert expected HTTP 401 but tool exited $LASTEXITCODE"
    }
    Write-Host "[PASS] no client cert rejected"
}
finally {
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Remove-Item Env:\TARA_CONFIG_OVERRIDE -ErrorAction SilentlyContinue
    Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item -LiteralPath $workDir -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host "P2 node mTLS smoke finished."