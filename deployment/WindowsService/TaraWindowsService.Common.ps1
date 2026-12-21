#Requires -Version 5.1
Set-StrictMode -Version Latest

function Get-TaraInstallSettings {
    param([string] $SettingsPath = (Join-Path $PSScriptRoot 'tara.install.settings.psd1'))
    Import-PowerShellDataFile -Path $SettingsPath
}

function Get-TaraInstallSourceRoot {
    param([string] $StartPath = $PSScriptRoot)

    $dir = Get-Item -LiteralPath $StartPath
    while ($null -ne $dir) {
        if (Test-Path -LiteralPath (Join-Path $dir.FullName 'tara.package.manifest.json')) {
            return $dir.FullName
        }

        if (Test-Path -LiteralPath (Join-Path $dir.FullName 'TARA.slnx')) {
            return $dir.FullName
        }

        $dir = $dir.Parent
    }

    throw "Could not locate TARA install source (package manifest or TARA.slnx) from '$StartPath'."
}

function Get-TaraRepoRoot {
    param([string] $StartPath = $PSScriptRoot)
    return Get-TaraInstallSourceRoot -StartPath $StartPath
}

function Assert-TaraAdministrator {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'This script must run in an elevated PowerShell session (Run as administrator).'
    }
}

function Set-TaraServiceEnvironment {
    param(
        [Parameter(Mandatory)]
        [string] $ServiceName,
        [Parameter(Mandatory)]
        [string[]] $Environment
    )

    $registryPath = "HKLM:\SYSTEM\CurrentControlSet\Services\$ServiceName"
    if (-not (Test-Path -LiteralPath $registryPath)) {
        throw "Service '$ServiceName' was not found at '$registryPath'."
    }

    New-ItemProperty -Path $registryPath -Name Environment -PropertyType MultiString -Value $Environment -Force | Out-Null
}

function Grant-TaraServiceDirectoryAccess {
    param(
        [Parameter(Mandatory)]
        [string] $Path,
        [Parameter(Mandatory)]
        [string] $Identity,
        [ValidateSet('Read', 'ReadAndExecute', 'Modify')]
        [string] $Rights = 'ReadAndExecute'
    )

    if (-not (Test-Path -LiteralPath $Path)) {
        New-Item -ItemType Directory -Path $Path -Force | Out-Null
    }

    $fileRights = switch ($Rights) {
        'Read' { [System.Security.AccessControl.FileSystemRights]::Read }
        'Modify' { [System.Security.AccessControl.FileSystemRights]::Modify }
        default { [System.Security.AccessControl.FileSystemRights]::ReadAndExecute }
    }

    $inherit = [System.Security.AccessControl.InheritanceFlags]::ContainerInherit -bor `
        [System.Security.AccessControl.InheritanceFlags]::ObjectInherit
    $rule = New-Object System.Security.AccessControl.FileSystemAccessRule(
        $Identity, $fileRights, $inherit, 'None', [System.Security.AccessControl.AccessControlType]::Allow)

    $acl = Get-Acl -LiteralPath $Path
    $acl.SetAccessRuleProtection($true, $false)
    $acl.AddAccessRule($rule)
    Set-Acl -LiteralPath $Path -AclObject $acl
}

function Publish-TaraProject {
    param(
        [Parameter(Mandatory)]
        [string] $ProjectPath,
        [Parameter(Mandatory)]
        [string] $OutputPath
    )

    dotnet publish $ProjectPath -c Release -o $OutputPath --no-self-contained
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed for '$ProjectPath'."
    }
}

function Copy-TaraSandboxSeed {
    param(
        [Parameter(Mandatory)]
        [string] $RepoRoot,
        [Parameter(Mandatory)]
        [string] $InstallRoot
    )

    $source = Join-Path $RepoRoot 'sandbox'
    $dest = Join-Path $InstallRoot 'sandbox'
    if (-not (Test-Path -LiteralPath (Join-Path $source 'TARA.Proxy.Host\appsettings.json'))) {
        throw "Sandbox seed not found under '$source'."
    }

    if (Test-Path -LiteralPath (Join-Path $dest 'TARA.Proxy.Host\appsettings.json')) {
        Write-Host "Sandbox already present at '$dest' — skipping seed (configuration preserved)."
        return $dest
    }

    Write-Host "Seeding sandbox configuration to '$dest'..."
    New-Item -ItemType Directory -Path $dest -Force | Out-Null
    Copy-Item -Path (Join-Path $source '*') -Destination $dest -Recurse -Force
    return $dest
}

function Backup-TaraSandbox {
    param(
        [Parameter(Mandatory)]
        [string] $SandboxRoot,
        [Parameter(Mandatory)]
        [string] $BackupRoot
    )

  if (-not (Test-Path -LiteralPath $SandboxRoot)) {
        return $null
    }

    New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $target = Join-Path $BackupRoot "sandbox-$stamp"
    Copy-Item -Path $SandboxRoot -Destination $target -Recurse -Force
    return $target
}