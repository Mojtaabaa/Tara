namespace TARA.Common.Sandbox;

public static class SandboxPathResolver
{
    public const string SandboxRootEnvironmentVariable = "TARA_SANDBOX_ROOT";

    public static string ResolveSandboxRoot(string appFolderName)
    {
        var envRoot = Environment.GetEnvironmentVariable(SandboxRootEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(envRoot))
        {
            return ValidateAppFolder(Path.GetFullPath(envRoot), appFolderName);
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var sandbox = Path.Combine(dir.FullName, "sandbox");
            if (HasAppConfig(sandbox, appFolderName))
            {
                return sandbox;
            }

            dir = dir.Parent;
        }

        var sibling = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "sandbox"));
        return ValidateAppFolder(sibling, appFolderName);
    }

    public static string GetAppConfigurationDirectory(string appFolderName) =>
        Path.Combine(ResolveSandboxRoot(appFolderName), appFolderName);

  /// <summary>User uploads and console metadata (preserved across package updates).</summary>
    public static string GetSandboxSharedFilesDirectory(string appFolderName) =>
        Path.Combine(ResolveSandboxRoot(appFolderName), "files");

    private static bool HasAppConfig(string sandboxRoot, string appFolderName) =>
        File.Exists(Path.Combine(sandboxRoot, appFolderName, "appsettings.json"));

    private static string ValidateAppFolder(string sandboxRoot, string appFolderName)
    {
        if (!HasAppConfig(sandboxRoot, appFolderName))
        {
            throw new DirectoryNotFoundException(
                $"Sandbox appsettings not found at '{Path.Combine(sandboxRoot, appFolderName, "appsettings.json")}'. " +
                $"Set {SandboxRootEnvironmentVariable} to the sandbox root (parent of '{appFolderName}').");
        }

        return sandboxRoot;
    }
}