namespace TARA.Health.Resilience;

public sealed class TaraSafeRetryOptions
{
    public const string SectionName = "Tara:SafeRetry";

    public bool Enabled { get; set; } = true;

    /// <summary>Total attempts including the first (2 = one retry).</summary>
    public int MaxAttempts { get; set; } = 2;
}