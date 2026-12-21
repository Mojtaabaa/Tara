@{
    ProxyServiceName        = 'TARA.Proxy'
    ManagementServiceName   = 'TARA.Management.API'
    DefaultInstallRoot      = 'C:\inetpub\Tara'
    DefaultIisSiteName      = 'TARA.Console'
    DefaultIisHttpPort      = 8080
    DefaultIisHttpsPort     = 443
    DefaultIisHostName      = ''          # e.g. 'tara.contoso.local' — override at install time
    DefaultIisSslThumbprint = ''          # set only in server-local copy after importing the cert
    ProxyFolderName         = 'TARA.Proxy.Host'
    ManagementFolderName    = 'TARA.Management.API'
    SandboxFolderName       = 'sandbox'
    ProxyDisplayName        = 'TARA Reverse Proxy (Data Plane)'
    ManagementDisplayName   = 'TARA Management API (Control Plane)'
}