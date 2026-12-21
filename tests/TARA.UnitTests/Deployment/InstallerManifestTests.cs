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