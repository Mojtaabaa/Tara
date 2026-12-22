#Requires -Version 5.1
<#
.SYNOPSIS
    P2-08 restore drill — backup sandbox, break routing config, restore zip, proxy routes again.
#>
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$installRoot = Join-Path $env:TEMP "tara-restore-drill-$(Get-Date -Format 'HHmmss')"
$sandbox = Join-Path $installRoot 'sandbox'
$seed = Join-Path $Root 'sandbox'

dotnet build "$Root\src\DataPlane\TARA.Proxy.Host\TARA.Proxy.Host.csproj" -c Release | Out-Null
dotnet build "$Root\poc\TARA.Poc.MockBackend\TARA.Poc.MockBackend.csproj" -c Release | Out-Null

$mock2 = Start-Process dotnet -ArgumentList @(
    'run', '--project', (Join-Path $Root 'poc\TARA.Poc.MockBackend'),
    '--launch-profile', 'mock-2', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 5

New-Item -ItemType Directory -Path $sandbox -Force | Out-Null
Copy-Item -Path (Join-Path $seed '*') -Destination $sandbox -Recurse -Force
$backupZip = Join-Path $installRoot 'backup.zip'
& (Join-Path $Root 'scripts\Backup-TaraSandbox.ps1') -InstallRoot $installRoot -OutputZip $backupZip

$devSettings = Join-Path $sandbox 'TARA.Proxy.Host\appsettings.Development.json'
$brokenPath = "$devSettings.broken"
Rename-Item -LiteralPath $devSettings -NewName (Split-Path $brokenPath -Leaf)
Write-Host '[STEP] renamed appsettings.Development.json to simulate config loss'

$env:TARA_SANDBOX_ROOT = $sandbox
$proxy = $null
$mock2 = $null

function Start-ProxyProcess {
    return Start-Process dotnet -ArgumentList @(
        'run', '--project', (Join-Path $Root 'src\DataPlane\TARA.Proxy.Host'),
        '--launch-profile', 'proxy-dev', '--no-build', '-c', 'Release'
    ) -PassThru -WindowStyle Hidden -WorkingDirectory $Root
}

function Wait-Ping([int]$Seconds) {
    $url = 'http://127.0.0.1:5081/service-b/api/ping'
    for ($i = 0; $i -lt $Seconds; $i++) {
        Start-Sleep 1
        $c = [int](curl.exe -s -o NUL -w '%{http_code}' $url)
        if ($c -eq 200) { return $true }
    }
    return $false
}

try {
  $proxy = Start-ProxyProcess
    Start-Sleep 8
    $pingBroken = [int](curl.exe -s -o NUL -w '%{http_code}' 'http://127.0.0.1:5081/service-b/api/ping')
    if ($pingBroken -eq 200) {
        Write-Warning "Route still returned 200 after config break ($pingBroken); continuing restore."
    }
    else {
        Write-Host "[PASS] route unavailable after config break (HTTP $pingBroken)"
    }

    Stop-Process -Id $proxy.Id -Force -ErrorAction SilentlyContinue
    $proxy = $null
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue

    & (Join-Path $Root 'scripts\Restore-TaraSandbox.ps1') -ZipPath $backupZip -InstallRoot $installRoot
    $env:TARA_SANDBOX_ROOT = $sandbox
    $proxy = Start-ProxyProcess

    if (-not (Wait-Ping 40)) { throw 'Route ping failed after sandbox restore' }
    Write-Host '[PASS] route works after restore'
}
finally {
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    if ($proxy) { Stop-Process -Id $proxy.Id -Force -ErrorAction SilentlyContinue }
    if ($mock2) { Stop-Process -Id $mock2.Id -Force -ErrorAction SilentlyContinue }
    Get-Process TARA.Proxy.Host, TARA.Poc.MockBackend -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item -LiteralPath $installRoot -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host 'P2 restore drill smoke finished.'