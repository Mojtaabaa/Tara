using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TARA.Application.Abstractions;
using TARA.Common.Sandbox;

namespace TARA.Application.Console;

public sealed class ConsoleSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string _settingsPath;
    private readonly IAppCache? _cache;
    private readonly string _cacheKey;

    public ConsoleSettingsService(string managementAppFolder = "TARA.Management.API", IAppCache? cache = null)
    {
        var filesRoot = SandboxPathResolver.GetSandboxSharedFilesDirectory(managementAppFolder);
        Directory.CreateDirectory(filesRoot);
        _settingsPath = Path.Combine(filesRoot, "console-settings.json");
        _cache = cache;
        var pathHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_settingsPath)))[..16].ToLowerInvariant();
        _cacheKey = $"console:settings:{pathHash}";
    }

    public async Task<ConsoleSiteSettings> GetAsync(CancellationToken cancellationToken)
    {
        if (_cache is not { Enabled: true })
            return await LoadAsync(cancellationToken);

        var cached = await _cache.GetOrCreateAsync(
            _cacheKey,
            _ => LoadAsync(cancellationToken),
            new CacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60),
                Tags = [CacheTags.ConsoleSettings],
            },
            cancellationToken);

        return cached ?? new ConsoleSiteSettings();
    }

    public async Task<ConsoleSiteSettings> SaveAsync(ConsoleSiteSettings settings, CancellationToken cancellationToken)
    {
        await using (var stream = File.Create(_settingsPath))
        {
            await JsonSerializer.SerializeAsync(stream, settings, JsonOptions, cancellationToken);
        }

        if (_cache is { Enabled: true })
            _cache.RemoveByTag(CacheTags.ConsoleSettings);

        return settings;
    }

    private async Task<ConsoleSiteSettings> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_settingsPath))
        {
            return new ConsoleSiteSettings();
        }

        await using var stream = File.OpenRead(_settingsPath);
        return await JsonSerializer.DeserializeAsync<ConsoleSiteSettings>(stream, JsonOptions, cancellationToken)
            ?? new ConsoleSiteSettings();
    }
}

public sealed class DashboardSlaThresholds
{
    public double AvailabilityWarnPercent { get; set; } = 99;

    public double AvailabilityCritPercent { get; set; } = 95;

    public int LatencyP95WarnMs { get; set; } = 800;

    public int LatencyP95CritMs { get; set; } = 2000;
}

public sealed class SlaAlertSettings
{
    public bool Enabled { get; set; }

    public string? WebhookUrl { get; set; }

    /// <summary>Optional HMAC secret; sent as <c>X-Tara-Signature: sha256=...</c>.</summary>
    public string? WebhookSecret { get; set; }

    /// <summary>When true, Management API dispatches alerts (recommended). Browser dispatch is fallback only.</summary>
    public bool DispatchFromServer { get; set; } = true;

    public int AlertAfterMinutes { get; set; } = 5;
}

public sealed class ConsoleSiteSettings
{
    public bool RegistrationEnabled { get; set; }

    public DashboardSlaThresholds DashboardSla { get; set; } = new();

    /// <summary>Per-environment SLA overrides (environment id → thresholds).</summary>
    public Dictionary<string, DashboardSlaThresholds> EnvironmentDashboardSla { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public SlaAlertSettings SlaAlert { get; set; } = new();
}