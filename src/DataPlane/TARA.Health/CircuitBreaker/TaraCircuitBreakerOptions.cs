namespace TARA.Health.CircuitBreaker;

public sealed class TaraCircuitBreakerOptions
{
    public const string SectionName = "Tara:CircuitBreaker";

    public bool Enabled { get; set; } = true;

    public int FailureThreshold { get; set; } = 3;

    public int CooldownSeconds { get; set; } = 30;
}