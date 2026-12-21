using Microsoft.Extensions.Options;

namespace TARA.Health.Resilience;

public sealed class TaraSafeUpstreamRetryMiddleware(
    RequestDelegate next,
    IOptions<TaraSafeRetryOptions> options)
{
    private static readonly HashSet<int> RetryableStatusCodes = [502, 503, 504];

    public async Task InvokeAsync(HttpContext context)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            await next(context);
            return;
        }

        var allowed = context.Items[TaraNonIdempotentRetryGuardMiddleware.RetryAllowedItemKey] as bool? ?? false;
        if (!allowed)
        {
            await next(context);
            return;
        }

        var maxAttempts = Math.Max(1, settings.MaxAttempts);
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            context.Items["Tara.RetryAttempt"] = attempt;
            await next(context);

            if (attempt >= maxAttempts || !ShouldRetry(context))
            {
                break;
            }

            if (context.Response.HasStarted)
            {
                break;
            }

            context.Response.Clear();
        }
    }

    private static bool ShouldRetry(HttpContext context) =>
        IsRetryableStatusCode(context.Response.StatusCode);

    public static bool IsRetryableStatusCode(int statusCode) =>
        RetryableStatusCodes.Contains(statusCode);
}