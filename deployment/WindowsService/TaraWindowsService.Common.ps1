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

function Test-TaraIisUrlRewriteModule {
    Import-Module WebAdministration -ErrorAction Stop
    $module = Get-WebGlobalModule -Name 'RewriteModule' -ErrorAction SilentlyContinue
    if (-not $module) {
        Write-Warning @"
IIS URL Rewrite Module is not installed. Console API proxy (/api -> Management API) will not work until you install:
  https://www.iis.net/downloads/microsoft/url-rewrite
Then re-run Install-TaraIisConsole.ps1 or recycle the site.
"@
        return $false
    }

    return $true
}

function Set-TaraConsoleIisWebConfig {
    param(
        [Parameter(Mandatory)]
        [string] $ConsolePath,
        [string] $ManagementApiBaseUri = 'http://127.0.0.1:5116'
    )

    if (-not (Test-Path -LiteralPath $ConsolePath)) {
        throw "Console path not found: '$ConsolePath'."
    }

    $base = $ManagementApiBaseUri.TrimEnd('/')
    $configPath = Join-Path $ConsolePath 'web.config'
    $xml = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <system.webServer>
    <rewrite>
      <rules>
        <rule name="TARA.Management.API" stopProcessing="true">
          <match url="^api/(.*)" />
          <action type="Rewrite" url="$base/api/{R:1}" />
        </rule>
        <rule name="TARA.Console SPA" stopProcessing="true">
          <match url=".*" />
          <conditions logicalGrouping="MatchAll">
            <add input="{REQUEST_FILENAME}" matchType="IsFile" negate="true" />
            <add input="{REQUEST_FILENAME}" matchType="IsDirectory" negate="true" />
          </conditions>
          <action type="Rewrite" url="/index.html" />
        </rule>
      </rules>
    </rewrite>
    <httpProtocol>
      <customHeaders>
        <remove name="X-Powered-By" />
      </customHeaders>
    </httpProtocol>
  </system.webServer>
</configuration>
"@
    Set-Content -LiteralPath $configPath -Value $xml -Encoding UTF8
    Write-Host "[OK] web.config -> $configPath (API rewrite to $base)"
}