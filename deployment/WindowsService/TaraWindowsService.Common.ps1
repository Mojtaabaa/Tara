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
        throw @"
[TARA-ADMIN-001] This installer must run in an elevated PowerShell session.

How to fix:
  1. Close this window.
  2. Start menu -> type PowerShell -> right-click -> Run as administrator.
  3. Re-run the install command from the extracted package folder.

"@
    }
}

function Test-TaraDirectoryReadable {
    param(
        [Parameter(Mandatory)]
        [string] $Path
    )

    if (-not (Test-Path -LiteralPath $Path -ErrorAction SilentlyContinue)) {
        return $false
    }

    try {
        [void][System.IO.Directory]::EnumerateFileSystemEntries($Path)
        return $true
    }
    catch {
        return $false
    }
}

function Write-TaraInstallGuidance {
    param(
        [Parameter(Mandatory)]
        [ValidateSet(
            'LegacyAclLockout',
            'ServiceAlreadyExists',
            'ServiceIdentityAcl',
            'ServiceStartFailed',
            'IncompletePublish',
            'ProxyHealthTimeout',
            'SandboxMissing',
            'PartialInstallResume',
            'Generic'
        )]
        [string] $Topic,
        [string] $InstallRoot = 'C:\inetpub\Tara',
        [string] $ServiceName = 'TARA.Proxy',
        [string] $Detail = ''
    )

    $repairScript = Join-Path $InstallRoot 'deployment\WindowsService\Repair-TaraInstallAcls.ps1'
    $text = switch ($Topic) {
        'LegacyAclLockout' {
            @"
[TARA-ACL-001] Access denied under the install root (legacy installer ACL lockout).
$Detail

This often happens when an older package granted folder ACLs to the virtual service account only,
so Administrators can no longer read sandbox\ or finish installing Management API / IIS.

Fix (elevated PowerShell):
  Option A — repair script (package v0.2.2+):
    & '$repairScript' -InstallRoot '$InstallRoot'
  Option B — manual:
    takeown /f "$InstallRoot\sandbox" /r /d y
    icacls "$InstallRoot\sandbox" /reset /T /C
    icacls "$InstallRoot\sandbox" /grant Administrators:(OI)(CI)F SYSTEM:(OI)(CI)F /T
    (repeat for TARA.Proxy.Host and TARA.Management.API folders if needed)

Then complete install:
  .\Install-TaraSite.ps1 -InstallRoot '$InstallRoot' -IncludeManagementApi -ConfigureIis -Force
"@
        }
        'ServiceAlreadyExists' {
            @"
[TARA-SVC-002] Windows service '$ServiceName' is already installed.
$Detail

Re-run with -Force to repair ACLs, refresh binaries/service registration, and continue Management API / IIS:
  .\Install-TaraSite.ps1 -InstallRoot '$InstallRoot' -IncludeManagementApi -ConfigureIis -Force

Or repair only the proxy service:
  cd '$InstallRoot\deployment\WindowsService'
  .\Install-TaraProxyService.ps1 -InstallRoot '$InstallRoot' -RepoRoot '$InstallRoot' -SkipPublish -Force
"@
        }
        'IncompletePublish' {
            @"
[TARA-PUB-001] Published host binaries are incomplete under the install root.
$Detail

The .NET host needs TARA.Proxy.Host.runtimeconfig.json (and .deps.json) beside the .exe.
Without them, Windows runs the app as self-contained and fails with hostpolicy.dll / service start errors.

Fix (elevated PowerShell) — recopy from the **extracted package** folder (e.g. C:\TaraSetup):
  Copy-Item -Path 'C:\TaraSetup\TARA.Proxy.Host\*' -Destination '$InstallRoot\TARA.Proxy.Host\' -Recurse -Force
  Copy-Item -Path 'C:\TaraSetup\TARA.Management.API\*' -Destination '$InstallRoot\TARA.Management.API\' -Recurse -Force

Verify:
  Test-Path '$InstallRoot\TARA.Proxy.Host\TARA.Proxy.Host.runtimeconfig.json'

Then:
  .\Install-TaraSite.ps1 -InstallRoot '$InstallRoot' -IncludeManagementApi -ConfigureIis -Force
"@
        }
        'ServiceStartFailed' {
            @"
[TARA-SVC-003] Windows could not start service '$ServiceName'.
$Detail

Common fixes:
  1. Install (or repair) ASP.NET Core 10.0 **Hosting Bundle** on this server, then reboot:
     https://dotnet.microsoft.com/download/dotnet/10.0
     Verify:  dotnet --list-runtimes  (look for Microsoft.AspNetCore.App 10.x)
  2. Event Viewer:
     - Windows Logs -> System  (Source: Service Control Manager, Event IDs 7000 / 7023 / 7024)
     - Windows Logs -> Application (.NET Runtime / application errors)
  3. Port already in use (default proxy port 5080):
     netstat -ano | findstr :5080
  4. Repair folder ACLs and service registration:
     .\Repair-TaraInstallAcls.ps1 -InstallRoot '$InstallRoot'
     .\Install-TaraProxyService.ps1 -InstallRoot '$InstallRoot' -RepoRoot '$InstallRoot' -SkipPublish -Force
  5. Manual smoke test (elevated PowerShell, Ctrl+C to stop):
     cd '$InstallRoot\TARA.Proxy.Host'
     `$env:TARA_SANDBOX_ROOT = '$InstallRoot\sandbox'
     `$env:ASPNETCORE_ENVIRONMENT = 'Production'
     .\TARA.Proxy.Host.exe
"@
        }
        'ServiceIdentityAcl' {
            @"
[TARA-ACL-002] Could not grant folder ACL to virtual service account '$ServiceName'.
$Detail

Ensure the service is created and its logon account is configured before ACLs are applied (fixed in package v0.2.1+).
Update deployment\WindowsService\ from a current package, then:
  .\Install-TaraSite.ps1 -InstallRoot '$InstallRoot' -IncludeManagementApi -ConfigureIis -Force
"@
        }
        'ProxyHealthTimeout' {
            @"
[TARA-HEALTH-001] TARA.Proxy started but http://127.0.0.1:5080/health/live did not return HTTP 200 in time.
$Detail

Checks:
  - Get-Service TARA.Proxy  (Status should be Running)
  - sandbox\TARA.Proxy.Host\appsettings.Production.json -> Kestrel port 5080
  - Event Viewer -> Windows Logs -> Application ( .NET / TARA.Proxy errors )
  - Firewall rule allowing inbound TCP 5080 if testing remotely
  - Restart: Restart-Service TARA.Proxy
"@
        }
        'SandboxMissing' {
            @"
[TARA-SBX-001] Sandbox configuration not found under the install root.
$Detail

Run Install-TaraSite.ps1 from the extracted package folder (not from an empty install root).
The package must include a sandbox\ seed, or an existing install root must already contain sandbox\.
"@
        }
        'PartialInstallResume' {
            @"
[TARA-RESUME-001] A previous install left services or files in a partial state.
$Detail

Safe recovery:
  1. Repair ACLs:  .\Repair-TaraInstallAcls.ps1 -InstallRoot '$InstallRoot'
  2. Complete install with -Force:
     .\Install-TaraSite.ps1 -InstallRoot '$InstallRoot' -IncludeManagementApi -ConfigureIis -Force
"@
        }
        default {
            @"
[TARA-ERR-000] Install step failed.
$Detail

See README-INSTALL.md (troubleshooting) and docs\tara-technical-guide.html#install-guide in the package.
"@
        }
    }

    Write-Host ''
    Write-Host $text -ForegroundColor Yellow
    Write-Host ''
}

