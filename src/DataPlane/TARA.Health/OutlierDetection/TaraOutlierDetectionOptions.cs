namespace TARA.Health.OutlierDetection;

public sealed class TaraOutlierDetectionOptions
{
    public const string SectionName = "Tara:OutlierDetection";

    public bool Enabled { get; set; } = true;

    /// <summary>Rolling window size per destination.</summary>
    public int WindowSize { get; set; } = 10;

    /// <summary>Minimum samples in the window before ejection can trigger.</summary>
    public int MinRequestCount { get; set; } = 5;

    /// <summary>Fraction of failures in the window that triggers ejection (0–1).</summary>
    public double ErrorRateThreshold { get; set; } = 0.5;

    /// <summary>Average latency in ms across the window; 0 disables latency ejection.</summary>
    public int MaxAverageLatencyMs { get; set; }

    public int EjectionSeconds { get; set; } = 30;
}