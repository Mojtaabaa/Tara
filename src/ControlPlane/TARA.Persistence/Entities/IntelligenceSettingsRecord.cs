namespace TARA.Persistence.Entities;

public sealed class IntelligenceSettingsRecord
{
    public Guid EnvironmentId { get; set; }
    public bool AdaptiveEnabled { get; set; }
    public bool ShadowMode { get; set; } = true;
    public bool KillSwitchActive { get; set; }
    public bool ResourceRoutingEnabled { get; set; }
    public int MinWeight { get; set; } = 1;
    public int MaxWeight { get; set; } = 100;
    public int CooldownSeconds { get; set; } = 15;
    public int MetricStaleSeconds { get; set; } = 60;
    public double AnomalyZScoreThreshold { get; set; } = 3;
}