function Get-TaraPublishedHostMissingFiles {
    param(
        [Parameter(Mandatory)]
        [string] $HostDirectory,
        [Parameter(Mandatory)]
        [string] $HostBaseName
    )

    if (-not (Test-Path -LiteralPath $HostDirectory)) {
        return @($HostDirectory)
    }

    $required = @(
        "$HostBaseName.exe",
        "$HostBaseName.dll",
        "$HostBaseName.runtimeconfig.json",
        "$HostBaseName.deps.json"
    )

    $missing = [System.Collections.Generic.List[string]]::new()
    foreach ($file in $required) {
        $path = Join-Path $HostDirectory $file
        if (-not (Test-Path -LiteralPath $path)) {
            $missing.Add($file)
        }
    }

    # Unary comma: single-element arrays must not unwrap to a scalar (breaks .Count under Set-StrictMode).
    return ,$missing.ToArray()
}

function Assert-TaraPublishedHostLayout {
    param(
        [Parameter(Mandatory)]
        [string] $HostDirectory,
        [Parameter(Mandatory)]
        [string] $HostBaseName,
        [Parameter(Mandatory)]
        [string] $InstallRoot
    )

    $missing = Get-TaraPublishedHostMissingFiles -HostDirectory $HostDirectory -HostBaseName $HostBaseName
    if ((@($missing).Length) -eq 0) {
        return
    }

    $detail = "Folder: '$HostDirectory'`nMissing: $($missing -join ', ')"
    Write-TaraInstallGuidance -Topic IncompletePublish -InstallRoot $InstallRoot -Detail $detail
    throw "[TARA-PUB-001] Incomplete publish layout for '$HostBaseName'. See guidance above."
}

function Test-TaraAspNetCore10RuntimeInstalled {
    $dotnet = Join-Path ${env:ProgramFiles} 'dotnet\dotnet.exe'
    if (-not (Test-Path -LiteralPath $dotnet)) {
        return $false
    }

    $runtimes = & $dotnet --list-runtimes 2>&1 | Out-String
    return $runtimes -match 'Microsoft\.AspNetCore\.App 10\.'
}

