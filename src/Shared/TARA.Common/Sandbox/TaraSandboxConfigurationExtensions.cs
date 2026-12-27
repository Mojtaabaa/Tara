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

        // Sandbox JSON files are added after the host defaults, so re-apply environment variables to keep
        // the standard precedence (appsettings < appsettings.Environment < environment variables).
        var environmentOverrides = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string key && entry.Value is string value)
                environmentOverrides[key.Replace("__", ":", StringComparison.Ordinal)] = value;
        }
        builder.Configuration.AddInMemoryCollection(environmentOverrides);

        return builder;
    }
}