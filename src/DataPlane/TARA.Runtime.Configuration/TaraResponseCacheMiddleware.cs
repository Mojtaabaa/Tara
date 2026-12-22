using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace TARA.Runtime.Configuration;

/// <summary>P4-06 — short TTL cache for safe GET responses (no Authorization).</summary>
public sealed class TaraResponseCacheMiddleware(RequestDelegate next, IConfiguration configuration)
{
    private static readonly ConcurrentDictionary<string, CacheEntry> Entries = new(StringComparer.Ordinal);

    public async Task InvokeAsync(HttpContext context)
    {
        if (!configuration.GetValue("Tara:ResponseCache:Enabled", false) ||
            !HttpMethods.IsGet(context.Request.Method) ||
            context.Request.Headers.ContainsKey("Authorization"))
        {
            await next(context);
            return;
        }

        var ttlSeconds = Math.Clamp(configuration.GetValue("Tara:ResponseCache:TtlSeconds", 5), 1, 300);
        var key = $"{context.Request.Path}{context.Request.QueryString}";
        if (Entries.TryGetValue(key, out var hit) && hit.ExpiresUtc > DateTime.UtcNow)
        {
            context.Response.StatusCode = hit.StatusCode;
            context.Response.ContentType = hit.ContentType;
            await context.Response.WriteAsync(hit.Body);
            return;
        }

        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await next(context);
        }
        finally
        {
            context.Response.Body = originalBody;
        }

        if (context.Response.StatusCode is >= 200 and < 300 && buffer.Length < 1_048_576)
        {
            buffer.Position = 0;
            using var reader = new StreamReader(buffer, leaveOpen: true);
            var body = await reader.ReadToEndAsync();
            Entries[key] = new CacheEntry(
                context.Response.StatusCode,
                context.Response.ContentType ?? "application/json",
                body,
                DateTime.UtcNow.AddSeconds(ttlSeconds));
            buffer.Position = 0;
            await buffer.CopyToAsync(originalBody);
        }
        else
        {
            buffer.Position = 0;
            await buffer.CopyToAsync(originalBody);
        }
    }

    private sealed record CacheEntry(int StatusCode, string ContentType, string Body, DateTime ExpiresUtc);
}