function Get-TaraServiceStartDiagnostics {
    param(
        [Parameter(Mandatory)]
        [string] $ServiceName,
        [string] $InstallRoot,
        [string] $ExePath,
        [string] $SandboxRoot,
        [int] $HealthPort = 0
    )

    if ($HealthPort -le 0) {
        $HealthPort = if ($ServiceName -eq 'TARA.Management.API') { 5116 } else { 5080 }
    }

    $lines = [System.Collections.Generic.List[string]]::new()

    $svc = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
    if ($svc) {
        $lines.Add("Service status: $($svc.Status); StartType: $((Get-CimInstance Win32_Service -Filter ""Name='$ServiceName'"").StartMode)")
    }

    $qc = (sc.exe qc $ServiceName 2>&1) | Out-String
    $lines.Add('sc.exe qc:')
    $lines.Add($qc.Trim())

    if ($ExePath) {
        $lines.Add("Executable exists: $(Test-Path -LiteralPath $ExePath)")
    }

    if ($SandboxRoot) {
        $lines.Add("Sandbox readable: $(Test-TaraDirectoryReadable $SandboxRoot)")
        $appFolder = if ($ServiceName -eq 'TARA.Management.API') { 'TARA.Management.API' } else { 'TARA.Proxy.Host' }
        $marker = Join-Path $SandboxRoot "$appFolder\appsettings.Production.json"
        $lines.Add("Sandbox Production settings exist: $(Test-Path -LiteralPath $marker -ErrorAction SilentlyContinue)")
    }

    $lines.Add("ASP.NET Core 10 runtime installed: $(Test-TaraAspNetCore10RuntimeInstalled)")

    try {
        $portLines = (netstat -ano | Select-String ":$HealthPort\s") | ForEach-Object { $_.Line }
        if ($portLines) {
            $lines.Add("Port $HealthPort listeners:")
            $lines.Add(($portLines -join "`n"))
        }
        else {
            $lines.Add("Port ${HealthPort}: no listeners detected at diagnostic time.")
        }
    }
    catch {
        $lines.Add("Port check skipped: $($_.Exception.Message)")
    }

    try {
        $since = (Get-Date).AddMinutes(-10)
        $sys = Get-WinEvent -FilterHashtable @{
            LogName   = 'System'
            ProviderName = 'Service Control Manager'
            StartTime = $since
        } -MaxEvents 8 -ErrorAction SilentlyContinue |
            Where-Object { $_.Message -match [regex]::Escape($ServiceName) } |
            Select-Object -First 3 TimeCreated, Id, Message
        if ($sys) {
            $lines.Add('Recent Service Control Manager events:')
            foreach ($e in $sys) {
                $lines.Add("- $($e.TimeCreated) Id=$($e.Id) $($e.Message -replace '\s+', ' ')")
            }
        }
    }
    catch {
        $lines.Add('Could not read System event log (access or empty).')
    }

    return $lines -join "`n"
}

function Wait-TaraServiceStopped {
    param(
        [Parameter(Mandatory)]
        [string] $ServiceName,
        [int] $TimeoutSeconds = 60
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $svc = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
        if (-not $svc -or $svc.Status -eq 'Stopped') {
            return
        }
        Stop-Service -Name $ServiceName -Force -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 2
    }

    throw "[TARA-SVC-003] Service '$ServiceName' did not stop within $TimeoutSeconds seconds."
}

function Grant-TaraServiceInstallLayoutAccess {
    param(
        [Parameter(Mandatory)]
        [string] $InstallRoot,
        [Parameter(Mandatory)]
        [string] $ServiceIdentity,
        [Parameter(Mandatory)]
        [string] $ServiceName,
        [Parameter(Mandatory)]
        [string] $BinaryPath,
        [Parameter(Mandatory)]
        [string] $SandboxRoot,
        [ValidateSet('Read', 'ReadAndExecute', 'Modify')]
        [string] $SandboxRights = 'ReadAndExecute'
    )

    Grant-TaraServiceDirectoryAccess -Path $InstallRoot -Identity $ServiceIdentity -ServiceName $ServiceName -Rights ReadAndExecute
    Grant-TaraServiceDirectoryAccess -Path $BinaryPath -Identity $ServiceIdentity -ServiceName $ServiceName -Rights ReadAndExecute
    Grant-TaraServiceDirectoryAccess -Path $SandboxRoot -Identity $ServiceIdentity -ServiceName $ServiceName -Rights $SandboxRights
}

function Start-TaraWindowsService {
    param(
        [Parameter(Mandatory)]
        [string] $ServiceName,
        [string] $InstallRoot,
        [string] $ExePath,
        [string] $SandboxRoot
    )

    try {
        Start-Service -Name $ServiceName -ErrorAction Stop
    }
    catch {
        $diag = Get-TaraServiceStartDiagnostics -ServiceName $ServiceName -InstallRoot $InstallRoot `
            -ExePath $ExePath -SandboxRoot $SandboxRoot
        Write-Host $diag
        Write-TaraInstallGuidance -Topic ServiceStartFailed -InstallRoot $InstallRoot -ServiceName $ServiceName `
            -Detail "$diag`n`n$($_.Exception.Message)"
        throw "[TARA-SVC-003] Failed to start service '$ServiceName'. See guidance above."
    }
}

