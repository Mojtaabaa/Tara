using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TARA.Management.API.Links;

public sealed class LinkApiRateLimiter
{
    private readonly ConcurrentDictionary<string, WindowState> _windows = new(StringComparer.Ordinal);

    public bool TryAcquire(string key, int limitPerMinute, out int retryAfterSeconds)
    {
        retryAfterSeconds = 60;
        if (limitPerMinute <= 0)
            return true;

        var now = DateTimeOffset.UtcNow;
        var window = now.ToUnixTimeSeconds() / 60;
        var state = _windows.GetOrAdd(key, _ => new WindowState());
        lock (state)
        {
            if (state.Window != window)
            {
                state.Window = window;
                state.Count = 0;
            }

            state.Count++;
            retryAfterSeconds = (int)Math.Max(1, 60 - (now.ToUnixTimeSeconds() % 60));
            if (_windows.Count > 10_000)
            {
                foreach (var pair in _windows)
                {
                    if (pair.Value.Window < window - 1)
                        _windows.TryRemove(pair.Key, out _);
                }
            }

            return state.Count <= limitPerMinute;
        }
    }

    private sealed class WindowState
    {
        public long Window;
        public int Count;
    }
}

public sealed class LinkApiRateLimitFilter(
    IConfiguration configuration,
    LinkApiRateLimiter limiter) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!configuration.GetValue("Tara:Link:ApiRateLimit:Enabled", true) ||
            !configuration.GetValue("Tara:Link:Enabled", false))
        {
            await next();
            return;
        }

        var limit = configuration.GetValue("Tara:Link:ApiRateLimit:RequestsPerMinute", 600);
        var user = context.HttpContext.User.FindFirstValue(ClaimTypes.Name)
                   ?? context.HttpContext.Connection.RemoteIpAddress?.ToString()
                   ?? "anonymous";
        if (!limiter.TryAcquire($"link-api|{user}", limit, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Rate limit exceeded.",
                Detail = "Too many TARA Link API requests; retry later.",
                Instance = context.HttpContext.Request.Path,
            };
            problem.Extensions["code"] = "rate_limited";
            problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
            context.Result = new ObjectResult(problem) { StatusCode = StatusCodes.Status429TooManyRequests };
            return;
        }

        await next();
    }
}
