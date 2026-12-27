using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TARA.Common.Links;
using TARA.Contracts.Links;

namespace TARA.LinkResolver;

public sealed partial class LinkResolverMiddleware(
    RequestDelegate next,
    IOptions<LinkResolverOptions> options,
    LinkResolverPolicyProvider policies,
    ILinkRateLimiter rateLimiter,
    ILinkEventSink eventSink,
    LinkMetrics metrics,
    ILogger<LinkResolverMiddleware> logger)
{
    private readonly byte[] _visitorSalt = ResolveSalt(options.Value.VisitorSalt);
    private static readonly string[] AllowedMethods = [HttpMethods.Get, HttpMethods.Head];

    public async Task InvokeAsync(HttpContext context)
    {
        var settings = options.Value;
        if (!settings.ResolverEnabled)
        {
            await next(context);
            return;
        }

        var path = context.Request.Path.Value ?? "/";
        if (LinkSlugRules.IsReservedPath(path))
        {
            await next(context);
            return;
        }

        if (!policies.HasValidSnapshot)
        {
            metrics.ErrorsTotal.Add(1, new KeyValuePair<string, object?>("result", "no_snapshot"));
            await WriteErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "service_unavailable", settings);
            return;
        }

        var state = policies.Current;
        var host = NormalizeHost(context.Request.Host.Host);
        if (!state.DomainsByHost.TryGetValue(host, out var domain))
        {
            // Not a link domain: leave existing TARA proxy pipeline untouched.
            await next(context);
            return;
        }

        var sw = Stopwatch.StartNew();
        metrics.RequestsTotal.Add(1);

        var methodAllowed = AllowedMethods.Contains(context.Request.Method, StringComparer.OrdinalIgnoreCase);
        if (!methodAllowed)
        {
            context.Response.Headers.Allow = "GET, HEAD";
            await CompleteErrorAsync(context, sw, StatusCodes.Status405MethodNotAllowed, "method_not_allowed",
                state, domain, null, "MethodNotAllowed", "rate");
            return;
        }

        var slugSegment = ExtractSlug(path, out var isSingleSegment);
        if (!isSingleSegment || string.IsNullOrWhiteSpace(slugSegment))
        {
            await CompleteErrorAsync(context, sw, StatusCodes.Status404NotFound, "not_found",
                state, domain, null, "NotFound", "security");
            return;
        }

        var slug = LinkSlugRules.Normalize(slugSegment);
        if (state.ReservedSlugs.Contains(slug) || LinkSlugRules.DefaultReservedSlugs.Contains(slug))
        {
            await CompleteErrorAsync(context, sw, StatusCodes.Status404NotFound, "not_found",
                state, domain, null, "NotFound", "security");
            return;
        }

        if (!domain.Enabled || !domain.Verified)
        {
            await CompleteErrorAsync(context, sw, StatusCodes.Status404NotFound, "not_found",
                state, domain, null, "NotFound", "security");
            return;
        }

        if (settings.RateLimit.Enabled && domain.RateLimitPerMinute > 0)
        {
            var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var decision = rateLimiter.TryAcquire($"{domain.Host}|{clientIp}", domain.RateLimitPerMinute);
            if (!decision.Allowed)
            {
                context.Response.Headers.RetryAfter = decision.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
                metrics.RateLimitedTotal.Add(1);
                await CompleteErrorAsync(context, sw, StatusCodes.Status429TooManyRequests, "rate_limited",
                    state, domain, null, "RateLimited", "rate");
                return;
            }
        }

        state.LinksByDomain.TryGetValue(domain.Id, out var domainLinks);
        if (domainLinks is null || !domainLinks.TryGetValue(slug, out var link))
        {
            await CompleteErrorAsync(context, sw, StatusCodes.Status404NotFound, "not_found",
                state, domain, null, "NotFound", "security");
            return;
        }

        var now = DateTime.UtcNow;
        if (link.ValidUntilUtc is not null && link.ValidUntilUtc <= now ||
            link.ValidFromUtc is not null && link.ValidFromUtc > now)
        {
            metrics.ExpiredRequestsTotal.Add(1);
            var status = domain.ExpiredStatusCode is 404 ? StatusCodes.Status404NotFound : StatusCodes.Status410Gone;
            await CompleteErrorAsync(context, sw, status, "expired", state, domain, link, "Expired", "expired");
            return;
        }

        if (!link.IsEnabled)
        {
            var status = domain.ExpiredStatusCode is 404 ? StatusCodes.Status404NotFound : StatusCodes.Status410Gone;
            await CompleteErrorAsync(context, sw, status, "disabled", state, domain, link, "Disabled", "security");
            return;
        }

        Uri destination;
        try
        {
            if (!LinkUrlRules.TryValidateDestinationUrl(link.DestinationUrl, out var parsed, out _, allowPrivateNetwork: true) ||
                parsed is null)
            {
                await CompleteErrorAsync(context, sw, StatusCodes.Status503ServiceUnavailable, "service_unavailable",
                    state, domain, link, "Error", "error");
                return;
            }

            var incoming = context.Request.Query
                .SelectMany(pair => pair.Value.Select(v => new KeyValuePair<string, string>(pair.Key, v ?? string.Empty)))
                .ToList();
            var spec = new LinkQueryPolicySpec
            {
                Mode = link.QueryPolicy.Mode,
                AllowedParams = link.QueryPolicy.AllowedParams.ToList(),
                FixedParams = new Dictionary<string, string>(link.QueryPolicy.FixedParams, StringComparer.Ordinal),
                Utm = link.QueryPolicy.Utm is null ? null : new LinkUtmSpec
                {
                    Source = link.QueryPolicy.Utm.Source,
                    Medium = link.QueryPolicy.Utm.Medium,
                    Campaign = link.QueryPolicy.Utm.Campaign,
                    Term = link.QueryPolicy.Utm.Term,
                    Content = link.QueryPolicy.Utm.Content,
                    Override = link.QueryPolicy.Utm.Override,
                },
            };
            destination = LinkQueryStringBuilder.Apply(parsed, spec, incoming);
            if (LinkUrlRules.IsRedirectToSelf(destination, domain.Host, link.Slug))
            {
                metrics.SecurityBlockedTotal.Add(1);
                await CompleteErrorAsync(context, sw, StatusCodes.Status400BadRequest, "invalid_redirect_loop",
                    state, domain, link, "Blocked", "security");
                return;
            }
        }
        catch (Exception ex) when (ex is UriFormatException or ArgumentException)
        {
            logger.LogWarning("Link {LinkId} destination or query policy is invalid.", link.Id);
            await CompleteErrorAsync(context, sw, StatusCodes.Status503ServiceUnavailable, "service_unavailable",
                state, domain, link, "Error", "error");
            return;
        }

        var resolutionMs = (int)Math.Max(0, sw.Elapsed.TotalMilliseconds);
        metrics.RedirectsTotal.Add(1, new KeyValuePair<string, object?>("redirect_type", link.RedirectType));
        metrics.ResolutionDuration.Record(sw.Elapsed.TotalMilliseconds);

        context.Response.StatusCode = link.RedirectType is 301 or 302 or 303 or 307 or 308 ? link.RedirectType : StatusCodes.Status302Found;
        context.Response.Headers.Location = destination.AbsoluteUri;
        ApplySecurityHeaders(context.Response);
        context.Response.Headers.CacheControl = "no-store";

        EnqueueEvent(context, state, domain, link, "Redirected", context.Response.StatusCode, resolutionMs, settings);
        if (HttpMethods.IsHead(context.Request.Method))
            return;
        // Redirect responses intentionally have no body.
        await context.Response.CompleteAsync();
    }

    private async Task CompleteErrorAsync(
        HttpContext context,
        Stopwatch sw,
        int statusCode,
        string code,
        LinkResolverState state,
        LinkResolverDomain domain,
        LinkResolverLink? link,
        string outcome,
        string resultLabel)
    {
        var resolutionMs = (int)Math.Max(0, sw.Elapsed.TotalMilliseconds);
        metrics.ErrorsTotal.Add(1, new KeyValuePair<string, object?>("result", resultLabel));
        metrics.ResolutionDuration.Record(sw.Elapsed.TotalMilliseconds);
        EnqueueEvent(context, state, domain, link, outcome, null, resolutionMs, options.Value);
        await WriteErrorAsync(context, statusCode, code, options.Value);
    }

    private void EnqueueEvent(
        HttpContext context,
        LinkResolverState state,
        LinkResolverDomain domain,
        LinkResolverLink? link,
        string outcome,
        int? redirectStatus,
        int resolutionMs,
        LinkResolverOptions settings)
    {
        if (!settings.Analytics.Enabled)
            return;

        try
        {
            var userAgent = context.Request.Headers.UserAgent.ToString();
            var eventId = Guid.NewGuid();
            eventSink.TryEnqueue(new LinkClickEventDto(
                eventId,
                state.EnvironmentId,
                domain.TenantId,
                link?.Id,
                domain.Id,
                DateTime.UtcNow,
                outcome,
                redirectStatus,
                resolutionMs,
                ComputeVisitorKey(context, userAgent),
                ExtractReferrerHost(context.Request.Headers.Referer.ToString()),
                IsBot(userAgent)));
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Failed to enqueue link analytics event.");
        }
    }

    private string? ComputeVisitorKey(HttpContext context, string userAgent)
    {
        if (string.IsNullOrEmpty(userAgent) && context.Connection.RemoteIpAddress is null)
            return null;
        try
        {
            var day = DateTime.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            var input = $"{day}|{context.Connection.RemoteIpAddress}|{userAgent}";
            using var hmac = new HMACSHA256(_visitorSalt);
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(input));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
        catch
        {
            return null;
        }
    }

    private static string? ExtractReferrerHost(string? referer)
    {
        if (string.IsNullOrWhiteSpace(referer)) return null;
        if (!Uri.TryCreate(referer, UriKind.Absolute, out var uri)) return null;
        var host = uri.Host.TrimEnd('.').ToLowerInvariant();
        return host.Length > 256 ? host[..256] : host;
    }

    private static bool IsBot(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent)) return false;
        return BotRegex().IsMatch(userAgent);
    }

    private static byte[] ResolveSalt(string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured))
            return SHA256.HashData(Encoding.UTF8.GetBytes(configured));
        return RandomNumberGenerator.GetBytes(32);
    }

    private static string NormalizeHost(string host) => host.Trim().TrimEnd('.').ToLowerInvariant();

    private static string ExtractSlug(string path, out bool isSingleSegment)
    {
        var trimmed = path.Trim('/');
        if (trimmed.Length == 0 || trimmed.Contains('/'))
        {
            isSingleSegment = false;
            return string.Empty;
        }

        isSingleSegment = true;
        return trimmed;
    }

    private static void ApplySecurityHeaders(HttpResponse response)
    {
        response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
        response.Headers.TryAdd("X-Frame-Options", "DENY");
        response.Headers.TryAdd("Referrer-Policy", "no-referrer");
        response.Headers.TryAdd("Content-Security-Policy",
            "default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'");
    }

    public static async Task WriteErrorAsync(HttpContext context, int statusCode, string code, LinkResolverOptions settings)
    {
        if (context.Response.HasStarted)
            return;

        var fa = PrefersPersian(context.Request.Headers.AcceptLanguage.ToString());
        context.Response.StatusCode = statusCode;
        if (context.Response.ContentType is null)
            context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.Headers.CacheControl = "no-store";
        ApplySecurityHeaders(context.Response);

        if (HttpMethods.IsHead(context.Request.Method))
            return;

        var (title, message) = code switch
        {
            "expired" => (fa ? "این لینک منقضی شده است" : "This link has expired",
                fa ? "مدت اعتبار این لینک کوتاه به پایان رسیده است." : "The validity period for this short link has ended."),
            "disabled" => (fa ? "این لینک غیرفعال است" : "This link is disabled",
                fa ? "این لینک کوتاه در حال حاضر غیرفعال شده است." : "This short link is currently disabled."),
            "rate_limited" => (fa ? "تعداد درخواست‌ها زیاد است" : "Too many requests",
                fa ? "لطفاً کمی بعد دوباره تلاش کنید." : "Please try again shortly."),
            "method_not_allowed" => (fa ? "درخواست مجاز نیست" : "Method not allowed",
                fa ? "فقط درخواست‌های GET و HEAD پشتیبانی می‌شوند." : "Only GET and HEAD requests are supported."),
            "service_unavailable" => (fa ? "سرویس موقتاً در دسترس نیست" : "Service temporarily unavailable",
                fa ? "لطفاً کمی بعد دوباره تلاش کنید." : "Please try again later."),
            "invalid_redirect_loop" => (fa ? "مقصد لینک نامعتبر است" : "Invalid link destination",
                fa ? "مقصد این لینک پیکربندی معتبری ندارد." : "This link destination is not valid."),
            _ => (fa ? "صفحه مورد نظر یافت نشد" : "Page not found",
                fa ? "لینک کوتاه مورد نظر وجود ندارد یا در دسترس نیست." : "The requested short link does not exist or is unavailable."),
        };

        var dir = fa ? "rtl" : "ltr";
        var lang = fa ? "fa" : "en";
        var brand = fa ? "تارا" : "TARA";
        var html = $$"""
        <!DOCTYPE html>
        <html lang="{{lang}}" dir="{{dir}}">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <title>{{WebUtility.HtmlEncode(title)}} | {{brand}}</title>
          <style>
            html,body{height:100%;margin:0;font-family:system-ui,-apple-system,"Segoe UI",Tahoma,sans-serif;background:#0f172a;color:#e2e8f0}
            main{min-height:100%;display:flex;align-items:center;justify-content:center;padding:24px;box-sizing:border-box}
            .card{max-width:520px;width:100%;background:#1e293b;border:1px solid #334155;border-radius:16px;padding:32px;text-align:center}
            .brand{font-weight:700;letter-spacing:.08em;color:#60a5fa;margin-bottom:16px}
            h1{font-size:1.35rem;margin:0 0 12px}
            p{margin:0;color:#cbd5e1;line-height:1.8}
            .code{margin-top:20px;font-size:.8rem;color:#94a3b8}
          </style>
        </head>
        <body>
          <main>
            <section class="card" role="alert">
              <div class="brand">{{brand}}</div>
              <h1>{{WebUtility.HtmlEncode(title)}}</h1>
              <p>{{WebUtility.HtmlEncode(message)}}</p>
              <div class="code">HTTP {{statusCode}}</div>
            </section>
          </main>
        </body>
        </html>
        """;

        await context.Response.WriteAsync(html, context.RequestAborted);
    }

    private static bool PrefersPersian(string? acceptLanguage)
    {
        if (string.IsNullOrWhiteSpace(acceptLanguage)) return false;
        var parts = acceptLanguage.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var part in parts)
        {
            if (part.StartsWith("fa", StringComparison.OrdinalIgnoreCase)) return true;
            if (part.StartsWith("en", StringComparison.OrdinalIgnoreCase)) return false;
        }

        return false;
    }

    [GeneratedRegex(@"(?i)\b(bot|crawler|spider|slurp|preview|facebookexternalhit|slackbot|twitterbot|whatsapp|telegrambot|discordbot|linkpreview|curl|wget|python-requests|headlesschrome|phantomjs)\b")]
    private static partial Regex BotRegex();
}
