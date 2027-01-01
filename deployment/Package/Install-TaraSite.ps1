#Requires -Version 5.1
<#
.SYNOPSIS
    Installs TARA from an offline site package (no SDK required on the server).
.DESCRIPTION
    Supports fresh install, repair/reinstall (-Force), preview (-Preview), custom ports,
    optional SQL connection configuration, HTTP/HTTPS/HTTPS-only IIS binding and package integrity verification.
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [string] $PackageRoot,
    [switch] $IncludeManagementApi,
    [switch] $SkipProxy,
    [switch] $ConfigureIis,
    [int] $IisHttpPort,
    [int] $IisHttpsPort,
    [string] $IisHostName,
    [switch] $IisEnableHttps,
    [string] $IisSslThumbprint,
    [switch] $IisHttpsOnly,
    [string] $IisSiteName,
    [string] $IisCertificateStore = 'My',
    [string] $ManagementApiBaseUri,
    [int] $ProxyPort = 0,
    [int] $ManagementApiPort = 0,
    [string] $SqlConnectionString = '',
    [string] $SqlConnectionStringFile = '',
    [string] $JwtSigningKeyFile = '',
    [string] $NodeApiKeyFile = '',
    [string] $AdminPasswordFile = '',
    [string] $AdminUsername = '',
    [switch] $SkipPackageChecksum,
    [switch] $SkipPreflight,
    [switch] $SkipHealthCheck,
    [int] $HealthCheckTimeoutSeconds = 60,
    [switch] $AllowMissingIisModules,
    [switch] $Force,
    [switch] $Preview
)

$ErrorActionPreference = 'Stop'

if (-not $PackageRoot) {
    $PackageRoot = $PSScriptRoot
}

$manifestPath = Join-Path $PackageRoot 'tara.package.manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) {
    throw "Package manifest not found at '$manifestPath'."
}

$settingsPath = Join-Path $PackageRoot 'deployment\WindowsService\tara.install.settings.psd1'
if (-not (Test-Path -LiteralPath $settingsPath)) {
    throw 'Installer settings missing under package.'
}
$settings = Import-PowerShellDataFile -Path $settingsPath

if (-not $InstallRoot) {
    $InstallRoot = $settings.DefaultInstallRoot
}

. (Join-Path $PackageRoot 'deployment\WindowsService\TaraWindowsService.Common.ps1')

if (-not $Preview) {
    Assert-TaraAdministrator
}

# --- Parameter validation (fail before any mutation) ---
if ($ProxyPort -ne 0 -and ($ProxyPort -lt 1 -or $ProxyPort -gt 65535)) {
    throw "ProxyPort must be between 1 and 65535 (got $ProxyPort)."
}
if ($ManagementApiPort -ne 0 -and ($ManagementApiPort -lt 1 -or $ManagementApiPort -gt 65535)) {
    throw "ManagementApiPort must be between 1 and 65535 (got $ManagementApiPort)."
}
if ($IisHttpPort -and ($IisHttpPort -lt 1 -or $IisHttpPort -gt 65535)) {
    throw "IisHttpPort must be between 1 and 65535 (got $IisHttpPort)."
}
if ($IisHttpsPort -and ($IisHttpsPort -lt 1 -or $IisHttpsPort -gt 65535)) {
    throw "IisHttpsPort must be between 1 and 65535 (got $IisHttpsPort)."
}
if ($IisHttpsOnly -and -not $ConfigureIis) {
    throw 'IisHttpsOnly requires -ConfigureIis.'
}
if ($IisHttpsOnly) {
    $IisEnableHttps = $true
}
if ($IisSslThumbprint -and -not $IisEnableHttps) {
    throw 'IisSslThumbprint requires -IisEnableHttps or -IisHttpsOnly.'
}
if ($IisEnableHttps -and -not $ConfigureIis) {
    throw 'IisEnableHttps requires -ConfigureIis.'
}
if ($IisEnableHttps -and [string]::IsNullOrWhiteSpace($IisSslThumbprint) -and [string]::IsNullOrWhiteSpace($settings.DefaultIisSslThumbprint)) {
    throw 'HTTPS requires -IisSslThumbprint (or DefaultIisSslThumbprint in tara.install.settings.psd1).'
}
if ($IisEnableHttps -and [string]::IsNullOrWhiteSpace($IisSslThumbprint)) {
    $IisSslThumbprint = $settings.DefaultIisSslThumbprint
}
function Read-TaraSecretValue {
    param(
        [Parameter(Mandatory)][string] $Label,
        [string] $FilePath,
        [Parameter(Mandatory)][string] $EnvironmentVariable
    )
    if (-not [string]::IsNullOrWhiteSpace($FilePath)) {
        if (-not (Test-Path -LiteralPath $FilePath -PathType Leaf)) {
            throw "$Label file not found: '$FilePath'."
        }
        $value = (Get-Content -LiteralPath $FilePath -Raw -Encoding UTF8).Trim()
        if ([string]::IsNullOrWhiteSpace($value)) {
            throw "$Label file is empty: '$FilePath'."
        }
        return $value
    }
    $envValue = [Environment]::GetEnvironmentVariable($EnvironmentVariable)
    if (-not [string]::IsNullOrWhiteSpace($envValue)) {
        return $envValue.Trim()
    }
    return ''
}

