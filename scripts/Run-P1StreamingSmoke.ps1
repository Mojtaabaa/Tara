#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent

dotnet build "$Root\TARA.slnx" -c Release | Out-Null
$mock = Start-Process dotnet -ArgumentList @(
    'run', '--project', "$Root\poc\TARA.Poc.MockBackend",
    '--launch-profile', 'mock-1', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden
$env:TARA_SANDBOX_ROOT = Join-Path $Root 'sandbox'
$proxy = Start-Process dotnet -ArgumentList @(
    'run', '--project', "$Root\src\DataPlane\TARA.Proxy.Host",
    '--launch-profile', 'proxy-dev', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 8

try {
    $size = [int](curl.exe -s -o NUL -w '%{size_download}' http://127.0.0.1:5081/stream/large)
    $expected = 64 * 1024 * 256
    if ($size -ne $expected) {
        throw "stream/large via proxy expected $expected bytes, got $size"
    }
    Write-Host "[PASS] streaming $size bytes (TC-P1-08)"
}
finally {
    Stop-Process -Id $proxy.Id, $mock.Id -Force -ErrorAction SilentlyContinue
}