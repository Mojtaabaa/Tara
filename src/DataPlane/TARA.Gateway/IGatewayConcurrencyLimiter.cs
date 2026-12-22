namespace TARA.Gateway;

public sealed class GatewayConcurrencyAcquireResult
{
    public bool Allowed { get; init; }
    public bool QueueShed { get; init; }
    public IDisposable? Release { get; init; }

    public static GatewayConcurrencyAcquireResult AllowedLease(IDisposable release) => new()
    {
        Allowed = true,
        Release = release,
    };

    public static GatewayConcurrencyAcquireResult Shed() => new() { Allowed = false, QueueShed = true };
}

public interface IGatewayConcurrencyLimiter
{
    Task<GatewayConcurrencyAcquireResult> TryAcquireAsync(
        string key,
        int maxConcurrent,
        int maxQueueDepth,
        CancellationToken cancellationToken);
}