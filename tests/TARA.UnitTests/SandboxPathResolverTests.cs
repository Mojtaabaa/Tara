using TARA.Common.Sandbox;

namespace TARA.UnitTests;

public class SandboxPathResolverTests
{
    [Fact]
    public void Resolve_uses_TARA_SANDBOX_ROOT_when_set()
    {
        var root = Path.Combine(Path.GetTempPath(), "tara-sandbox-test-" + Guid.NewGuid().ToString("N"));
        var appDir = Path.Combine(root, "TARA.Proxy.Host");
        Directory.CreateDirectory(appDir);
        File.WriteAllText(Path.Combine(appDir, "appsettings.json"), "{}");

        var previous = Environment.GetEnvironmentVariable(SandboxPathResolver.SandboxRootEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(SandboxPathResolver.SandboxRootEnvironmentVariable, root);
            var resolved = SandboxPathResolver.GetAppConfigurationDirectory("TARA.Proxy.Host");
            Assert.Equal(appDir, resolved);
        }
        finally
        {
            Environment.SetEnvironmentVariable(SandboxPathResolver.SandboxRootEnvironmentVariable, previous);
            Directory.Delete(root, recursive: true);
        }
    }
}