if ($SqlConnectionString -and $SqlConnectionStringFile) {
    throw 'Specify either -SqlConnectionString or -SqlConnectionStringFile, not both.'
}
if ($SqlConnectionString) {
    $SqlConnectionString = $SqlConnectionString.Trim()
}
else {
    $SqlConnectionString = Read-TaraSecretValue -Label 'SQL connection string' -FilePath $SqlConnectionStringFile `
        -EnvironmentVariable 'TARA_INSTALL_SQL_CONNECTION_STRING'
}
$JwtSigningKey = Read-TaraSecretValue -Label 'JWT signing key' -FilePath $JwtSigningKeyFile `
    -EnvironmentVariable 'TARA_INSTALL_JWT_SIGNING_KEY'
$NodeApiKey = Read-TaraSecretValue -Label 'Node API key' -FilePath $NodeApiKeyFile `
    -EnvironmentVariable 'TARA_INSTALL_NODE_API_KEY'
$AdminPassword = Read-TaraSecretValue -Label 'Admin password' -FilePath $AdminPasswordFile `
    -EnvironmentVariable 'TARA_INSTALL_ADMIN_PASSWORD'
if ([string]::IsNullOrWhiteSpace($AdminUsername)) {
    $envAdminUsername = [Environment]::GetEnvironmentVariable('TARA_INSTALL_ADMIN_USERNAME')
    if (-not [string]::IsNullOrWhiteSpace($envAdminUsername)) { $AdminUsername = $envAdminUsername.Trim() }
}
if ($JwtSigningKey -and $JwtSigningKey.Length -lt 32) {
    throw '[TARA-CFG-005] JWT signing key must be at least 32 characters.'
}
if ($NodeApiKey -and $NodeApiKey.Length -lt 16) {
    throw '[TARA-CFG-006] Node API key must be at least 16 characters.'
}
if ($AdminPassword -and $AdminPassword.Length -lt 8) {
    throw '[TARA-CFG-007] Admin password must be at least 8 characters.'
}
$configOverridesRequested = $ProxyPort -gt 0 -or $ManagementApiPort -gt 0 -or
    -not [string]::IsNullOrWhiteSpace($SqlConnectionString) -or
    -not [string]::IsNullOrWhiteSpace($JwtSigningKey) -or
    -not [string]::IsNullOrWhiteSpace($NodeApiKey) -or
    -not [string]::IsNullOrWhiteSpace($AdminPassword) -or
    -not [string]::IsNullOrWhiteSpace($AdminUsername)

function Assert-TaraSitePackagePayload {
    param(
        [string] $Root,
        [object] $Settings,
        [bool] $NeedManagementApi,
        [bool] $NeedProxy = $true
    )

    $required = @(
        'sandbox'
        'deployment\WindowsService'
        'tara.package.manifest.json'
    )
    if ($NeedProxy) {
        $required += $Settings.ProxyFolderName
    }
    if ($NeedManagementApi) {
        $required += $Settings.ManagementFolderName
    }

    $missing = @()
    foreach ($name in $required) {
        $path = Join-Path $Root $name
        if (-not (Test-Path -LiteralPath $path)) {
            $missing += $name
        }
    }

    if ((@($missing).Length) -eq 0) {
        return
    }

    throw @"
Site package under '$Root' is incomplete.
Missing: $($missing -join ', ')

Build the offline package on a dev machine (with .NET 10 SDK):
  deployment\Package\Build-TaraSiteInstallPackage.ps1

Copy the ZIP to the server, expand to a folder such as C:\TaraSetup\TARA-Site-Install-v...,
run Install-TaraSite.ps1 from THAT folder (not from an empty C:\inetpub\Tara).

Example:
  cd C:\TaraSetup\TARA-Site-Install-v*
  .\Install-TaraSite.ps1 -InstallRoot 'C:\inetpub\Tara' -IncludeManagementApi -ConfigureIis -IisHostName 'tara.example.local'

If binaries are already under the install root, use Update-TaraSite.ps1 with an update package instead of a full site install.
"@
}

function Read-TaraJsonFile {
    param([Parameter(Mandatory)][string] $Path)
    return (Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json)
}

function Write-TaraJsonFile {
    param([Parameter(Mandatory)][string] $Path, [Parameter(Mandatory)] $Object)
    $json = $Object | ConvertTo-Json -Depth 50
    $dir = Split-Path -Path $Path -Parent
    if ($dir -and -not (Test-Path -LiteralPath $dir)) {
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
    }
    [System.IO.File]::WriteAllText($Path, $json, (New-Object System.Text.UTF8Encoding($false)))
}

function Set-TaraConfigPathValue {
    param(
        [Parameter(Mandatory)] $Root,
        [Parameter(Mandatory)][string[]] $Path,
        $Value
    )
    $current = $Root
    for ($i = 0; $i -lt ($Path.Count - 1); $i++) {
        $name = $Path[$i]
        $prop = $current.PSObject.Properties[$name]
        if ($null -eq $prop -or $null -eq $prop.Value) {
            $child = New-Object psobject
            $current | Add-Member -NotePropertyName $name -NotePropertyValue $child -Force
            $current = $child
        }
        else {
            $current = $prop.Value
        }
    }
    $last = $Path[$Path.Count - 1]
    $lastProp = $current.PSObject.Properties[$last]
    if ($null -eq $lastProp) {
        $current | Add-Member -NotePropertyName $last -NotePropertyValue $Value -Force
    }
    else {
        $lastProp.Value = $Value
    }
}

function Update-TaraConfigLocalPorts {
    param($Node, [int] $OldPort, [int] $NewPort)
    if ($null -eq $Node -or $Node -is [string]) { return }
    if ($Node -is [System.Collections.IEnumerable]) {
        foreach ($item in $Node) {
            Update-TaraConfigLocalPorts -Node $item -OldPort $OldPort -NewPort $NewPort
        }
        return
    }
    if ($Node -is [ValueType]) { return }

    foreach ($prop in @($Node.PSObject.Properties)) {
        $value = $prop.Value
        if ($value -is [string]) {
            $pattern = '(?i)((?:https?)://(?:127\.0\.0\.1|localhost|0\.0\.0\.0|\*|\+|\[::\]):)' + [regex]::Escape([string]$OldPort) + '\b'
            $replacement = '${1}' + [string]$NewPort
            $updated = [regex]::Replace($value, $pattern, $replacement)
            if ($updated -ne $value) {
                $prop.Value = $updated
            }
        }
        elseif ($null -ne $value) {
            Update-TaraConfigLocalPorts -Node $value -OldPort $OldPort -NewPort $NewPort
        }
    }
}

function Get-TaraConfigKestrelPort {
    param($Config, [int] $DefaultPort)
    if ($null -ne $Config -and $null -ne $Config.Kestrel -and $null -ne $Config.Kestrel.Endpoints) {
        foreach ($endpoint in $Config.Kestrel.Endpoints.PSObject.Properties) {
            $url = [string]$endpoint.Value.Url
            if ($url -match '^https?://[^/:]+:(\d+)') {
                return [int]$Matches[1]
            }
        }
    }
    return $DefaultPort
}

function Set-TaraInstalledProductionConfig {
    param(
        [string] $InstallRoot,
        [int] $ProxyPort,
        [int] $ManagementApiPort,
        [string] $SqlConnectionString,
        [string] $JwtSigningKey = '',
        [string] $NodeApiKey = '',
        [string] $AdminUsername = '',
        [string] $AdminPassword = ''
    )

    $proxyConfigPath = Join-Path $InstallRoot 'sandbox\TARA.Proxy.Host\appsettings.Production.json'
    $apiConfigPath = Join-Path $InstallRoot 'sandbox\TARA.Management.API\appsettings.Production.json'
    if (-not (Test-Path -LiteralPath $apiConfigPath)) {
        throw "Production configuration for Management API not found at '$apiConfigPath'."
    }
    $apiConfig = Read-TaraJsonFile -Path $apiConfigPath
    $proxyConfig = if (Test-Path -LiteralPath $proxyConfigPath) { Read-TaraJsonFile -Path $proxyConfigPath } else { $null }

    $changedProxy = $false
    $changedApi = $false

    if ($ProxyPort -gt 0) {
        $oldProxyPort = Get-TaraConfigKestrelPort -Config $proxyConfig -DefaultPort 5080
        if ($null -ne $proxyConfig -and $oldProxyPort -ne $ProxyPort) {
            Update-TaraConfigLocalPorts -Node $proxyConfig -OldPort $oldProxyPort -NewPort $ProxyPort
            $changedProxy = $true
        }
        if ($oldProxyPort -ne $ProxyPort) {
            Update-TaraConfigLocalPorts -Node $apiConfig -OldPort $oldProxyPort -NewPort $ProxyPort
            $changedApi = $true
        }
        Write-Host "[OK] Proxy port configured: $ProxyPort"
    }

    if ($ManagementApiPort -gt 0) {
        $oldApiPort = Get-TaraConfigKestrelPort -Config $apiConfig -DefaultPort 5116
        if ($oldApiPort -ne $ManagementApiPort) {
            Update-TaraConfigLocalPorts -Node $apiConfig -OldPort $oldApiPort -NewPort $ManagementApiPort
            $changedApi = $true
            if ($null -ne $proxyConfig) {
                Update-TaraConfigLocalPorts -Node $proxyConfig -OldPort $oldApiPort -NewPort $ManagementApiPort
                $changedProxy = $true
            }
        }
        Write-Host "[OK] Management API port configured: $ManagementApiPort"
    }

    if (-not [string]::IsNullOrWhiteSpace($SqlConnectionString)) {
        try {
            $builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder($SqlConnectionString)
            if ([string]::IsNullOrWhiteSpace($builder.DataSource) -or [string]::IsNullOrWhiteSpace($builder.InitialCatalog)) {
                throw 'Connection string must include Server/Data Source and Database/Initial Catalog.'
            }
        }
        catch {
            throw "[TARA-CFG-001] Invalid SQL connection string: $($_.Exception.Message)"
        }
        Set-TaraConfigPathValue -Root $apiConfig -Path @('ConnectionStrings', 'TARA_DB') -Value $SqlConnectionString
        $changedApi = $true
        Write-Host '[OK] SQL connection string written to Management API Production config (value hidden).'
    }

    if (-not [string]::IsNullOrWhiteSpace($JwtSigningKey)) {
        Set-TaraConfigPathValue -Root $apiConfig -Path @('Tara', 'Jwt', 'SigningKey') -Value $JwtSigningKey
        $changedApi = $true
        Write-Host '[OK] JWT signing key written to Management API Production config (value hidden).'
    }

    if (-not [string]::IsNullOrWhiteSpace($NodeApiKey)) {
        $apiNodes = @()
        if ($apiConfig.Tara -and $apiConfig.Tara.DevAuth -and $apiConfig.Tara.DevAuth.Nodes) {
            $apiNodes = @($apiConfig.Tara.DevAuth.Nodes)
        }
        $proxyNode = $null
        if ($null -ne $proxyConfig -and $proxyConfig.Tara -and $proxyConfig.Tara.Node) {
            $proxyNode = $proxyConfig.Tara.Node
        }
        $proxyNodeId = if ($proxyNode) { [string]$proxyNode.NodeId } else { '' }

        $targetNode = $null
        if ($proxyNodeId) {
            $targetNode = $apiNodes | Where-Object { [string]$_.NodeId -eq $proxyNodeId } | Select-Object -First 1
        }
        if (-not $targetNode -and $apiNodes.Count -gt 0) {
            $targetNode = $apiNodes[0]
        }

        if ($targetNode) {
            $targetNode | Add-Member -NotePropertyName 'ApiKey' -NotePropertyValue $NodeApiKey -Force
            $effectiveNodeId = [string]$targetNode.NodeId
        }
        else {
            $effectiveNodeId = if ($proxyNodeId) { $proxyNodeId } else { '22222222-2222-2222-2222-222222222201' }
            $environmentId = '11111111-1111-1111-1111-111111111101'
            $newNode = [pscustomobject]@{
                NodeId        = $effectiveNodeId
                ApiKey        = $NodeApiKey
                EnvironmentId = $environmentId
            }
            Set-TaraConfigPathValue -Root $apiConfig -Path @('Tara', 'DevAuth', 'Nodes') -Value (@($apiNodes) + $newNode)
        }

        if ($proxyNode) {
            $proxyNode | Add-Member -NotePropertyName 'NodeId' -NotePropertyValue $effectiveNodeId -Force
            $proxyNode | Add-Member -NotePropertyName 'ApiKey' -NotePropertyValue $NodeApiKey -Force
            $changedProxy = $true
        }
        else {
            Write-Warning 'Proxy Production config has no Tara:Node section; node API key was only written to Management API config.'
        }
        $changedApi = $true
        Write-Host '[OK] Node API key synchronized between Management API and Proxy Production configs (value hidden).'
    }

    if (-not [string]::IsNullOrWhiteSpace($AdminPassword) -or -not [string]::IsNullOrWhiteSpace($AdminUsername)) {
        $users = @()
        if ($apiConfig.Tara -and $apiConfig.Tara.DevAuth -and $apiConfig.Tara.DevAuth.Users) {
            $users = @($apiConfig.Tara.DevAuth.Users)
        }
        $adminUser = $null
        if (-not [string]::IsNullOrWhiteSpace($AdminUsername)) {
            $adminUser = $users | Where-Object { [string]$_.Username -ieq $AdminUsername } | Select-Object -First 1
        }
        if (-not $adminUser) {
            $adminUser = $users | Where-Object { [string]$_.Role -ieq 'Admin' } | Select-Object -First 1
        }

        if ($adminUser) {
            if (-not [string]::IsNullOrWhiteSpace($AdminUsername)) {
                $adminUser | Add-Member -NotePropertyName 'Username' -NotePropertyValue $AdminUsername -Force
            }
            if (-not [string]::IsNullOrWhiteSpace($AdminPassword)) {
                $adminUser | Add-Member -NotePropertyName 'Password' -NotePropertyValue $AdminPassword -Force
            }
        }
        elseif (-not [string]::IsNullOrWhiteSpace($AdminPassword)) {
            $username = if ($AdminUsername) { $AdminUsername } else { 'admin@tara.local' }
            $newUser = [pscustomobject]@{
                Username    = $username
                Password    = $AdminPassword
                Role        = 'Admin'
                DisplayName = 'TARA Admin'
            }
            Set-TaraConfigPathValue -Root $apiConfig -Path @('Tara', 'DevAuth', 'Users') -Value (@($users) + $newUser)
        }
        else {
            throw "[TARA-CFG-008] AdminUsername '$AdminUsername' did not match any configured user and -AdminPasswordFile was not supplied."
        }

        $changedApi = $true
        Write-Host '[OK] Admin console credentials updated in Management API Production config (values hidden).'
    }

    if ($changedApi) { Write-TaraJsonFile -Path $apiConfigPath -Object $apiConfig }
    if ($changedProxy -and $null -ne $proxyConfig -and (Test-Path -LiteralPath $proxyConfigPath)) {
        Write-TaraJsonFile -Path $proxyConfigPath -Object $proxyConfig
    }
}

function Assert-TaraInstallIisCertificate {
    param([string] $Thumbprint, [string] $StoreName)
    $normalized = ($Thumbprint -replace '\s', '').ToUpperInvariant()
    if ($normalized.Length -ne 40) {
        throw "SslThumbprint must be 40 hex characters (got length $($normalized.Length))."
    }
    $cert = Get-ChildItem -Path "Cert:\LocalMachine\$StoreName" -ErrorAction SilentlyContinue |
        Where-Object { ($_.Thumbprint -replace '\s', '').ToUpperInvariant() -eq $normalized } |
        Select-Object -First 1
    if (-not $cert) {
        throw "Certificate thumbprint '$normalized' was not found in LocalMachine\$StoreName."
    }
    if ($cert.NotAfter -le (Get-Date)) {
        throw "Certificate '$normalized' expired on $($cert.NotAfter.ToUniversalTime().ToString('u'))."
    }
    if ($cert.NotAfter -lt (Get-Date).AddDays(30)) {
        Write-Warning "Certificate '$normalized' expires soon ($($cert.NotAfter.ToUniversalTime().ToString('u'))). Renew it before expiry."
    }
    if (-not $cert.HasPrivateKey) {
        throw "Certificate '$normalized' has no private key and cannot be used for HTTPS."
    }
}

function Assert-TaraInstallPreflight {
    param(
        [string] $InstallRoot,
        [bool] $ConfigureIis,
        [bool] $IisEnableHttps,
        [string] $IisSslThumbprint,
        [string] $IisCertificateStore,
        [string] $SqlConnectionString,
        [bool] $AllowMissingIisModules,
        [bool] $Preview
    )
    Write-Host 'Running install preflight checks...'
    if (-not (Test-TaraAspNetCore10RuntimeInstalled)) {
        throw '[TARA-PRE-001] ASP.NET Core 10 runtime was not found. Install the .NET 10 Hosting Bundle and re-run.'
    }
    Write-Host '[OK] ASP.NET Core 10 runtime detected.'

    if ($ConfigureIis) {
        if (-not (Get-Service -Name W3SVC -ErrorAction SilentlyContinue)) {
            throw '[TARA-PRE-IIS-001] IIS (W3SVC) is not installed. Install IIS 10 (Static Content) or omit -ConfigureIis.'
        }
        $rewriteOk = $false
        $arrOk = $false
        try {
            $rewriteOk = Test-TaraIisUrlRewriteModule -Quiet
            $arrOk = Test-TaraIisApplicationRequestRouting -Quiet
        }
        catch {
            if (-not $Preview) { throw "[TARA-PRE-IIS-002] Could not verify IIS modules: $($_.Exception.Message)" }
            Write-Warning "Could not verify IIS modules in preview: $($_.Exception.Message)"
        }
        if (-not $rewriteOk -or -not $arrOk) {
            $missing = @()
            if (-not $rewriteOk) { $missing += 'URL Rewrite 2.x (https://www.iis.net/downloads/microsoft/url-rewrite)' }
            if (-not $arrOk) { $missing += 'Application Request Routing (https://www.iis.net/downloads/microsoft/application-request-routing)' }
            $message = '[TARA-PRE-IIS-003] Required IIS module(s) missing: ' + ($missing -join '; ')
            if ($AllowMissingIisModules) {
                Write-Warning "$message. Continuing because -AllowMissingIisModules was supplied."
            }
            else {
                throw "$message. Install them, then re-run with -Force (or pass -AllowMissingIisModules for an incomplete console)."
            }
        }
        else {
            Write-Host '[OK] IIS URL Rewrite and ARR detected.'
        }
    }

    if ($IisEnableHttps) {
        Assert-TaraInstallIisCertificate -Thumbprint $IisSslThumbprint -StoreName $IisCertificateStore
        Write-Host '[OK] HTTPS certificate found in LocalMachine certificate store.'
    }

    if (-not [string]::IsNullOrWhiteSpace($SqlConnectionString)) {
        try {
            $builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder($SqlConnectionString)
            $connection = New-Object System.Data.SqlClient.SqlConnection($builder.ConnectionString)
            $connection.ConnectionTimeout = 5
            $connection.Open()
            $command = $connection.CreateCommand()
            $command.CommandTimeout = 5
            $command.CommandText = 'SELECT 1'
            [void]$command.ExecuteScalar()
            $command.Dispose()
            $connection.Close()
            $connection.Dispose()
            Write-Host '[OK] SQL connection test succeeded (SELECT 1).'
        }
        catch {
            $safeMessage = $_.Exception.Message
            if ($safeMessage -match '(?i)password=') { $safeMessage = 'authentication/connection failed' }
            throw "[TARA-PRE-SQL-001] SQL connection test failed: $safeMessage"
        }
    }
    else {
        Write-Warning 'No -SqlConnectionString supplied. The package seed still uses LocalDB/pilot defaults; update the SQL connection before production use.'
    }

    try {
        $rootPath = [System.IO.Path]::GetFullPath($InstallRoot)
        $driveRoot = [System.IO.Path]::GetPathRoot($rootPath).TrimEnd('\')
        $drive = Get-PSDrive -Name $driveRoot.TrimEnd(':') -ErrorAction Stop
        $freeMb = [math]::Round($drive.Free / 1MB, 0)
        if ($freeMb -lt 100) {
            throw "Only ${freeMb} MB free on drive '$driveRoot'."
        }
        Write-Host "[OK] Target drive '$driveRoot' has ${freeMb} MB free."
    }
    catch {
        if ($_.Exception.Message -match 'Only \d+ MB free') { throw "[TARA-PRE-DISK-001] $($_.Exception.Message)" }
        Write-Warning "Could not check free disk space for '$InstallRoot': $($_.Exception.Message)"
    }
}

$installInPlace = Test-TaraPathsEqual -Left $PackageRoot -Right $InstallRoot
if ($installInPlace) {
    Write-Warning @"
PackageRoot and InstallRoot are the same directory ('$InstallRoot').
Full payload copy is skipped (deleting the folder would remove the source).

Use a separate extracted package folder as PackageRoot, or run deployment\WindowsService\Update-TaraProxyService.ps1 for in-place upgrades.
"@
    Assert-TaraSitePackagePayload -Root $InstallRoot -Settings $settings -NeedManagementApi:([bool]$IncludeManagementApi) -NeedProxy:(-not [bool]$SkipProxy)
}
else {
    Assert-TaraSitePackagePayload -Root $PackageRoot -Settings $settings -NeedManagementApi:([bool]$IncludeManagementApi) -NeedProxy:(-not [bool]$SkipProxy)
    if (-not $SkipPackageChecksum) {
        Test-TaraPackageChecksums -PackageRoot $PackageRoot
    }
    elseif (-not $Preview) {
        Write-Warning 'Package checksum verification skipped (-SkipPackageChecksum).'
    }
}

Write-Host 'TARA site install'
Write-Host "  Package: $(if (Test-Path -LiteralPath $PackageRoot) { (Resolve-Path -LiteralPath $PackageRoot).Path } else { $PackageRoot })"
Write-Host "  Target:  $InstallRoot"
if ($Preview) { Write-Host '  Mode:    PREVIEW (no files or services will be changed)' }

# Resolve target config for preflight port checks (existing sandbox if preserved, else package seed).
$existingProxyCfg = Join-Path $InstallRoot 'sandbox\TARA.Proxy.Host\appsettings.Production.json'
$existingApiCfg = Join-Path $InstallRoot 'sandbox\TARA.Management.API\appsettings.Production.json'
$seedProxyCfg = Join-Path $PackageRoot 'sandbox\TARA.Proxy.Host\appsettings.Production.json'
$seedApiCfg = Join-Path $PackageRoot 'sandbox\TARA.Management.API\appsettings.Production.json'
$effectiveProxyConfig = if (Test-Path -LiteralPath $existingProxyCfg) { $existingProxyCfg } else { $seedProxyCfg }
$effectiveApiConfig = if (Test-Path -LiteralPath $existingApiCfg) { $existingApiCfg } else { $seedApiCfg }
$effectiveProxyPort = if ($ProxyPort -gt 0) { $ProxyPort } else {
    if (Test-Path -LiteralPath $effectiveProxyConfig) {
        $cfg = Read-TaraJsonFile -Path $effectiveProxyConfig
        Get-TaraConfigKestrelPort -Config $cfg -DefaultPort 5080
    } else { 5080 }
}
$effectiveApiPort = if ($ManagementApiPort -gt 0) { $ManagementApiPort } else {
    if (Test-Path -LiteralPath $effectiveApiConfig) {
        $cfg = Read-TaraJsonFile -Path $effectiveApiConfig
        Get-TaraConfigKestrelPort -Config $cfg -DefaultPort 5116
    } else { 5116 }
}

$proxyServiceName = $settings.ProxyServiceName
$apiServiceName = $settings.ManagementServiceName
$proxyInstalled = Get-Service -Name $proxyServiceName -ErrorAction SilentlyContinue
$apiInstalled = Get-Service -Name $apiServiceName -ErrorAction SilentlyContinue

if (-not $SkipPreflight) {
    Assert-TaraInstallPreflight -InstallRoot $InstallRoot -ConfigureIis:([bool]$ConfigureIis) `
        -IisEnableHttps:([bool]$IisEnableHttps) -IisSslThumbprint $IisSslThumbprint `
        -IisCertificateStore $IisCertificateStore -SqlConnectionString $SqlConnectionString `
        -AllowMissingIisModules:([bool]$AllowMissingIisModules) -Preview:([bool]$Preview)

    # Port checks only when a fresh listener would collide; existing TARA services/site are allowed in repair mode.
    if (-not $SkipProxy -and -not $proxyInstalled -and (Test-TaraLocalTcpPortInUse -Port $effectiveProxyPort)) {
        throw "[TARA-PRE-PORT-001] TCP port $effectiveProxyPort is already in use. Choose another -ProxyPort or stop the conflicting service."
    }
    if ($IncludeManagementApi -and -not $apiInstalled -and (Test-TaraLocalTcpPortInUse -Port $effectiveApiPort)) {
        throw "[TARA-PRE-PORT-002] TCP port $effectiveApiPort is already in use. Choose another -ManagementApiPort or stop the conflicting service."
    }
    if ($ConfigureIis) {
        $siteNameToCheck = if ($IisSiteName) { $IisSiteName } else { $settings.DefaultIisSiteName }
        $siteExists = $false
        try {
            Import-Module WebAdministration -ErrorAction Stop
            $siteExists = $null -ne (Get-Website -Name $siteNameToCheck -ErrorAction SilentlyContinue)
        }
        catch { }
        if (-not $siteExists) {
            $httpPortToCheck = if ($IisHttpPort) { $IisHttpPort } else { [int]$settings.DefaultIisHttpPort }
            $httpsPortToCheck = if ($IisHttpsPort) { $IisHttpsPort } else { [int]$settings.DefaultIisHttpsPort }
            if (-not $IisHttpsOnly -and (Test-TaraLocalTcpPortInUse -Port $httpPortToCheck)) {
                throw "[TARA-PRE-PORT-003] TCP port $httpPortToCheck is already in use by another site. Use -IisHttpPort with a free port."
            }
            if ($IisEnableHttps -and (Test-TaraLocalTcpPortInUse -Port $httpsPortToCheck)) {
                throw "[TARA-PRE-PORT-004] TCP port $httpsPortToCheck is already in use by another site. Use -IisHttpsPort or configure a host header."
            }
        }
    }
}

if ($Preview) {
    Write-Host ''
    Write-Host 'Planned actions:'
    Write-Host "  1. Verify package payload and copy files to '$InstallRoot' (preserve existing sandbox if present)."
    if ($configOverridesRequested) {
        Write-Host '  2. Apply requested production configuration (ports, SQL connection and/or secret files; values hidden).'
    }
    if ($IncludeManagementApi) { Write-Host "  - Install/repair Windows service $apiServiceName." } else { Write-Host "  - Management API service: not installed (-IncludeManagementApi not supplied)." }
    if ($SkipProxy) { Write-Host "  - Proxy service: skipped (-SkipProxy)." } else { Write-Host "  - Install/repair Windows service $proxyServiceName." }
    if ($ConfigureIis) {
        $siteLabel = if ($IisSiteName) { $IisSiteName } else { $settings.DefaultIisSiteName }
        Write-Host "  - Configure IIS site '$siteLabel' (HTTPS=$IisEnableHttps, HTTPEnabled=$(-not $IisHttpsOnly))."
    }
    Write-Host 'Preview complete. No changes were made.'
    return
}

$selectedExistingServices = @()
if (-not $SkipProxy -and $proxyInstalled) { $selectedExistingServices += "$proxyServiceName is registered." }
if ($IncludeManagementApi -and $apiInstalled) { $selectedExistingServices += "$apiServiceName is registered." }
if ($selectedExistingServices.Count -gt 0 -and -not $Force) {
    Write-TaraInstallGuidance -Topic PartialInstallResume -InstallRoot $InstallRoot -Detail ($selectedExistingServices -join ' ')
    throw '[TARA-RESUME-001] Existing Windows service(s) detected. Re-run with -Force to repair ACLs and complete install.'
}

New-Item -ItemType Directory -Path $InstallRoot -Force | Out-Null
Ensure-TaraInstallRootAccessible -InstallRoot $InstallRoot

$payloadItems = @(
    $settings.ProxyFolderName
    $settings.ManagementFolderName
    'TARA.Console'
    'sandbox'
    'deployment'
    'docs'
    'tara.package.manifest.json'
    'SHA256SUMS.json'
    'README-INSTALL.md'
    'START-HERE-FA.txt'
    'Install-TaraSite.ps1'
    'Install-TaraIisConsole.ps1'
    'Run-TaraCleanInstall.ps1'
    'Run-TaraUninstallSite.ps1'
    'Uninstall-TaraIisConsole.ps1'
)

foreach ($item in $payloadItems) {
    $source = Join-Path $PackageRoot $item
    $target = Join-Path $InstallRoot $item

    if ($installInPlace) {
        if (Test-Path -LiteralPath $target) {
            Write-Host "In-place: keeping '$item'."
        }
        else {
            Write-Warning "In-place: '$item' is missing under install root."
        }
        continue
    }

    if (-not (Test-Path -LiteralPath $source)) {
        Write-Warning "Skipping '$item' - not present in package at '$source'."
        continue
    }
    if ($item -eq 'sandbox' -and (Test-Path -LiteralPath (Join-Path $target 'TARA.Proxy.Host\appsettings.json'))) {
        Write-Host "Preserving existing sandbox at '$target'."
        continue
    }

    if (Test-Path -LiteralPath $target) {
        Remove-Item -LiteralPath $target -Recurse -Force -ErrorAction SilentlyContinue
    }

    Copy-Item -Path $source -Destination $target -Recurse -Force
}

# Ensure runtime directories exist even when package seed is sanitized.
foreach ($dir in @(
    (Join-Path $InstallRoot 'sandbox\files'),
    (Join-Path $InstallRoot 'sandbox\TARA.Proxy.Host\lkg')
)) {
    if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
}

# Repair/upgrade over an existing sandbox: add keys introduced by the new package without touching existing values.
$seedSandbox = Join-Path $PackageRoot 'sandbox'
if (Test-Path -LiteralPath $seedSandbox) {
    $configBackup = Join-Path $InstallRoot ('backup\config-pre-install-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    $mergedConfigs = @(Merge-TaraSandboxConfigDefaults -InstallRoot $InstallRoot -DefaultsRoot $seedSandbox -BackupDirectory $configBackup)
    foreach ($mergeResult in $mergedConfigs) {
        $addedList = if ($mergeResult.AddedPaths -and @($mergeResult.AddedPaths).Count -gt 0) {
            (@($mergeResult.AddedPaths) -join ', ')
        }
        else { '(none)' }
        if ($mergeResult.Action -eq 'created') {
            Write-Host "[OK] $($mergeResult.RelativePath): created from package seed"
        }
        else {
            Write-Host "[OK] $($mergeResult.RelativePath): added $addedList"
        }
    }
    if (@($mergedConfigs).Count -gt 0) {
        Write-Host "[OK] Previous sandbox config backed up to '$configBackup'."
    }
}

# Apply optional production overrides before services start.
if ($configOverridesRequested) {
    Set-TaraInstalledProductionConfig -InstallRoot $InstallRoot -ProxyPort $ProxyPort `
        -ManagementApiPort $ManagementApiPort -SqlConnectionString $SqlConnectionString `
        -JwtSigningKey $JwtSigningKey -NodeApiKey $NodeApiKey `
        -AdminUsername $AdminUsername -AdminPassword $AdminPassword
}

foreach ($hostItem in @(
        @{ Folder = $settings.ProxyFolderName; Name = $settings.ProxyFolderName }
        @{ Folder = $settings.ManagementFolderName; Name = $settings.ManagementFolderName }
    )) {
    $hostDir = Join-Path $InstallRoot $hostItem.Folder
    if (-not (Test-Path -LiteralPath $hostDir)) { continue }
    $missing = Get-TaraPublishedHostMissingFiles -HostDirectory $hostDir -HostBaseName $hostItem.Name
    if ((@($missing).Length) -gt 0 -and -not $installInPlace) {
        $pkgHost = Join-Path $PackageRoot $hostItem.Folder
        if (Test-Path -LiteralPath $pkgHost) {
            Write-Warning "[TARA-PUB-001] Repairing incomplete '$($hostItem.Folder)' from package (missing: $($missing -join ', '))."
            Copy-Item -Path (Join-Path $pkgHost '*') -Destination $hostDir -Recurse -Force
        }
    }
}

$installerDir = Join-Path $InstallRoot 'deployment\WindowsService'
$commonArgs = @{
    InstallRoot = $InstallRoot
    RepoRoot      = $InstallRoot
    SkipPublish   = $true
}
if ($Force) { $commonArgs['Force'] = $true }
if ($SkipHealthCheck) { $commonArgs['SkipHealthCheck'] = $true }
if ($HealthCheckTimeoutSeconds -gt 0) { $commonArgs['HealthCheckTimeoutSeconds'] = $HealthCheckTimeoutSeconds }

try {
    if (-not $SkipProxy) {
        & (Join-Path $installerDir 'Install-TaraProxyService.ps1') @commonArgs
        Ensure-TaraInstallRootAccessible -InstallRoot $InstallRoot
    }

    if ($IncludeManagementApi) {
        & (Join-Path $installerDir 'Install-TaraManagementApiService.ps1') @commonArgs
    }
}
catch {
    $msg = $_.Exception.Message
    if ($msg -match '\[TARA-ACL-001\]') {
        Write-TaraInstallGuidance -Topic LegacyAclLockout -InstallRoot $InstallRoot -Detail $msg
    }
    elseif ($msg -notmatch '^\[TARA-') {
        Write-TaraInstallGuidance -Topic Generic -InstallRoot $InstallRoot -Detail $msg
    }
    throw
}

$effectiveApiBase = $ManagementApiBaseUri
if (-not $effectiveApiBase) {
    $apiPortForConsole = $ManagementApiPort
    if ($apiPortForConsole -le 0) {
        $apiCfgPath = Join-Path $InstallRoot 'sandbox\TARA.Management.API\appsettings.Production.json'
        if (Test-Path -LiteralPath $apiCfgPath) {
            $apiCfg = Read-TaraJsonFile -Path $apiCfgPath
            $apiPortForConsole = Get-TaraConfigKestrelPort -Config $apiCfg -DefaultPort 5116
        }
        else { $apiPortForConsole = 5116 }
    }
    $effectiveApiBase = "http://127.0.0.1:$apiPortForConsole"
}

if ($ConfigureIis) {
    $iisArgs = @{
        InstallRoot = $InstallRoot
        PackageRoot = $PackageRoot
        ManagementApiBaseUri = $effectiveApiBase
        CertificateStore = $IisCertificateStore
    }
    if ($IisSiteName) { $iisArgs['SiteName'] = $IisSiteName }
    if ($IisHttpPort) { $iisArgs['HttpPort'] = $IisHttpPort }
    if ($IisHttpsPort) { $iisArgs['HttpsPort'] = $IisHttpsPort }
    if ($IisHostName) { $iisArgs['HostName'] = $IisHostName }
    if ($IisEnableHttps) { $iisArgs['EnableHttps'] = $true }
    if ($IisSslThumbprint) { $iisArgs['SslThumbprint'] = $IisSslThumbprint }
    if ($IisHttpsOnly) {
        $iisArgs['HttpEnabled'] = $false
        $iisArgs['EnableHttps'] = $true
    }
    if ($AllowMissingIisModules) { $iisArgs['AllowMissingModules'] = $true }
    & (Join-Path $PackageRoot 'Install-TaraIisConsole.ps1') @iisArgs
}
elseif ($ManagementApiBaseUri -or $ManagementApiPort -gt 0) {
    Set-TaraConsoleIisWebConfig -ConsolePath (Join-Path $InstallRoot 'TARA.Console') -ManagementApiBaseUri $effectiveApiBase
}

# Report configuration warnings without printing secrets.
$apiProd = Join-Path $InstallRoot 'sandbox\TARA.Management.API\appsettings.Production.json'
if (Test-Path -LiteralPath $apiProd) {
    try {
        $cfg = Read-TaraJsonFile -Path $apiProd
        $conn = [string]$cfg.ConnectionStrings.TARA_DB
        if ($conn -match '(?i)\(localdb\)') {
            Write-Warning '[TARA-CFG-002] Management API Production config still uses LocalDB. Configure SQL Server 2022 in appsettings.Production.json (or reinstall with -SqlConnectionString/-SqlConnectionStringFile).'
        }
        if ($cfg.Tara -and $cfg.Tara.Pilot -and $cfg.Tara.Pilot.SeedDefaults -eq $true) {
            Write-Warning '[TARA-CFG-003] Tara:Pilot:SeedDefaults is true in Production config. Change pilot credentials or disable pilot seeding before Production use.'
        }
        if ($cfg.Tara -and $cfg.Tara.Jwt -and ([string]$cfg.Tara.Jwt.SigningKey) -match 'pilot-only|change-before-go-live') {
            Write-Warning '[TARA-CFG-004] JWT signing key is still a pilot placeholder. Replace it with a secret-store value.'
        }
    }
    catch { }
}

$proxyProd = Join-Path $InstallRoot 'sandbox\TARA.Proxy.Host\appsettings.Production.json'
if (Test-Path -LiteralPath $proxyProd) {
    try {
        $proxyCfg = Read-TaraJsonFile -Path $proxyProd
        if ($proxyCfg.Tara -and $proxyCfg.Tara.Node -and ([string]$proxyCfg.Tara.Node.ApiKey) -match 'pilot-node-api-key|change-before-go-live') {
            Write-Warning '[TARA-CFG-010] Node API key in Proxy/Management API Production config is still a pilot placeholder. Replace it with a secret-store value (or install with -NodeApiKeyFile).'
        }
    }
    catch { }
}

$proxyHealth = Get-TaraKestrelHealthBaseUrl -HostDirectory (Join-Path $InstallRoot 'sandbox\TARA.Proxy.Host') -DefaultPort $effectiveProxyPort
$apiHealth = Get-TaraKestrelHealthBaseUrl -HostDirectory (Join-Path $InstallRoot 'sandbox\TARA.Management.API') -DefaultPort $effectiveApiPort
$proxyHealthLine = if ($SkipProxy) { '(skipped - proxy service not installed)' } else { "$proxyHealth/health/live" }
$apiHealthLine = if ($IncludeManagementApi) { "$apiHealth/health/live" } else { "$apiHealth/health/live (API service not managed by this install)" }

Write-Host @"

Site installation complete.
  Install root: $InstallRoot
  Console static files: $(Join-Path $InstallRoot 'TARA.Console')
  Proxy health: $proxyHealthLine
  Management API health: $apiHealthLine
  SQL/API config: $(Join-Path $InstallRoot 'sandbox\TARA.Management.API\appsettings.Production.json')
  Proxy config:   $(Join-Path $InstallRoot 'sandbox\TARA.Proxy.Host\appsettings.Production.json')

"@