function Ensure-TaraInstallRootAccessible {
    param(
        [Parameter(Mandatory)]
        [string] $InstallRoot,
        [switch] $Quiet
    )

    if (-not (Test-Path -LiteralPath $InstallRoot)) {
        return
    }

    $settings = Get-TaraInstallSettings
    $checks = @(
        (Join-Path $InstallRoot 'sandbox')
        (Join-Path $InstallRoot $settings.ProxyFolderName)
    )

    $locked = $false
    foreach ($dir in $checks) {
        if ((Test-Path -LiteralPath $dir -ErrorAction SilentlyContinue) -and -not (Test-TaraDirectoryReadable $dir)) {
            $locked = $true
            break
        }
    }

    if (-not $locked) {
        return
    }

    if (-not $Quiet) {
        Write-Host '[TARA] Detected legacy folder ACL lockout — repairing before continuing...'
    }

    Repair-TaraLockedInstallDirectories -InstallRoot $InstallRoot

    foreach ($dir in $checks) {
        if ((Test-Path -LiteralPath $dir) -and -not (Test-TaraDirectoryReadable $dir)) {
            Write-TaraInstallGuidance -Topic LegacyAclLockout -InstallRoot $InstallRoot `
                -Detail "Directory still not readable after automatic repair: '$dir'"
            throw "[TARA-ACL-001] Install root is not accessible. See guidance above."
        }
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

function Resolve-TaraServiceAccountPrincipal {
    param(
        [Parameter(Mandatory)]
        [string] $Identity,
        [string] $ServiceName
    )

    $resolve = {
        $nt = New-Object System.Security.Principal.NTAccount($Identity)
        return $nt.Translate([System.Security.Principal.SecurityIdentifier])
    }

    try {
        return & $resolve
    }
    catch [System.Security.Principal.IdentityNotMappedException] {
        if (-not $ServiceName) { throw }

        $registryPath = "HKLM:\SYSTEM\CurrentControlSet\Services\$ServiceName"
        if (-not (Test-Path -LiteralPath $registryPath)) {
            throw "Service '$ServiceName' must be registered before ACLs for '$Identity'."
        }

        Start-Sleep -Milliseconds 400
        try {
            return & $resolve
        }
        catch {
            $msg = "Could not resolve '$Identity' for '$ServiceName'. Set the service logon account first (sc.exe config obj=). $($_.Exception.Message)"
            throw "[TARA-ACL-002] $msg"
        }
    }
}

function Grant-TaraServiceDirectoryAccess {
    param(
        [Parameter(Mandatory)]
        [string] $Path,
        [Parameter(Mandatory)]
        [string] $Identity,
        [string] $ServiceName,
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

    $principal = Resolve-TaraServiceAccountPrincipal -Identity $Identity -ServiceName $ServiceName

    $inherit = [System.Security.AccessControl.InheritanceFlags]::ContainerInherit -bor `
        [System.Security.AccessControl.InheritanceFlags]::ObjectInherit
    $rule = New-Object System.Security.AccessControl.FileSystemAccessRule(
        $principal, $fileRights, $inherit, 'None', [System.Security.AccessControl.AccessControlType]::Allow)

    $acl = Get-Acl -LiteralPath $Path
    # Keep inherited ACEs so Administrators can still manage sandbox and run subsequent installers.
    $acl.AddAccessRule($rule)

    $fullControl = [System.Security.AccessControl.FileSystemRights]::FullControl
    foreach ($trusted in @('BUILTIN\Administrators', 'NT AUTHORITY\SYSTEM')) {
        $trustedSid = (New-Object System.Security.Principal.NTAccount($trusted)).Translate(
            [System.Security.Principal.SecurityIdentifier])
        $trustedRule = New-Object System.Security.AccessControl.FileSystemAccessRule(
            $trustedSid, $fullControl, $inherit, 'None', [System.Security.AccessControl.AccessControlType]::Allow)
        $acl.AddAccessRule($trustedRule)
    }

    Set-Acl -LiteralPath $Path -AclObject $acl
}

function Repair-TaraLockedInstallDirectories {
    <#
    .SYNOPSIS
        Restores ACL inheritance after a broken install stripped operator access (legacy Grant-TaraServiceDirectoryAccess).
    #>
    param(
        [Parameter(Mandatory)]
        [string] $InstallRoot
    )

    Assert-TaraAdministrator
    $settings = Get-TaraInstallSettings
    $paths = @(
        (Join-Path $InstallRoot 'sandbox')
        (Join-Path $InstallRoot $settings.ProxyFolderName)
        (Join-Path $InstallRoot $settings.ManagementFolderName)
        (Join-Path $InstallRoot 'TARA.Console')
    )

    foreach ($path in $paths) {
        if (-not (Test-Path -LiteralPath $path -ErrorAction SilentlyContinue)) { continue }

        if (-not (Test-TaraDirectoryReadable $path)) {
            Write-Host "Taking ownership of '$path' (legacy ACL lockout)..."
            & takeown.exe /f $path /r /d y | Out-Null
        }

        Write-Host "Repairing ACL inheritance on '$path'..."
        & icacls.exe $path /reset /T /C | Out-Null
        if ($LASTEXITCODE -ge 8) {
            Write-Warning "icacls reset returned $LASTEXITCODE for '$path'."
        }
        & icacls.exe $path /grant 'Administrators:(OI)(CI)F' 'SYSTEM:(OI)(CI)F' /T /C | Out-Null
    }

    Write-Host '[OK] Directory ACL repair finished. Re-run service install scripts with -Force if needed.'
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

    Ensure-TaraInstallRootAccessible -InstallRoot $InstallRoot -Quiet

    $source = Join-Path $RepoRoot 'sandbox'
    $dest = Join-Path $InstallRoot 'sandbox'
    $seedMarker = Join-Path $source 'TARA.Proxy.Host\appsettings.json'
    try {
        $hasSeed = Test-Path -LiteralPath $seedMarker -ErrorAction Stop
    }
    catch [System.UnauthorizedAccessException] {
        Write-TaraInstallGuidance -Topic LegacyAclLockout -InstallRoot $InstallRoot `
            -Detail "Cannot read sandbox seed path: '$seedMarker'"
        throw '[TARA-ACL-001] Sandbox path is not accessible.'
    }

    if (-not $hasSeed) {
        Write-TaraInstallGuidance -Topic SandboxMissing -InstallRoot $InstallRoot -Detail "Expected: '$seedMarker'"
        throw '[TARA-SBX-001] Sandbox seed not found.'
    }

    if (Test-Path -LiteralPath (Join-Path $dest 'TARA.Proxy.Host\appsettings.json') -ErrorAction SilentlyContinue) {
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
    [CmdletBinding()]
    param([switch] $Quiet)
    Import-Module WebAdministration -ErrorAction Stop
    $module = Get-WebGlobalModule -Name 'RewriteModule' -ErrorAction SilentlyContinue
    if (-not $module) {
        if (-not $Quiet) {
            Write-Warning @"
IIS URL Rewrite Module is not installed. Console API proxy (/api -> Management API) will not work until you install:
  https://www.iis.net/downloads/microsoft/url-rewrite
Then re-run Install-TaraIisConsole.ps1 or recycle the site.
"@
        }
        return $false
    }

    return $true
}

function Test-TaraIisApplicationRequestRouting {
    [CmdletBinding()]
    param([switch] $Quiet)
    Import-Module WebAdministration -ErrorAction Stop
    $proxyModule = Get-WebGlobalModule -Name 'ApplicationRequestRouting' -ErrorAction SilentlyContinue
    if ($proxyModule) {
        return $true
    }

    if (-not $Quiet) {
        Write-Warning @"
IIS Application Request Routing (ARR) is not installed. Reverse-proxying /api to http://127.0.0.1:5116 usually returns IIS 502 until ARR is installed and proxy is enabled.
Install: https://www.iis.net/downloads/microsoft/application-request-routing
Then run: Enable-TaraIisArrProxy.ps1 (or re-run Install-TaraIisConsole.ps1 as Administrator).
"@
    }
    return $false
}

function Enable-TaraIisArrProxy {
    [CmdletBinding()]
    param(
        [switch] $Quiet
    )

    Import-Module WebAdministration -ErrorAction Stop
    if (-not (Test-TaraIisApplicationRequestRouting)) {
        if (-not $Quiet) {
            throw '[TARA-IIS-ARR-001] Application Request Routing is not installed.'
        }
        return $false
    }

    $appcmd = Join-Path $env:windir 'system32\inetsrv\appcmd.exe'
    if (-not (Test-Path -LiteralPath $appcmd)) {
        throw "appcmd.exe not found at '$appcmd'."
    }

    & $appcmd set config -section:system.webServer/proxy /enabled:true /commit:apphost | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to enable IIS reverse proxy (appcmd exit $LASTEXITCODE)."
    }

    if (-not $Quiet) {
        Write-Host '[OK] IIS server proxy enabled (ARR) for /api reverse proxy to Management API.'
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
    if ($base -notmatch '^https?://') {
        throw "ManagementApiBaseUri must be an absolute http/https URL (got '$ManagementApiBaseUri')."
    }
    $escapedBase = [System.Security.SecurityElement]::Escape($base)
    $configPath = Join-Path $ConsolePath 'web.config'
    $xml = @"
<?xml version="1.0" encoding="utf-8"?>
<!--
  TARA console (IIS): reverse-proxy /api/* and /health/* to Management API and SPA history fallback.
  Generated by TARA installer. Requires IIS URL Rewrite Module 2.x + ARR.
-->
<configuration>
  <system.webServer>
    <staticContent>
      <remove fileExtension=".webp" />
      <mimeMap fileExtension=".webp" mimeType="image/webp" />
      <remove fileExtension=".woff2" />
      <mimeMap fileExtension=".woff2" mimeType="font/woff2" />
    </staticContent>
    <proxy enabled="true" />
    <rewrite>
      <rules>
        <rule name="TARA.Management.Health" stopProcessing="true">
          <match url="^health/(.*)" />
          <action type="Rewrite" url="$escapedBase/health/{R:1}" />
        </rule>
        <rule name="TARA.Management.API" stopProcessing="true">
          <match url="^api/(.*)" />
          <action type="Rewrite" url="$escapedBase/api/{R:1}" />
        </rule>
        <rule name="TARA.Console SPA login route" stopProcessing="true">
          <match url="^login/?$" />
          <action type="Rewrite" url="/index.html" />
        </rule>
        <rule name="TARA.Console SPA" stopProcessing="true">
          <match url=".*" />
          <conditions logicalGrouping="MatchAll">
            <add input="{REQUEST_FILENAME}" matchType="IsFile" negate="true" />
          </conditions>
          <action type="Rewrite" url="/index.html" />
        </rule>
      </rules>
    </rewrite>
    <urlCompression doStaticCompression="true" doDynamicCompression="true" dynamicCompressionBeforeCache="true" />
    <httpCompression directory="%SystemDrive%\inetpub\temp\IIS Temporary Compressed Files">
      <scheme name="gzip" dll="%Windir%\system32\inetsrv\gzip.dll" />
      <staticTypes>
        <add mimeType="text/*" enabled="true" />
        <add mimeType="message/*" enabled="true" />
        <add mimeType="application/javascript" enabled="true" />
        <add mimeType="application/json" enabled="true" />
        <add mimeType="application/xml" enabled="true" />
        <add mimeType="image/svg+xml" enabled="true" />
      </staticTypes>
      <dynamicTypes>
        <add mimeType="text/*" enabled="true" />
        <add mimeType="message/*" enabled="true" />
        <add mimeType="application/javascript" enabled="true" />
        <add mimeType="application/json" enabled="true" />
      </dynamicTypes>
    </httpCompression>
    <httpProtocol>
      <customHeaders>
        <remove name="X-Powered-By" />
      </customHeaders>
    </httpProtocol>
  </system.webServer>
</configuration>
"@
    [System.IO.File]::WriteAllText($configPath, $xml, (New-Object System.Text.UTF8Encoding($false)))
    Write-Host "[OK] web.config -> $configPath (API/health rewrite to $base, gzip static)"
}

function Restart-TaraConsoleIisAppPool {
    param([string] $SiteName)
    $settings = Get-TaraInstallSettings
    if (-not $SiteName) { $SiteName = $settings.DefaultIisSiteName }
    $poolName = "$SiteName-AppPool"
    Import-Module WebAdministration -ErrorAction Stop
    if (-not (Test-Path -LiteralPath "IIS:\AppPools\$poolName")) {
        Write-Host "App pool '$poolName' not found — skipping recycle."
        return
    }
    $state = (Get-WebAppPoolState -Name $poolName).Value
    if ($state -eq 'Stopped') {
        Start-WebAppPool -Name $poolName
        Write-Host "[OK] Started IIS app pool '$poolName' (was stopped)."
    }
    else {
        Restart-WebAppPool -Name $poolName
        Write-Host "[OK] Recycled IIS app pool '$poolName'."
    }
}

function Test-TaraPackageChecksums {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $PackageRoot,
        [switch] $Quiet
    )

    $sumsPath = Join-Path $PackageRoot 'SHA256SUMS.json'
    if (-not (Test-Path -LiteralPath $sumsPath)) {
        throw "[TARA-PKG-001] Package checksum manifest not found at '$sumsPath'. Do not install from an incomplete or modified package."
    }

    try {
        $sums = Get-Content -LiteralPath $sumsPath -Raw -Encoding UTF8 | ConvertFrom-Json
    }
    catch {
        throw "[TARA-PKG-001] Package checksum manifest is unreadable at '$sumsPath': $($_.Exception.Message)"
    }

    $properties = @($sums.PSObject.Properties)
    if ($properties.Count -eq 0) {
        throw "[TARA-PKG-001] Package checksum manifest at '$sumsPath' is empty."
    }

    $missing = [System.Collections.Generic.List[string]]::new()
    $mismatch = [System.Collections.Generic.List[string]]::new()
    foreach ($property in $properties) {
        $relative = $property.Name
        if ([string]::IsNullOrWhiteSpace($relative)) { continue }
        $relativePath = $relative -replace '/', '\'
        $filePath = Join-Path $PackageRoot $relativePath
        if (-not (Test-Path -LiteralPath $filePath -PathType Leaf)) {
            $missing.Add($relative)
            continue
        }
        $actual = (Get-FileHash -LiteralPath $filePath -Algorithm SHA256).Hash.ToLowerInvariant()
        $expected = ([string]$property.Value).Trim().ToLowerInvariant()
        if ($actual -ne $expected) {
            $mismatch.Add($relative)
        }
    }

    if ($missing.Count -gt 0 -or $mismatch.Count -gt 0) {
        $detail = @()
        if ($missing.Count -gt 0) { $detail += "missing: $($missing -join ', ')" }
        if ($mismatch.Count -gt 0) { $detail += "hash mismatch: $($mismatch -join ', ')" }
        throw "[TARA-PKG-001] Package integrity check failed ($($detail -join '; ')). Re-copy the package and do not modify files inside it."
    }

    if (-not $Quiet) {
        Write-Host "[OK] Package integrity verified ($($properties.Count) files)."
    }
}

function Test-TaraPathsEqual {
    [CmdletBinding()]
    param(
        [string] $Left,
        [string] $Right
    )

    if ([string]::IsNullOrWhiteSpace($Left) -or [string]::IsNullOrWhiteSpace($Right)) {
        return $false
    }

    try {
        $leftPath = [System.IO.Path]::GetFullPath($Left).TrimEnd('\', '/')
        $rightPath = [System.IO.Path]::GetFullPath($Right).TrimEnd('\', '/')
        return [string]::Equals($leftPath, $rightPath, [StringComparison]::OrdinalIgnoreCase)
    }
    catch {
        return [string]::Equals(
            $Left.TrimEnd('\', '/'),
            $Right.TrimEnd('\', '/'),
            [StringComparison]::OrdinalIgnoreCase)
    }
}

function Get-TaraKestrelHealthBaseUrl {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $HostDirectory,
        [int] $DefaultPort,
        [string] $PreferredScheme = 'http'
    )

    foreach ($fileName in @('appsettings.Production.json', 'appsettings.json')) {
        $path = Join-Path $HostDirectory $fileName
        if (-not (Test-Path -LiteralPath $path)) { continue }
        try {
            $config = Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($null -eq $config -or $null -eq $config.Kestrel -or $null -eq $config.Kestrel.Endpoints) { continue }
            $urls = @()
            foreach ($endpoint in $config.Kestrel.Endpoints.PSObject.Properties) {
                $value = $endpoint.Value
                if ($null -ne $value -and $value.Url) { $urls += [string]$value.Url }
            }
            foreach ($scheme in @($PreferredScheme, 'http', 'https')) {
                foreach ($rawUrl in $urls) {
                    if ($rawUrl -match ('(?i)^' + [regex]::Escape($scheme) + '://(?<host>\[[^\]]+\]|[^/:]+):(?<port>\d+)')) {
                        $port = [int]$Matches['port']
                        return "${scheme}://127.0.0.1:${port}"
                    }
                }
            }
        }
        catch {
            # Fall through to the default port when a config is temporarily unreadable.
        }
    }

    return "${PreferredScheme}://127.0.0.1:${DefaultPort}"
}

function Wait-TaraHttpHealth {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $Url,
        [int] $TimeoutSeconds = 60,
        [int] $IntervalSeconds = 2
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $response = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 5
            if ([int]$response.StatusCode -eq 200) {
                return $true
            }
        }
        catch {
            # Retry until timeout.
        }
        Start-Sleep -Seconds $IntervalSeconds
    }

    return $false
}

function Test-TaraLocalTcpPortInUse {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [int] $Port
    )

    try {
        $connection = Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction Stop | Select-Object -First 1
        return ($null -ne $connection)
    }
    catch {
        return $false
    }
}

function Backup-TaraDirectory {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $Source,
        [Parameter(Mandatory)]
        [string] $BackupPath
    )

    if (-not (Test-Path -LiteralPath $Source)) { return $false }
    $parent = Split-Path -Path $BackupPath -Parent
    if ($parent -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }
    if (Test-Path -LiteralPath $BackupPath) {
        Remove-Item -LiteralPath $BackupPath -Recurse -Force
    }
    Copy-Item -LiteralPath $Source -Destination $BackupPath -Recurse -Force
    return $true
}

function Restore-TaraDirectoryBackup {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $BackupPath,
        [Parameter(Mandatory)]
        [string] $TargetPath
    )

    if (-not (Test-Path -LiteralPath $BackupPath)) { return $false }
    $parent = Split-Path -Path $TargetPath -Parent
    if ($parent -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }
    if (Test-Path -LiteralPath $TargetPath) {
        Remove-Item -LiteralPath $TargetPath -Recurse -Force
    }
    Copy-Item -LiteralPath $BackupPath -Destination $TargetPath -Recurse -Force
    return $true
}

function Merge-TaraJsonDefaults {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] $Target,
        [Parameter(Mandatory)] $Defaults,
        [Parameter(Mandatory)]
        [AllowEmptyCollection()]
        [System.Collections.Generic.List[string]] $Added,
        [string] $PathPrefix = ''
    )

    if ($null -eq $Defaults -or $Defaults -isnot [System.Management.Automation.PSCustomObject]) { return }
    if ($null -eq $Target -or $Target -isnot [System.Management.Automation.PSCustomObject]) { return }

    foreach ($prop in @($Defaults.PSObject.Properties)) {
        $name = $prop.Name
        $childPath = if ($PathPrefix) { "$PathPrefix.$name" } else { $name }
        $existing = $Target.PSObject.Properties[$name]
        if ($null -eq $existing) {
            $Target | Add-Member -NotePropertyName $name -NotePropertyValue $prop.Value -Force
            $Added.Add($childPath) | Out-Null
        }
        elseif ($null -ne $existing.Value -and $null -ne $prop.Value -and
            $existing.Value -is [System.Management.Automation.PSCustomObject] -and
            $prop.Value -is [System.Management.Automation.PSCustomObject]) {
            Merge-TaraJsonDefaults -Target $existing.Value -Defaults $prop.Value -Added $Added -PathPrefix $childPath
        }
    }
}

function Merge-TaraSandboxConfigDefaults {
    <#
    .SYNOPSIS
        Adds keys that exist in template JSON files but are missing in sandbox config files.
        Never overwrites existing values, secrets or arrays; arrays existing on disk are preserved.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $InstallRoot,
        [Parameter(Mandatory)]
        [string] $DefaultsRoot,
        [string] $BackupDirectory = ''
    )

    $results = New-Object System.Collections.Generic.List[object]
    if (-not (Test-Path -LiteralPath $DefaultsRoot)) { return $results }

    $defaultsFull = (Resolve-Path -LiteralPath $DefaultsRoot).Path.TrimEnd('\', '/')
    $sandboxRoot = Join-Path $InstallRoot 'sandbox'
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    $files = Get-ChildItem -LiteralPath $defaultsFull -Recurse -File -Filter '*.json' | Sort-Object FullName

    foreach ($file in $files) {
        $relative = $file.FullName.Substring($defaultsFull.Length).TrimStart('\', '/')
        $targetPath = Join-Path $sandboxRoot $relative
        try {
            $defaultObj = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json -ErrorAction Stop
        }
        catch {
            throw "[TARA-CFG-MERGE-001] Config template JSON is invalid at '$($file.FullName)': $($_.Exception.Message)"
        }

        if (Test-Path -LiteralPath $targetPath) {
            try {
                $targetObj = Get-Content -LiteralPath $targetPath -Raw -Encoding UTF8 | ConvertFrom-Json -ErrorAction Stop
            }
            catch {
                throw "[TARA-CFG-MERGE-002] Existing config JSON is invalid at '$targetPath' (no config was changed): $($_.Exception.Message)"
            }

            $added = New-Object System.Collections.Generic.List[string]
            Merge-TaraJsonDefaults -Target $targetObj -Defaults $defaultObj -Added $added
            if ($added.Count -eq 0) { continue }

            if (-not [string]::IsNullOrWhiteSpace($BackupDirectory)) {
                $backupFile = Join-Path $BackupDirectory $relative
                $backupParent = Split-Path -Path $backupFile -Parent
                if ($backupParent -and -not (Test-Path -LiteralPath $backupParent)) {
                    New-Item -ItemType Directory -Path $backupParent -Force | Out-Null
                }
                Copy-Item -LiteralPath $targetPath -Destination $backupFile -Force
            }

            $json = $targetObj | ConvertTo-Json -Depth 50
            $tempPath = "$targetPath.tmp-$([guid]::NewGuid().ToString('N'))"
            [System.IO.File]::WriteAllText($tempPath, $json, $utf8NoBom)
            Move-Item -LiteralPath $tempPath -Destination $targetPath -Force
            $results.Add([pscustomobject]@{
                    RelativePath = $relative
                    TargetPath   = $targetPath
                    Action       = 'merged'
                    AddedPaths   = $added.ToArray()
                })
        }
        else {
            $targetParent = Split-Path -Path $targetPath -Parent
            if ($targetParent -and -not (Test-Path -LiteralPath $targetParent)) {
                New-Item -ItemType Directory -Path $targetParent -Force | Out-Null
            }
            Copy-Item -LiteralPath $file.FullName -Destination $targetPath -Force
            $results.Add([pscustomobject]@{
                    RelativePath = $relative
                    TargetPath   = $targetPath
                    Action       = 'created'
                    AddedPaths   = @()
                })
        }
    }

    return $results
}