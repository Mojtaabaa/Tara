using System.Text.Json;

namespace TARA.UnitTests.Deployment;

public class InstallerManifestTests
{
    private static string RepoRoot => LocateRepoRoot();

    [Fact]
    public void Installer_settings_match_proxy_and_management_service_names()
    {
        var settingsPath = Path.Combine(RepoRoot, "deployment", "WindowsService", "tara.install.settings.psd1");
        var settings = File.ReadAllText(settingsPath);

        var proxyProgram = File.ReadAllText(Path.Combine(
            RepoRoot, "src", "DataPlane", "TARA.Proxy.Host", "Program.cs"));
        var apiProgram = File.ReadAllText(Path.Combine(
            RepoRoot, "src", "ControlPlane", "TARA.Management.API", "Program.cs"));

        Assert.Contains("ProxyServiceName        = 'TARA.Proxy'", settings);
        Assert.Contains("ManagementServiceName   = 'TARA.Management.API'", settings);
        Assert.Contains("ServiceName = \"TARA.Proxy\"", proxyProgram);
        Assert.Contains("ServiceName = \"TARA.Management.API\"", apiProgram);
    }

    [Fact]
    public void Site_package_scripts_exist()
    {
        var build = Path.Combine(RepoRoot, "deployment", "Package", "Build-TaraSiteInstallPackage.ps1");
        var install = Path.Combine(RepoRoot, "deployment", "Package", "Install-TaraSite.ps1");
        var iis = Path.Combine(RepoRoot, "deployment", "Package", "Install-TaraIisConsole.ps1");
        Assert.True(File.Exists(build));
        Assert.True(File.Exists(install));
        Assert.True(File.Exists(iis));
    }

    [Fact]
    public void Default_install_root_is_inetpub_tara()
    {
        var settingsPath = Path.Combine(RepoRoot, "deployment", "WindowsService", "tara.install.settings.psd1");
        var settings = File.ReadAllText(settingsPath);
        Assert.Contains("DefaultInstallRoot      = 'C:\\inetpub\\Tara'", settings);
    }

