using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace TARA.Common.Sandbox;

public static class TaraSandboxConfigurationExtensions
{
    public static IHostApplicationBuilder AddTaraSandboxConfiguration(
        this IHostApplicationBuilder builder,
        string appFolderName)
    {
        var appDir = SandboxPathResolver.GetAppConfigurationDirectory(appFolderName);
        var env = builder.Environment.EnvironmentName;

        builder.Configuration.AddJsonFile(
            Path.Combine(appDir, "appsettings.json"),
            optional: false,
            reloadOnChange: true);
        builder.Configuration.AddJsonFile(
            Path.Combine(appDir, $"appsettings.{env}.json"),
            optional: true,
            reloadOnChange: true);

        var configOverridePath = Environment.GetEnvironmentVariable("TARA_CONFIG_OVERRIDE");
        if (!string.IsNullOrWhiteSpace(configOverridePath))
        {
            builder.Configuration.AddJsonFile(configOverridePath, optional: false, reloadOnChange: false);
        }

        return builder;
    }
}