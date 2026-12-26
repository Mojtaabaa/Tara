using System.Text.Json;
using TARA.Common.Sandbox;

namespace TARA.Management.API.Console;

/// <summary>Persists last SLA webhook dispatch (dedupe per environment per UTC day).</summary>
public sealed class SlaAlertDispatchStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string _path;

    public SlaAlertDispatchStateStore()
    {
        var filesRoot = SandboxPathResolver.GetSandboxSharedFilesDirectory("TARA.Management.API");
        Directory.CreateDirectory(filesRoot);
        _path = Path.Combine(filesRoot, "sla-alert-dispatch-state.json");
    }

    public async Task<bool> TryClaimDailySlotAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        var state = await LoadAsync(cancellationToken);
        var key = environmentId.ToString("D");
        var day = DateTime.UtcNow.ToString("yyyy-MM-dd");
        if (state.LastDispatchDayUtc.TryGetValue(key, out var existing) && existing == day)
        {
            return false;
        }

        state.LastDispatchDayUtc[key] = day;
        state.LastDispatchUtc[key] = DateTime.UtcNow;
        await SaveAsync(state, cancellationToken);
        return true;
    }

    private async Task<SlaDispatchState> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path))
        {
            return new SlaDispatchState();
        }

        await using var stream = File.OpenRead(_path);
        return await JsonSerializer.DeserializeAsync<SlaDispatchState>(stream, JsonOptions, cancellationToken)
            ?? new SlaDispatchState();
    }

    private async Task SaveAsync(SlaDispatchState state, CancellationToken cancellationToken)
    {
        await using var stream = File.Create(_path);
        await JsonSerializer.SerializeAsync(stream, state, JsonOptions, cancellationToken);
    }

    private sealed class SlaDispatchState
    {
        public Dictionary<string, string> LastDispatchDayUtc { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, DateTime> LastDispatchUtc { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }
}