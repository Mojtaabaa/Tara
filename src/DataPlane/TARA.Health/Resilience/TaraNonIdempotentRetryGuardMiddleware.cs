namespace TARA.Health.Resilience;

/// <summary>
/// Marks outbound proxy attempts so downstream retry logic can refuse non-idempotent replays (P2-06).
/// </summary>
public sealed class TaraNonIdempotentRetryGuardMiddleware(RequestDelegate next)
{
    public const string RetryAllowedItemKey = "Tara.RetryAllowed";

    public async Task InvokeAsync(HttpContext context)
    {
        var allowed = TaraIdempotentRequestClassifier.IsSafeToRetry(
            context.Request.Method,
            context.Request.Headers);
        context.Items[RetryAllowedItemKey] = allowed;
        await next(context);
    }
}