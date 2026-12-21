namespace TARA.Runtime.Configuration;

public sealed class TaraRequestLimitsOptions
{
    public const string SectionName = "Tara:Limits";

    public long MaxRequestBodyBytes { get; set; } = 10 * 1024 * 1024;

    public int MaxRequestHeadersTotalBytes { get; set; } = 32 * 1024;

    public int RequestTimeoutSeconds { get; set; } = 120;

    public int OutboundConnectTimeoutSeconds { get; set; } = 10;
}