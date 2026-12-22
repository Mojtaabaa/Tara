namespace TARA.Gateway;

public sealed class TaraGatewayRateLimitOptions
{
    public const string SectionName = "Tara:Gateway:RateLimit";
    public bool UseRedis { get; set; }
    public string? RedisConnectionString { get; set; }
    public bool FailClosedOnRedisError { get; set; } = true;
}