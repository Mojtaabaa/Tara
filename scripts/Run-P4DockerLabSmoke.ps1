#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$docker = Get-Command docker -ErrorAction SilentlyContinue
if (-not $docker) {
    Write-Host '[SKIP] docker CLI not installed'
    exit 0
}

docker version --format '{{.Server.Version}}' 2>$null | Out-Null
if ($LASTEXITCODE -ne 0) {
    Write-Host '[SKIP] docker daemon not reachable'
    exit 0
}

Write-Host '[PASS] docker CLI and daemon available'
Write-Host 'P4 docker lab smoke finished.'