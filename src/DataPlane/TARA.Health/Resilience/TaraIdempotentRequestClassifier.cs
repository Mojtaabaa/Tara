namespace TARA.Health.Resilience;

/// <summary>
/// ADR-08 / P2-06 — only explicitly idempotent requests may be auto-retried upstream.
/// </summary>
public static class TaraIdempotentRequestClassifier
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string TaraIdempotentHeader = "X-Tara-Idempotent";

    public static bool IsSafeToRetry(string method, IHeaderDictionary headers)
    {
        var normalized = method.ToUpperInvariant();
        if (normalized is "GET" or "HEAD" or "OPTIONS")
        {
            return true;
        }

        if (HasIdempotencyKey(headers))
        {
            return true;
        }

        if (headers.TryGetValue(TaraIdempotentHeader, out var marker) &&
            string.Equals(marker.ToString(), "true", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    public static bool HasIdempotencyKey(IHeaderDictionary headers) =>
        headers.TryGetValue(IdempotencyKeyHeader, out var key) && !string.IsNullOrWhiteSpace(key);
}