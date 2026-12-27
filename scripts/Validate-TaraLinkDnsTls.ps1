#Requires -Version 5.1
<#
.SYNOPSIS
    TARA Link production DNS/TLS validation helper.
    Checks the _tara-link.<domain> TXT challenge, host A/CNAME resolution, TLS certificate
    validity/hostname/chain, negotiated protocol and HTTPS reachability.
    Exit code 0 = all checks passed; non-zero = at least one failed.
#>
param(
    [Parameter(Mandatory = $true)][string] $Domain,
    [string] $ExpectedToken,
    [string] $DnsServer,
    [string] $TlsHost,
    [int] $TlsPort = 443,
    [string] $HttpPath = '/health/ready',
    [string] $ExpectedHttpStatus = '200',
    [switch] $SkipDns,
    [switch] $SkipTls,
    [string] $OutputJson
)

$ErrorActionPreference = 'Stop'
if (-not $TlsHost) { $TlsHost = $Domain }
$result = [ordered]@{
    checkedUtc = (Get-Date).ToUniversalTime().ToString('o')
    dns = @()
    tls = $null
    http = $null
    passed = $false
    errors = @()
}

function Add-Failure([string]$Message) {
    $script:result.errors += $Message
    Write-Host "[FAIL] $Message"
}

if (-not $SkipDns) {
    $resolveParams = @{ Type = 'TXT'; DnsOnly = $true; ErrorAction = 'Stop' }
    if ($DnsServer) { $resolveParams.Server = $DnsServer }
    $recordName = "_tara-link.$Domain"
    try {
        $txtAnswers = @(Resolve-DnsName -Name $recordName @resolveParams)
        $strings = @()
        foreach ($answer in $txtAnswers) {
            if ($answer.Type -eq 'TXT' -or $answer.QueryType -eq 'TXT') {
                if ($answer.Strings) { $strings += @($answer.Strings) -join '' }
                elseif ($answer.NameHost) { $strings += [string]$answer.NameHost }
            }
        }
        $result.dns += [ordered]@{ name = $recordName; type = 'TXT'; values = $strings; ok = $true }
        if ($ExpectedToken) {
            $matched = $strings | Where-Object { $_.ToLowerInvariant().Contains($ExpectedToken.ToLowerInvariant()) }
            if (-not $matched) { Add-Failure "TXT $recordName does not contain expected token." }
            else { Write-Host "[PASS] TXT $recordName contains expected token." }
        }
        else {
            Write-Host "[PASS] TXT $recordName resolved: $($strings -join ' | ')"
        }
    }
    catch {
        $result.dns += [ordered]@{ name = $recordName; type = 'TXT'; values = @(); ok = $false; error = $_.Exception.Message }
        Add-Failure "TXT lookup $recordName failed: $($_.Exception.Message)"
    }

    foreach ($recordType in @('A', 'CNAME')) {
        $hostParams = @{ Type = $recordType; DnsOnly = $true; ErrorAction = 'Stop' }
        if ($DnsServer) { $hostParams.Server = $DnsServer }
        try {
            $answers = @(Resolve-DnsName -Name $Domain @hostParams)
            $values = @($answers | ForEach-Object { if ($_.IPAddress) { $_.IPAddress } elseif ($_.NameHost) { $_.NameHost } })
            $result.dns += [ordered]@{ name = $Domain; type = $recordType; values = $values; ok = $true }
            Write-Host "[PASS] $Domain $recordType -> $($values -join ', ')"
            break
        }
        catch {
            $result.dns += [ordered]@{ name = $Domain; type = $recordType; values = @(); ok = $false; error = $_.Exception.Message }
        }
    }
    if (-not ($result.dns | Where-Object { $_.ok -and $_.type -in @('A', 'CNAME') })) {
        Add-Failure "No A/CNAME record resolved for $Domain."
    }
}

if (-not $SkipTls) {
    $tcp = $null
    $ssl = $null
    try {
        $tcp = New-Object System.Net.Sockets.TcpClient
        $tcp.ReceiveTimeout = 10000
        $tcp.SendTimeout = 10000
        $connect = $tcp.BeginConnect($TlsHost, $TlsPort, $null, $null)
        if (-not $connect.AsyncWaitHandle.WaitOne(10000)) { throw 'TCP connect timed out.' }
        $tcp.EndConnect($connect)

        $script:tlsPolicyErrors = [System.Net.Security.SslPolicyErrors]::None
        $validate = [System.Net.Security.RemoteCertificateValidationCallback]{
            param($sender, $certificate, $chain, $errors)
            $script:tlsPolicyErrors = $errors
            return $true
        }
        $ssl = New-Object System.Net.Security.SslStream($tcp.GetStream(), $false, $validate)
        $ssl.AuthenticateAsClient($TlsHost)

        $cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($ssl.RemoteCertificate)
        $now = Get-Date
        $daysLeft = [math]::Round(($cert.NotAfter - $now).TotalDays, 1)
        $tlsInfo = [ordered]@{
            host = $TlsHost
            port = $TlsPort
            protocol = $ssl.SslProtocol.ToString()
            subject = $cert.Subject
            issuer = $cert.Issuer
            notBefore = $cert.NotBefore.ToUniversalTime().ToString('o')
            notAfter = $cert.NotAfter.ToUniversalTime().ToString('o')
            daysUntilExpiry = $daysLeft
            thumbprint = $cert.Thumbprint
            policyErrors = $script:tlsPolicyErrors.ToString()
            ok = $true
        }
        $result.tls = $tlsInfo
        if ($script:tlsPolicyErrors -ne [System.Net.Security.SslPolicyErrors]::None) {
            Add-Failure "TLS certificate validation errors: $($script:tlsPolicyErrors)"
        }
        if ($cert.NotAfter -le $now) { Add-Failure 'TLS certificate is expired.' }
        elseif ($daysLeft -lt 14) { Add-Failure "TLS certificate expires within 14 days ($daysLeft days)." }
        else { Write-Host "[PASS] TLS certificate valid for $daysLeft days ($($cert.Subject)) using $($ssl.SslProtocol)." }
    }
    catch {
        $result.tls = [ordered]@{ host = $TlsHost; port = $TlsPort; ok = $false; error = $_.Exception.Message }
        Add-Failure "TLS handshake to ${TlsHost}:${TlsPort} failed: $($_.Exception.Message)"
    }
    finally {
        if ($ssl) { $ssl.Dispose() }
        if ($tcp) { $tcp.Close() }
    }
}

if (-not $SkipTls) {
    $url = "https://${TlsHost}:${TlsPort}${HttpPath}"
    try {
        $code = [string](& curl.exe -sS -o NUL -w '%{http_code}' --max-time 15 $url)
        $result.http = [ordered]@{ url = $url; status = [int]$code; expected = $ExpectedHttpStatus; ok = ($code -eq $ExpectedHttpStatus) }
        if ($code -ne $ExpectedHttpStatus) { Add-Failure "HTTPS $url returned $code (expected $ExpectedHttpStatus)." }
        else { Write-Host "[PASS] HTTPS $url -> $code" }
    }
    catch {
        $result.http = [ordered]@{ url = $url; ok = $false; error = $_.Exception.Message }
        Add-Failure "HTTPS probe $url failed: $($_.Exception.Message)"
    }
}

$result.passed = ($result.errors.Count -eq 0)
if ($OutputJson) {
    $json = $result | ConvertTo-Json -Depth 10
    [System.IO.File]::WriteAllText($OutputJson, $json, (New-Object System.Text.UTF8Encoding($false)))
}
$result | ConvertTo-Json -Depth 10
if (-not $result.passed) { exit 1 }
