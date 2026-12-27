namespace TARA.LinkResolver;

public sealed class LinkResolverOptions
{
    public const string SectionName = "Tara:Link";

    public bool ResolverEnabled { get; set; }
    public string ProxyAppFolderName { get; set; } = "TARA.Proxy.Host";
    public string? LinksFilePath { get; set; }
    public string? VisitorSalt { get; set; }
    public LinkAnalyticsOptions Analytics { get; set; } = new();
    public LinkRateLimitOptions RateLimit { get; set; } = new();
}

public sealed class LinkAnalyticsOptions
{
    public bool Enabled { get; set; } = true;
    public int QueueCapacity { get; set; } = 10_000;
    public int BatchSize { get; set; } = 200;
    public int FlushIntervalMs { get; set; } = 1000;
    public string? IngestionUrl { get; set; }
    public string? IngestApiKey { get; set; }
    public string NodeId { get; set; } = "proxy";
}

public sealed class LinkRateLimitOptions
{
    public bool Enabled { get; set; } = true;
    public int DefaultRequestsPerMinute { get; set; } = 600;
}
