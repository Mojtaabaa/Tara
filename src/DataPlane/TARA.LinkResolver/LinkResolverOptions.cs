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
    public LinkSecurityOptions Security { get; set; } = new();
    public LinkGeoIpOptions GeoIp { get; set; } = new();
    public LinkRoutingOptions Routing { get; set; } = new();
}

public sealed class LinkRoutingOptions
{
    public bool Enabled { get; set; }
    public List<string> TrustedNetworks { get; set; } = [];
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
    public int MaxRetries { get; set; } = 2;
    public int RetryDelayMs { get; set; } = 150;
}

public sealed class LinkRateLimitOptions
{
    public bool Enabled { get; set; } = true;
    public int DefaultRequestsPerMinute { get; set; } = 600;
    public bool DistributedEnabled { get; set; }
    public string? RedisConnectionString { get; set; }
    public bool AllowFailOpen { get; set; }
    public int DistributedTimeoutMs { get; set; } = 1000;
}

public sealed class LinkSecurityOptions
{
    public string? ManagementApiBaseUri { get; set; }
    public string? NodeKey { get; set; }
    public string? GrantSigningKey { get; set; }
    public int PasswordVerifyPerMinute { get; set; } = 10;
    public int PasswordGrantMinutes { get; set; } = 30;
    public int ConfirmationTokenMinutes { get; set; } = 10;
    public int MaxPasswordLength { get; set; } = 256;
    public int RequestTimeoutMs { get; set; } = 2500;
}

public sealed class LinkGeoIpOptions
{
    public bool Enabled { get; set; }
    public string? DatabasePath { get; set; }
}