    [Fact]
    public void Iis_install_script_supports_https_hostname()
    {
        var script = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "Package", "Install-TaraIisConsole.ps1"));
        Assert.Contains("HostName", script);
        Assert.Contains("SslThumbprint", script);
        Assert.Contains("SslFlags", script);
    }

    [Fact]
    public void Install_scripts_reference_sandbox_preservation()
    {
        var update = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "WindowsService", "Update-TaraProxyService.ps1"));
        var seed = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "WindowsService", "TaraWindowsService.Common.ps1"));

        Assert.Contains("sandbox untouched", update, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("configuration preserved", seed, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Install_script_supports_preview_preflight_and_site_parameters()
    {
        var script = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "Package", "Install-TaraSite.ps1"));

        Assert.Contains("[switch] $Preview", script);
        Assert.Contains("ProxyPort", script);
        Assert.Contains("ManagementApiPort", script);
        Assert.Contains("SqlConnectionStringFile", script);
        Assert.Contains("ManagementApiBaseUri", script);
        Assert.Contains("JwtSigningKeyFile", script);
        Assert.Contains("NodeApiKeyFile", script);
        Assert.Contains("AdminPasswordFile", script);
        Assert.Contains("TARA_INSTALL_SQL_CONNECTION_STRING", script);
        Assert.Contains("Assert-TaraInstallPreflight", script);
        Assert.Contains("Test-TaraPackageChecksums", script);
        Assert.Contains("IisHttpsOnly", script);
        Assert.Contains("SkipProxy", script);
    }

    [Fact]
    public void Update_script_supports_component_detection_backup_health_and_rollback()
    {
        var script = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "Package", "Update-TaraSite.ps1"));

        Assert.Contains("[switch] $SkipProxy", script);
        Assert.Contains("SkipManagementApi", script);
        Assert.Contains("SkipConsole", script);
        Assert.Contains("SkipDocs", script);
        Assert.Contains("NoBackup", script);
        Assert.Contains("NoRollbackOnFailure", script);
        Assert.Contains("SkipHealthCheck", script);
        Assert.Contains("Test-TaraPackageChecksums", script);
        Assert.Contains("Backup-TaraDirectory", script);
        Assert.Contains("Restore-TaraDirectoryBackup", script);
        Assert.Contains("Wait-TaraHttpHealth", script);
        Assert.Contains("RollingProxyUpgrade", script);
        Assert.Contains("IisSiteName", script);
        Assert.Contains("packageKind", script);
    }

    [Fact]
    public void Simple_update_wrapper_supports_preview_and_component_skips()
    {
        var script = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "Package", "Apply-OrderedUpdate.ps1"));

        Assert.Contains("[switch] $Preview", script);
        Assert.Contains("SkipProxy", script);
        Assert.Contains("SkipManagementApi", script);
        Assert.Contains("IisSiteName", script);
        Assert.Contains("Update-TaraSite.ps1", script);
    }

    [Fact]
    public void Build_scripts_use_metadata_version_and_sanitize_sandbox_seed()
    {
        var installBuild = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "Package", "Build-TaraSiteInstallPackage.ps1"));
        var updateBuild = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "Package", "Build-TaraSiteUpdatePackage.ps1"));

        Assert.Contains("Get-TaraMetadataVersion", installBuild);
        Assert.Contains("TaraMetadata.cs", installBuild);
        Assert.Contains("Copy-TaraSanitizedSandboxSeed", installBuild);
        Assert.Contains("appsettings.Development.json", installBuild);
        Assert.Contains("Invoke-TaraNpm", installBuild);
        Assert.Contains("npm.cmd", installBuild);
        Assert.Contains("START-HERE-FA.txt", installBuild);
        Assert.DoesNotContain("$Version = '0.1.0'", installBuild);

        Assert.Contains("Get-TaraMetadataVersion", updateBuild);
        Assert.Contains("TaraMetadata.cs", updateBuild);
        Assert.Contains("Invoke-TaraNpm", updateBuild);
        Assert.Contains("npm.cmd", updateBuild);
        Assert.DoesNotContain("$Version = '0.1.1'", updateBuild);
        Assert.DoesNotContain("Copy-Item -Path (Join-Path $RepoRoot 'sandbox')", updateBuild);
    }

    [Fact]
    public void Production_configs_share_consistent_proxy_port()
    {
        using var proxyDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(
            RepoRoot, "sandbox", "TARA.Proxy.Host", "appsettings.Production.json")));
        using var apiDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(
            RepoRoot, "sandbox", "TARA.Management.API", "appsettings.Production.json")));

        var proxyUrl = proxyDoc.RootElement
            .GetProperty("Kestrel").GetProperty("Endpoints").EnumerateObject()
            .Select(p => p.Value.GetProperty("Url").GetString() ?? string.Empty)
            .First();
        var proxyPort = new Uri(proxyUrl).Port;
        var analyticsProxyUri = apiDoc.RootElement
            .GetProperty("Tara").GetProperty("Analytics").GetProperty("ProxyBaseUri").GetString();

        Assert.NotNull(analyticsProxyUri);
        Assert.Equal(proxyPort, new Uri(analyticsProxyUri!).Port);
    }

    [Fact]
    public void Update_and_install_merge_new_sandbox_config_keys_without_overwriting()
    {
        var common = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "WindowsService", "TaraWindowsService.Common.ps1"));
        var update = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "Package", "Update-TaraSite.ps1"));
        var install = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "Package", "Install-TaraSite.ps1"));
        var updateBuild = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "Package", "Build-TaraSiteUpdatePackage.ps1"));

        Assert.Contains("function Merge-TaraJsonDefaults", common);
        Assert.Contains("function Merge-TaraSandboxConfigDefaults", common);
        Assert.Contains("TARA-CFG-MERGE-001", common);
        Assert.Contains("Merge-TaraSandboxConfigDefaults", update);
        Assert.Contains("config-defaults\\sandbox", update);
        Assert.Contains("$backupPath 'config'", update);
        Assert.Contains("Merge-TaraSandboxConfigDefaults", install);
        Assert.Contains("config-defaults\\sandbox", updateBuild);
        Assert.Contains("appsettings.Production.json", updateBuild);
    }

    [Fact]
    public void Production_configs_include_safe_link_defaults()
    {
        using var proxyDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(
            RepoRoot, "sandbox", "TARA.Proxy.Host", "appsettings.Production.json")));
        using var apiDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(
            RepoRoot, "sandbox", "TARA.Management.API", "appsettings.Production.json")));

        var proxyLink = proxyDoc.RootElement.GetProperty("Tara").GetProperty("Link");
        Assert.False(proxyLink.GetProperty("ResolverEnabled").GetBoolean());
        Assert.True(proxyLink.GetProperty("Analytics").TryGetProperty("IngestApiKey", out _));
        Assert.True(proxyLink.GetProperty("Security").TryGetProperty("NodeKey", out _));

        var apiLink = apiDoc.RootElement.GetProperty("Tara").GetProperty("Link");
        Assert.False(apiLink.GetProperty("Enabled").GetBoolean());
        Assert.Equal("https", apiLink.GetProperty("PublicScheme").GetString());
        Assert.True(apiLink.TryGetProperty("Resolver", out _));
        Assert.True(apiLink.GetProperty("Webhooks").TryGetProperty("SecretEncryptionKey", out var webhookKey));
        Assert.Equal(string.Empty, webhookKey.GetString());
    }

    [Fact]
    public void Iis_install_script_supports_https_only_and_module_preflight()
    {
        var script = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "Package", "Install-TaraIisConsole.ps1"));

        Assert.Contains("AllowMissingModules", script);
        Assert.Contains("Remove-TaraHttpBindings", script);
        Assert.Contains("ManagementApiBaseUri", script);
        Assert.Contains("Test-TaraIisUrlRewriteModule", script);
        Assert.Contains("Test-TaraIisApplicationRequestRouting", script);
    }

    [Fact]
    public void Uninstall_and_clean_install_scripts_support_preview_and_component_choices()
    {
        var uninstall = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "Package", "Run-TaraUninstallSite.ps1"));
        var clean = File.ReadAllText(Path.Combine(
            RepoRoot, "deployment", "Package", "Run-TaraCleanInstall.ps1"));

        Assert.Contains("[switch] $Preview", uninstall);
        Assert.Contains("SkipProxy", uninstall);
        Assert.Contains("SkipManagementApi", uninstall);
        Assert.Contains("[switch] $Preview", clean);
        Assert.Contains("SkipProxy", clean);
        Assert.Contains("SqlConnectionStringFile", clean);
    }

    [Fact]
    public void Service_update_scripts_backup_and_rollback_without_touching_sandbox()
    {
        foreach (var name in new[] { "Update-TaraProxyService.ps1", "Update-TaraManagementApiService.ps1" })
        {
            var script = File.ReadAllText(Path.Combine(
                RepoRoot, "deployment", "WindowsService", name));
            Assert.Contains("Backup-TaraDirectory", script);
            Assert.Contains("Restore-TaraDirectoryBackup", script);
            Assert.Contains("Wait-TaraHttpHealth", script);
            Assert.Contains("sandbox untouched", script, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static string LocateRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "TARA.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not find TARA.slnx from test output directory.");
    }
}