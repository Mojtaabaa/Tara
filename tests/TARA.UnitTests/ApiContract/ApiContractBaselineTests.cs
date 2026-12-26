using TARA.Application.Configuration;
using TARA.Common;

namespace TARA.UnitTests.ApiContract;

public sealed class ApiContractBaselineTests
{
    [Fact]
    public void OpenApi_info_version_matches_api_metadata()
    {
        var version = ReadOpenApiInfoVersion();
        Assert.Equal(TaraMetadata.ApiContractVersion, version);
    }

    [Fact]
    public void Configuration_portability_schema_documented_in_openapi_export()
    {
        var yaml = File.ReadAllText(Path.Combine(LocateRepoRoot(), "docs", "Contracts", "openapi.yaml"));
        Assert.Contains("EnvironmentConfigurationExport", yaml, StringComparison.Ordinal);
        Assert.Contains(
            $"- {ConfigurationPortabilityService.CurrentSchemaVersion}",
            yaml,
            StringComparison.Ordinal);
    }

    private static string ReadOpenApiInfoVersion()
    {
        var path = Path.Combine(LocateRepoRoot(), "docs", "Contracts", "openapi.yaml");
        var inInfo = false;
        foreach (var line in File.ReadLines(path))
        {
            if (line.StartsWith("info:", StringComparison.Ordinal))
            {
                inInfo = true;
                continue;
            }

            if (inInfo && line.StartsWith("  version:", StringComparison.Ordinal))
            {
                return line.Split(':', 2)[1].Trim();
            }

            if (inInfo && !line.StartsWith(' ') && !string.IsNullOrWhiteSpace(line))
            {
                break;
            }
        }

        throw new InvalidOperationException("Could not read info.version from openapi.yaml.");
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