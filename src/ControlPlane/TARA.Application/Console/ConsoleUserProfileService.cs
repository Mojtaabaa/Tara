using System.Text.Json;
using TARA.Common.Sandbox;

namespace TARA.Application.Console;

public sealed class ConsoleUserProfileService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _filesRoot;
    private readonly string _managementAppFolder;

    public ConsoleUserProfileService(string managementAppFolder = "TARA.Management.API")
    {
        _managementAppFolder = managementAppFolder;
        _filesRoot = SandboxPathResolver.GetSandboxSharedFilesDirectory(managementAppFolder);
        Directory.CreateDirectory(_filesRoot);
    }

    public string GetUserDirectory(string username)
    {
        var safe = SanitizeUsername(username);
        var dir = Path.Combine(_filesRoot, "users", safe);
        Directory.CreateDirectory(dir);
        return dir;
    }

    public async Task<ConsoleUserProfile> GetProfileAsync(string username, CancellationToken cancellationToken)
    {
        var path = ProfileJsonPath(username);
        if (!File.Exists(path))
        {
            return new ConsoleUserProfile { DisplayName = username, Username = username };
        }

        await using var stream = File.OpenRead(path);
        var profile = await JsonSerializer.DeserializeAsync<ConsoleUserProfile>(stream, JsonOptions, cancellationToken)
            ?? new ConsoleUserProfile();
        profile.Username = username;
        if (string.IsNullOrWhiteSpace(profile.DisplayName))
        {
            profile.DisplayName = username;
        }

        return profile;
    }

    public async Task<ConsoleUserProfile> SaveProfileAsync(
        string username,
        string displayName,
        CancellationToken cancellationToken)
    {
        var profile = await GetProfileAsync(username, cancellationToken);
        profile.DisplayName = displayName.Trim();
        profile.Username = username;
        var path = ProfileJsonPath(username);
        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, profile, JsonOptions, cancellationToken);
        return profile;
    }

    public async Task<ConsoleUserProfile> SaveAvatarAsync(
        string username,
        Stream fileStream,
        string extension,
        CancellationToken cancellationToken)
    {
        var ext = NormalizeImageExtension(extension);
        var dir = GetUserDirectory(username);
        var fileName = $"avatar{ext}";
        var fullPath = Path.Combine(dir, fileName);

        await using (var output = File.Create(fullPath))
        {
            await fileStream.CopyToAsync(output, cancellationToken);
        }

        var profile = await GetProfileAsync(username, cancellationToken);
        profile.AvatarFileName = fileName;
        profile.Username = username;
        var path = ProfileJsonPath(username);
        await using var json = File.Create(path);
        await JsonSerializer.SerializeAsync(json, profile, JsonOptions, cancellationToken);
        return profile;
    }

    public string? GetAvatarPath(string username)
    {
        var profilePath = ProfileJsonPath(username);
        if (!File.Exists(profilePath))
        {
            return null;
        }

        var json = File.ReadAllText(profilePath);
        var profile = JsonSerializer.Deserialize<ConsoleUserProfile>(json, JsonOptions);
        if (profile?.AvatarFileName is null)
        {
            return null;
        }

        var path = Path.Combine(GetUserDirectory(username), profile.AvatarFileName);
        return File.Exists(path) ? path : null;
    }

    private string ProfileJsonPath(string username) =>
        Path.Combine(GetUserDirectory(username), "profile.json");

    private static string SanitizeUsername(string username)
    {
        var chars = username.Trim().ToLowerInvariant()
            .Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_')
            .ToArray();
        var safe = new string(chars).Trim('_');
        return string.IsNullOrEmpty(safe) ? "user" : safe;
    }

    private static string NormalizeImageExtension(string extension)
    {
        var ext = extension.Trim().ToLowerInvariant();
        if (!ext.StartsWith('.'))
        {
            ext = $".{ext}";
        }

        return ext switch
        {
            ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" => ext,
            _ => ".jpg",
        };
    }
}

public sealed class ConsoleUserProfile
{
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? AvatarFileName { get; set; }
}