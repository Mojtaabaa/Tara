# Shared helper: empty LKG gateway.json overrides appsettings gateway routes — hide it during proxy smokes.
function Hide-TaraGatewayLkgForSmoke {
    param([string] $SandboxRoot)
    $path = Join-Path $SandboxRoot 'TARA.Proxy.Host\lkg\gateway.json'
    $backup = "$path.smoke-hidden"
    if (-not (Test-Path -LiteralPath $path)) {
        return $null
    }
    if (Test-Path -LiteralPath $backup) {
        Remove-Item -LiteralPath $backup -Force
    }
    Move-Item -LiteralPath $path -Destination $backup -Force
    return $backup
}

function Restore-TaraGatewayLkgForSmoke {
    param(
        [string] $SandboxRoot,
        [string] $BackupPath
    )
    $path = Join-Path $SandboxRoot 'TARA.Proxy.Host\lkg\gateway.json'
    if ($BackupPath -and (Test-Path -LiteralPath $BackupPath)) {
        if (Test-Path -LiteralPath $path) {
            Remove-Item -LiteralPath $path -Force
        }
        Move-Item -LiteralPath $BackupPath -Destination $path -Force
    }
}