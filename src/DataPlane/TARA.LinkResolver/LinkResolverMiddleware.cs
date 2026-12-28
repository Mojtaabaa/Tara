using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TARA.Common.Links;
using TARA.Contracts.Links;

namespace TARA.LinkResolver;

public sealed class LinkResolverMiddleware(
    RequestDelegate next,
    IOptions<LinkResolverOptions> options,
    LinkResolverPolicyProvider policies,
    ILinkRateLimiter rateLimiter,
    ILinkDistributedRateLimiter distributedRateLimiter,
    ILinkRoutingSelectionState routingState,
    ILinkEventSink eventSink,
    ILinkProtectionClient protectionClient,
    ILinkGeoIpResolver geoIpResolver,
    LinkMetrics metrics,
    ILogger<LinkResolverMiddleware> logger)
{
    private readonly byte[] _visitorSalt = ResolveSalt(options.Value.VisitorSalt);
    private readonly byte[] _grantKey = ResolveGrantKey(options.Value);
    private static readonly string[] AllowedMethods = [HttpMethods.Get, HttpMethods.Head, HttpMethods.Post];
    private const string GrantCookieName = "tara_link_grant";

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
        var method = context.Request.Method;
        var isGet = HttpMethods.IsGet(method);
        var isHead = HttpMethods.IsHead(method);
        var isPost = HttpMethods.IsPost(method);
        if (!AllowedMethods.Contains(method, StringComparer.OrdinalIgnoreCase))
        {
            context.Response.Headers.Allow = "GET, HEAD, POST";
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

        var clientIp = context.Connection.RemoteIpAddress;
        var userAgent = context.Request.Headers.UserAgent.ToString();
        var agent = LinkUserAgentClassifier.Classify(userAgent);

        if (settings.RateLimit.Enabled && domain.RateLimitPerMinute > 0)
        {
            var clientKey = ClientKey(clientIp);
            var decision = rateLimiter.TryAcquire($"{domain.Host}|{clientKey}", domain.RateLimitPerMinute);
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

        if (isPost && (!IsFormContent(context) || (!link.HasPassword && link.UsageLimit <= 0)))
        {
            context.Response.Headers.Allow = "GET, HEAD";
            await CompleteErrorAsync(context, sw, StatusCodes.Status405MethodNotAllowed, "method_not_allowed",
                state, domain, link, "MethodNotAllowed", "rate");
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

        if (!EvaluateAccessPolicy(link.AccessPolicy, clientIp, agent, geoIpResolver, out var policyStatus, out var policyCode))
        {
            metrics.SecurityBlockedTotal.Add(1);
            await CompleteErrorAsync(context, sw, policyStatus, policyCode, state, domain, link,
                policyCode == "geo_unavailable" ? "Error" : "Blocked",
                policyCode == "geo_unavailable" ? "error" : "security");
            return;
        }

        if (link.RateLimitPerMinute > 0)
        {
            var limitDecision = await CheckLinkRateLimitAsync(context, state, domain, link, clientIp, settings);
            if (!limitDecision.Allowed)
            {
                if (limitDecision.RetryAfterSeconds > 0)
                    context.Response.Headers.RetryAfter = limitDecision.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
                metrics.RateLimitedTotal.Add(1);
                if (limitDecision.Unavailable)
                {
                    metrics.RateLimitBackendFailuresTotal.Add(1);
                    await CompleteErrorAsync(context, sw, StatusCodes.Status503ServiceUnavailable, "rate_limit_unavailable",
                        state, domain, link, "Error", "error");
                }
                else
                {
                    await CompleteErrorAsync(context, sw, StatusCodes.Status429TooManyRequests, "rate_limited",
                        state, domain, link, "RateLimited", "rate");
                }
                return;
            }
        }

        if (link.HasPassword)
        {
            if (HasPasswordInQuery(context))
            {
                metrics.SecurityBlockedTotal.Add(1);
                await CompleteErrorAsync(context, sw, StatusCodes.Status400BadRequest, "password_in_query",
                    state, domain, link, "Blocked", "security");
                return;
            }

            if (!HasValidPasswordGrant(context, state, link, settings))
            {
                if (isPost)
                {
                    await HandlePasswordPostAsync(context, sw, state, domain, link, settings, clientIp, agent);
                    return;
                }

                metrics.PasswordChallengesTotal.Add(1);
                await WritePasswordFormAsync(context, StatusCodes.Status200OK, link, settings, errorCode: null, isHead);
                return;
            }
        }

        if (link.UsageLimit > 0)
        {
            if (link.UsedCount >= link.UsageLimit)
            {
                metrics.UsageRejectedTotal.Add(1);
                await CompleteErrorAsync(context, sw, StatusCodes.Status410Gone, "limit_reached",
                    state, domain, link, "LimitReached", "usage");
                return;
            }

            if (isPost)
            {
                await HandleUsageConfirmPostAsync(context, sw, state, domain, link, settings, clientIp, agent);
                return;
            }

            await WriteUsageConfirmFormAsync(context, StatusCodes.Status200OK, link, settings, isHead);
            return;
        }

        if (isPost)
        {
            context.Response.Headers.Allow = "GET, HEAD";
            await CompleteErrorAsync(context, sw, StatusCodes.Status405MethodNotAllowed, "method_not_allowed",
                state, domain, link, "MethodNotAllowed", "rate");
            return;
        }

        var targetUrl = link.DestinationUrl;
        LinkRoutingEventInfo? routingInfo = null;
        if (settings.Routing.Enabled)
        {
            if (!TrySelectRoutingDestination(context, state, domain, link, settings, clientIp, agent,
                    out targetUrl, out routingInfo, out var routeStatus, out var routeCode))
            {
                await CompleteErrorAsync(context, sw, routeStatus, routeCode, state, domain, link,
                    "NoDestination", "routing", routingInfo);
                return;
            }
        }

        if (!TryBuildDestination(context, state, domain, link, out var destination, out var failureStatus, out var failureCode,
                targetUrl))
        {
            await CompleteErrorAsync(context, sw, failureStatus, failureCode, state, domain, link,
                failureCode == "invalid_redirect_loop" ? "Blocked" : "Error",
                failureCode == "invalid_redirect_loop" ? "security" : "error", routingInfo);
            return;
        }

        var resolutionMs = (int)Math.Max(0, sw.Elapsed.TotalMilliseconds);
        metrics.RedirectsTotal.Add(1, new KeyValuePair<string, object?>("redirect_type", link.RedirectType));
        metrics.ResolutionDuration.Record(sw.Elapsed.TotalMilliseconds);

        context.Response.StatusCode = link.RedirectType is 301 or 302 or 303 or 307 or 308 ? link.RedirectType : StatusCodes.Status302Found;
        context.Response.Headers.Location = destination!.AbsoluteUri;
        ApplySecurityHeaders(context.Response);
        context.Response.Headers.CacheControl = "no-store";

        EnqueueEvent(context, state, domain, link, "Redirected", context.Response.StatusCode, resolutionMs, settings,
            clientIp, agent, routingInfo);
        if (isHead)
            return;
        await context.Response.CompleteAsync();
    }

    private async Task<LinkRateLimitedOutcome> CheckLinkRateLimitAsync(
        HttpContext context,
        LinkResolverState state,
        LinkResolverDomain domain,
        LinkResolverLink link,
        IPAddress? clientIp,
        LinkResolverOptions settings)
    {
        var clientKey = ClientKey(clientIp);
        if (link.RateLimitDistributed && distributedRateLimiter.IsEnabled)
        {
            var key = $"{state.EnvironmentId:N}:{link.Id:N}:{clientKey}";
            var allowFailOpen = settings.RateLimit.AllowFailOpen && link.RateLimitFailOpen;
            var decision = await distributedRateLimiter.TryAcquireAsync(
                key, link.RateLimitPerMinute, allowFailOpen, context.RequestAborted);
            return new LinkRateLimitedOutcome(decision.Allowed, decision.RetryAfterSeconds, decision.Unavailable);
        }

        var local = rateLimiter.TryAcquire($"link|{state.EnvironmentId:N}|{link.Id:N}|{clientKey}", link.RateLimitPerMinute);
        return new LinkRateLimitedOutcome(local.Allowed, local.RetryAfterSeconds, false);
    }

    private async Task HandlePasswordPostAsync(
        HttpContext context,
        Stopwatch sw,
        LinkResolverState state,
        LinkResolverDomain domain,
        LinkResolverLink link,
        LinkResolverOptions settings,
        IPAddress? clientIp,
        LinkUserAgentInfo agent)
    {
        if (!IsFormContent(context) || !(await TryReadFormSafeAsync(context)))
        {
            await CompleteErrorAsync(context, sw, StatusCodes.Status400BadRequest, "invalid_request",
                state, domain, link, "Blocked", "security");
            return;
        }

        var form = context.Request.Form;
        var csrf = form["__csrf"].ToString();
        if (!TryValidateToken(csrf, "pwcsrf", state, link, out _) ||
            !string.Equals(form["action"].ToString(), "password", StringComparison.Ordinal))
        {
            metrics.SecurityBlockedTotal.Add(1);
            await CompleteErrorAsync(context, sw, StatusCodes.Status400BadRequest, "invalid_request",
                state, domain, link, "Blocked", "security");
            return;
        }

        var attemptsKey = $"pw|{state.EnvironmentId:N}|{link.Id:N}|{ClientKey(clientIp)}";
        var limitDecision = rateLimiter.TryAcquire(attemptsKey, settings.Security.PasswordVerifyPerMinute);
        if (!limitDecision.Allowed)
        {
            context.Response.Headers.RetryAfter = limitDecision.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
            metrics.RateLimitedTotal.Add(1);
            await WritePasswordFormAsync(context, StatusCodes.Status429TooManyRequests, link, settings, "rate_limited", false,
                limitDecision.RetryAfterSeconds);
            return;
        }

        var password = form["password"].ToString();
        if (string.IsNullOrEmpty(password) || password.Length > Math.Clamp(settings.Security.MaxPasswordLength, 16, 1024))
        {
            metrics.PasswordVerifyFailuresTotal.Add(1);
            await WritePasswordFormAsync(context, StatusCodes.Status401Unauthorized, link, settings, "invalid_password", false);
            return;
        }

        var verification = await protectionClient.VerifyPasswordAsync(
            state.EnvironmentId, link.Id, password, ClientKey(clientIp), context.RequestAborted);
        if (verification is null)
        {
            await CompleteErrorAsync(context, sw, StatusCodes.Status503ServiceUnavailable, "service_unavailable",
                state, domain, link, "Error", "error");
            return;
        }

        if (!verification.Valid)
        {
            if (string.Equals(verification.Code, "rate_limited", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.Headers.RetryAfter = (verification.RetryAfterSeconds ?? 60).ToString(CultureInfo.InvariantCulture);
                metrics.RateLimitedTotal.Add(1);
                await WritePasswordFormAsync(context, StatusCodes.Status429TooManyRequests, link, settings, "rate_limited", false,
                    verification.RetryAfterSeconds ?? 60);
                return;
            }

            metrics.PasswordVerifyFailuresTotal.Add(1);
            await WritePasswordFormAsync(context, StatusCodes.Status401Unauthorized, link, settings, "invalid_password", false);
            return;
        }

        var expires = DateTimeOffset.UtcNow.AddMinutes(Math.Clamp(settings.Security.PasswordGrantMinutes, 1, 1440));
        var grant = CreateToken("grant", state, link, expires,
            link.PasswordUpdatedTicks.ToString(CultureInfo.InvariantCulture));
        context.Response.Cookies.Append(GrantCookieName, grant, new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps || string.Equals(context.Request.Scheme, "https", StringComparison.OrdinalIgnoreCase),
            SameSite = SameSiteMode.Lax,
            Path = $"/{link.Slug}",
            MaxAge = expires - DateTimeOffset.UtcNow,
            IsEssential = true,
        });
        context.Response.StatusCode = StatusCodes.Status303SeeOther;
        context.Response.Headers.Location = BuildSamePathLocation(context, link);
        ApplySecurityHeaders(context.Response);
        context.Response.Headers.CacheControl = "no-store";
        EnqueueEvent(context, state, domain, link, "PasswordVerified", StatusCodes.Status303SeeOther,
            (int)Math.Max(0, sw.Elapsed.TotalMilliseconds), settings, clientIp, agent);
        await context.Response.CompleteAsync();
    }

    private async Task HandleUsageConfirmPostAsync(
        HttpContext context,
        Stopwatch sw,
        LinkResolverState state,
        LinkResolverDomain domain,
        LinkResolverLink link,
        LinkResolverOptions settings,
        IPAddress? clientIp,
        LinkUserAgentInfo agent)
    {
        if (IsPreviewRequest(context) || agent.IsBot)
        {
            metrics.SecurityBlockedTotal.Add(1);
            await CompleteErrorAsync(context, sw, StatusCodes.Status403Forbidden, "bot_blocked",
                state, domain, link, "Blocked", "security");
            return;
        }

        if (!IsFormContent(context) || !(await TryReadFormSafeAsync(context)))
        {
            await CompleteErrorAsync(context, sw, StatusCodes.Status400BadRequest, "invalid_request",
                state, domain, link, "Blocked", "security");
            return;
        }

        var form = context.Request.Form;
        var csrf = form["__csrf"].ToString();
        if (!TryValidateToken(csrf, "usecsrf", state, link, out _) ||
            !string.Equals(form["action"].ToString(), "confirm", StringComparison.Ordinal))
        {
            metrics.SecurityBlockedTotal.Add(1);
            await CompleteErrorAsync(context, sw, StatusCodes.Status400BadRequest, "invalid_request",
                state, domain, link, "Blocked", "security");
            return;
        }

        var targetUrl = link.DestinationUrl;
        LinkRoutingEventInfo? routingInfo = null;
        if (settings.Routing.Enabled)
        {
            if (!TrySelectRoutingDestination(context, state, domain, link, settings, clientIp, agent,
                    out targetUrl, out routingInfo, out var routeStatus, out var routeCode))
            {
                await CompleteErrorAsync(context, sw, routeStatus, routeCode, state, domain, link,
                    "NoDestination", "routing", routingInfo);
                return;
            }
        }
        if (!TryBuildDestination(context, state, domain, link, out var preflightDestination, out var preflightStatus,
                out var preflightCode, targetUrl))
        {
            await CompleteErrorAsync(context, sw, preflightStatus, preflightCode, state, domain, link,
                preflightCode == "invalid_redirect_loop" ? "Blocked" : "Error",
                preflightCode == "invalid_redirect_loop" ? "security" : "error", routingInfo);
            return;
        }

        // The signed confirmation token hash is the idempotency key for SQL consumption.
        var consumptionKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(csrf))).ToLowerInvariant();
        var consumption = await protectionClient.ConsumeUsageAsync(
            state.EnvironmentId, link.Id, consumptionKey, context.RequestAborted);
        if (consumption is null)
        {
            await CompleteErrorAsync(context, sw, StatusCodes.Status503ServiceUnavailable, "service_unavailable",
                state, domain, link, "Error", "error");
            return;
        }

        if (!consumption.Consumed)
        {
            metrics.UsageRejectedTotal.Add(1);
            var (status, code, outcome) = consumption.Code switch
            {
                "limit_reached" => (StatusCodes.Status410Gone, "limit_reached", "LimitReached"),
                "disabled" => (StatusCodes.Status410Gone, "disabled", "Disabled"),
                "expired" => (StatusCodes.Status410Gone, "expired", "Expired"),
                "not_found" => (StatusCodes.Status404NotFound, "not_found", "NotFound"),
                _ => (StatusCodes.Status503ServiceUnavailable, "service_unavailable", "Error"),
            };
            await CompleteErrorAsync(context, sw, status, code, state, domain, link, outcome, "usage", routingInfo);
            return;
        }

        var destination = preflightDestination;
        var resolutionMs = (int)Math.Max(0, sw.Elapsed.TotalMilliseconds);
        metrics.UsageConsumedTotal.Add(1);
        metrics.RedirectsTotal.Add(1, new KeyValuePair<string, object?>("redirect_type", StatusCodes.Status303SeeOther));
        metrics.ResolutionDuration.Record(sw.Elapsed.TotalMilliseconds);
        context.Response.StatusCode = StatusCodes.Status303SeeOther;
        context.Response.Headers.Location = destination!.AbsoluteUri;
        ApplySecurityHeaders(context.Response);
        context.Response.Headers.CacheControl = "no-store";
        EnqueueEvent(context, state, domain, link, "Redirected", StatusCodes.Status303SeeOther, resolutionMs, settings,
            clientIp, agent, routingInfo);
        await context.Response.CompleteAsync();
    }

    private bool TryBuildDestination(
        HttpContext context,
        LinkResolverState state,
        LinkResolverDomain domain,
        LinkResolverLink link,
        out Uri? destination,
        out int failureStatus,
        out string failureCode,
        string? targetUrlOverride = null)
    {
        destination = null;
        failureStatus = StatusCodes.Status503ServiceUnavailable;
        failureCode = "service_unavailable";
        try
        {
            if (!LinkUrlRules.TryValidateDestinationUrl(targetUrlOverride ?? link.DestinationUrl, out var parsed, out _, allowPrivateNetwork: true) ||
                parsed is null)
                return false;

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
                failureStatus = StatusCodes.Status400BadRequest;
                failureCode = "invalid_redirect_loop";
                destination = null;
                return false;
            }

            return true;
        }
        catch (Exception ex) when (ex is UriFormatException or ArgumentException)
        {
            logger.LogWarning("Link {LinkId} destination or query policy is invalid.", link.Id);
            return false;
        }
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
        string resultLabel,
        LinkRoutingEventInfo? routing = null)
    {
        var resolutionMs = (int)Math.Max(0, sw.Elapsed.TotalMilliseconds);
        metrics.ErrorsTotal.Add(1, new KeyValuePair<string, object?>("result", resultLabel));
        metrics.ResolutionDuration.Record(sw.Elapsed.TotalMilliseconds);
        var agent = LinkUserAgentClassifier.Classify(context.Request.Headers.UserAgent.ToString());
        EnqueueEvent(context, state, domain, link, outcome, null, resolutionMs, options.Value,
            context.Connection.RemoteIpAddress, agent, routing);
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
        LinkResolverOptions settings,
        IPAddress? clientIp,
        LinkUserAgentInfo agent,
        LinkRoutingEventInfo? routing = null)
    {
        if (!settings.Analytics.Enabled)
            return;

        try
        {
            var eventId = Guid.NewGuid();
            var country = settings.GeoIp.Enabled ? geoIpResolver.ResolveCountry(clientIp) : null;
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
                ComputeVisitorKey(clientIp, agent, context.Request.Headers.UserAgent.ToString()),
                ExtractReferrerHost(context.Request.Headers.Referer.ToString()),
                agent.IsBot,
                routing?.DestinationId,
                agent.DeviceType,
                agent.Browser,
                agent.OperatingSystem,
                country,
                ClipQuery(context, "utm_source"),
                ClipQuery(context, "utm_medium"),
                ClipQuery(context, "utm_campaign"),
                ClipQuery(context, "utm_term"),
                ClipQuery(context, "utm_content"),
                routing?.RuleId,
                routing?.ExperimentId,
                routing?.VariantId,
                routing?.DecisionReason,
                routing?.PolicyVersion,
                context.TraceIdentifier));
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Failed to enqueue link analytics event.");
        }
    }

    private static string? ClipQuery(HttpContext context, string key)
    {
        if (!context.Request.Query.TryGetValue(key, out var values)) return null;
        var value = values.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length > 128 ? trimmed[..128] : trimmed;
    }

    private string? ComputeVisitorKey(IPAddress? address, LinkUserAgentInfo agent, string userAgent)
    {
        if (address is null && string.IsNullOrEmpty(userAgent))
            return null;
        try
        {
            var day = DateTime.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            var input = $"{day}|{address}|{agent.DeviceType}|{agent.Browser}|{agent.OperatingSystem}";
            using var hmac = new HMACSHA256(_visitorSalt);
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(input));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
        catch
        {
            return null;
        }
    }

    private static bool EvaluateAccessPolicy(
        LinkResolverAccessPolicy? policy,
        IPAddress? ip,
        LinkUserAgentInfo agent,
        ILinkGeoIpResolver geoIp,
        out int status,
        out string code)
    {
        status = StatusCodes.Status403Forbidden;
        code = "access_denied";
        if (policy is null)
            return true;

        if (policy.DeniedCidrs is { Count: > 0 } && LinkCidrMatcher.MatchesAny(ip, policy.DeniedCidrs))
            return false;
        if (policy.AllowedCidrs is { Count: > 0 } && !LinkCidrMatcher.MatchesAny(ip, policy.AllowedCidrs))
            return false;

        var hasCountryRules = policy.AllowedCountries is { Count: > 0 } || policy.DeniedCountries is { Count: > 0 };
        if (hasCountryRules)
        {
            if (!geoIp.Enabled || !geoIp.Available)
            {
                status = StatusCodes.Status503ServiceUnavailable;
                code = "geo_unavailable";
                return false;
            }

            var country = geoIp.ResolveCountry(ip)?.ToUpperInvariant();
            if (policy.DeniedCountries is { Count: > 0 } &&
                country is not null && policy.DeniedCountries.Any(c => string.Equals(c, country, StringComparison.OrdinalIgnoreCase)))
                return false;
            if (policy.AllowedCountries is { Count: > 0 } &&
                (country is null || !policy.AllowedCountries.Any(c => string.Equals(c, country, StringComparison.OrdinalIgnoreCase))))
                return false;
        }

        if (!MatchesList(agent.DeviceType, policy.AllowedDevices, policy.DeniedDevices)) return false;
        if (!MatchesList(agent.Browser, policy.AllowedBrowsers, policy.DeniedBrowsers)) return false;
        if (!MatchesList(agent.OperatingSystem, policy.AllowedOperatingSystems, policy.DeniedOperatingSystems)) return false;
        if (policy.BlockBots && agent.IsBot) return false;
        return true;
    }

    private static bool MatchesList(string value, IReadOnlyList<string>? allowed, IReadOnlyList<string>? denied)
    {
        if (denied is { Count: > 0 } && denied.Any(d => string.Equals(d, value, StringComparison.OrdinalIgnoreCase)))
            return false;
        if (allowed is { Count: > 0 } && !allowed.Any(a => string.Equals(a, value, StringComparison.OrdinalIgnoreCase)))
            return false;
        return true;
    }

    private static bool HasPasswordInQuery(HttpContext context) =>
        context.Request.Query.Keys.Any(k =>
            string.Equals(k, "password", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(k, "pwd", StringComparison.OrdinalIgnoreCase));

    private static bool IsFormContent(HttpContext context) =>
        context.Request.ContentType?.StartsWith("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase) == true;

    private static async Task<bool> TryReadFormSafeAsync(HttpContext context)
    {
        try
        {
            if (!context.Request.HasFormContentType) return false;
            _ = await context.Request.ReadFormAsync(context.RequestAborted);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool IsPreviewRequest(HttpContext context)
    {
        var purpose = context.Request.Headers["Purpose"].ToString();
        var secPurpose = context.Request.Headers["Sec-Purpose"].ToString();
        var xPurpose = context.Request.Headers["X-Purpose"].ToString();
        var xMoz = context.Request.Headers["X-Moz"].ToString();
        return purpose.Contains("prefetch", StringComparison.OrdinalIgnoreCase) ||
               purpose.Contains("preview", StringComparison.OrdinalIgnoreCase) ||
               secPurpose.Contains("prefetch", StringComparison.OrdinalIgnoreCase) ||
               xPurpose.Contains("prefetch", StringComparison.OrdinalIgnoreCase) ||
               xPurpose.Contains("preview", StringComparison.OrdinalIgnoreCase) ||
               xMoz.Contains("prefetch", StringComparison.OrdinalIgnoreCase);
    }

    private bool HasValidPasswordGrant(HttpContext context, LinkResolverState state, LinkResolverLink link, LinkResolverOptions settings)
    {
        var cookie = context.Request.Cookies[GrantCookieName];
        if (string.IsNullOrWhiteSpace(cookie)) return false;
        if (!TryValidateToken(cookie, "grant", state, link, out var extra)) return false;
        return string.Equals(extra, link.PasswordUpdatedTicks.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    private string CreateToken(string purpose, LinkResolverState state, LinkResolverLink link, DateTimeOffset expires, string extra)
    {
        var payload = $"{purpose}|{state.EnvironmentId:N}|{link.Id:N}|{expires.ToUnixTimeSeconds()}|{extra}";
        var payloadBytes = Encoding.UTF8.GetBytes(payload);
        var signature = HMACSHA256.HashData(_grantKey, payloadBytes);
        return $"{Base64UrlEncode(payloadBytes)}.{Base64UrlEncode(signature)}";
    }

    private bool TryValidateToken(string? token, string purpose, LinkResolverState state, LinkResolverLink link, out string extra)
    {
        extra = string.Empty;
        if (string.IsNullOrWhiteSpace(token)) return false;
        var parts = token.Split('.');
        if (parts.Length != 2) return false;
        try
        {
            var payloadBytes = Base64UrlDecode(parts[0]);
            var signature = Base64UrlDecode(parts[1]);
            var expected = HMACSHA256.HashData(_grantKey, payloadBytes);
            if (!CryptographicOperations.FixedTimeEquals(signature, expected))
                return false;
            var fields = Encoding.UTF8.GetString(payloadBytes).Split('|');
            if (fields.Length != 5) return false;
            if (!string.Equals(fields[0], purpose, StringComparison.Ordinal)) return false;
            if (!string.Equals(fields[1], state.EnvironmentId.ToString("N"), StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.Equals(fields[2], link.Id.ToString("N"), StringComparison.OrdinalIgnoreCase)) return false;
            if (!long.TryParse(fields[3], out var unix) || DateTimeOffset.FromUnixTimeSeconds(unix) <= DateTimeOffset.UtcNow)
                return false;
            extra = fields[4];
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded = (padded.Length % 4) switch
        {
            2 => padded + "==",
            3 => padded + "=",
            _ => padded,
        };
        return Convert.FromBase64String(padded);
    }

    private static string BuildSamePathLocation(HttpContext context, LinkResolverLink link)
    {
        var query = context.Request.QueryString;
        if (query.HasValue && HasPasswordInQuery(context)) query = QueryString.Empty;
        return $"/{link.Slug}{query.ToUriComponent()}";
    }

    private async Task WritePasswordFormAsync(
        HttpContext context,
        int statusCode,
        LinkResolverLink link,
        LinkResolverOptions settings,
        string? errorCode,
        bool isHead,
        int? retryAfterSeconds = null)
    {
        var fa = PrefersPersian(context.Request.Headers.AcceptLanguage.ToString());
        var state = policies.Current;
        var csrf = CreateToken("pwcsrf", state, link,
            DateTimeOffset.UtcNow.AddMinutes(Math.Clamp(settings.Security.ConfirmationTokenMinutes, 1, 60)),
            Guid.NewGuid().ToString("N"));
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "text/html; charset=utf-8";
        ApplySecurityHeaders(context.Response, allowForm: true, formOrigin: DestinationFormOrigins(link));
        context.Response.Headers.CacheControl = "no-store";
        if (retryAfterSeconds.HasValue)
            context.Response.Headers.RetryAfter = retryAfterSeconds.Value.ToString(CultureInfo.InvariantCulture);
        if (isHead) return;

        var title = fa ? "این لینک محافظت‌شده است" : "This link is password protected";
        var subtitle = fa ? "برای ادامه رمز عبور را وارد کنید." : "Enter the password to continue.";
        var error = errorCode switch
        {
            "rate_limited" => fa ? "تلاش‌های بیش از حد؛ لطفاً کمی بعد دوباره تلاش کنید." : "Too many attempts. Please try again shortly.",
            "invalid_password" => fa ? "رمز عبور نادرست است." : "Incorrect password.",
            _ => null,
        };
        var dir = fa ? "rtl" : "ltr";
        var lang = fa ? "fa" : "en";
        var brand = fa ? "تارا" : "TARA";
        var label = fa ? "رمز عبور" : "Password";
        var submit = fa ? "ادامه" : "Continue";
        var action = WebUtility.HtmlEncode(context.Request.Path.Value ?? "/");
        var errorHtml = error is null ? string.Empty : $"<div class=\"error\" role=\"alert\">{WebUtility.HtmlEncode(error)}</div>";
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
            .card{max-width:440px;width:100%;background:#1e293b;border:1px solid #334155;border-radius:16px;padding:32px;text-align:center}
            .brand{font-weight:700;letter-spacing:.08em;color:#60a5fa;margin-bottom:16px}
            h1{font-size:1.3rem;margin:0 0 10px}
            p{margin:0 0 18px;color:#cbd5e1;line-height:1.8}
            label{display:block;text-align:start;font-size:.9rem;margin-bottom:6px}
            input[type=password]{width:100%;box-sizing:border-box;padding:10px 12px;border-radius:10px;border:1px solid #475569;background:#0f172a;color:#e2e8f0;font-size:1rem}
            button{margin-top:16px;width:100%;padding:11px 16px;border:0;border-radius:10px;background:#2563eb;color:#fff;font-size:1rem;font-weight:600;cursor:pointer}
            .error{margin-bottom:14px;padding:10px;border-radius:10px;background:#7f1d1d;color:#fecaca;font-size:.9rem}
          </style>
        </head>
        <body>
          <main>
            <section class="card">
              <div class="brand">{{brand}}</div>
              <h1>{{WebUtility.HtmlEncode(title)}}</h1>
              <p>{{WebUtility.HtmlEncode(subtitle)}}</p>
              {{errorHtml}}
              <form method="post" action="{{action}}" autocomplete="off">
                <input type="hidden" name="__csrf" value="{{csrf}}">
                <input type="hidden" name="action" value="password">
                <label for="tara-link-password">{{label}}</label>
                <input id="tara-link-password" type="password" name="password" required maxlength="{{Math.Clamp(settings.Security.MaxPasswordLength, 16, 1024)}}" autocomplete="current-password">
                <button type="submit">{{submit}}</button>
              </form>
            </section>
          </main>
        </body>
        </html>
        """;
        await context.Response.WriteAsync(html, context.RequestAborted);
    }

    private async Task WriteUsageConfirmFormAsync(
        HttpContext context,
        int statusCode,
        LinkResolverLink link,
        LinkResolverOptions settings,
        bool isHead)
    {
        var fa = PrefersPersian(context.Request.Headers.AcceptLanguage.ToString());
        var state = policies.Current;
        var csrf = CreateToken("usecsrf", state, link,
            DateTimeOffset.UtcNow.AddMinutes(Math.Clamp(settings.Security.ConfirmationTokenMinutes, 1, 60)),
            Guid.NewGuid().ToString("N"));
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "text/html; charset=utf-8";
        ApplySecurityHeaders(context.Response, allowForm: true, formOrigin: DestinationFormOrigins(link));
        context.Response.Headers.CacheControl = "no-store";
        if (isHead) return;

        var title = fa ? "تأیید دسترسی به لینک" : "Confirm link access";
        var subtitle = fa
            ? "این لینک محدود است. برای ادامه دکمه زیر را بزنید."
            : "This link has limited uses. Press the button to continue.";
        var dir = fa ? "rtl" : "ltr";
        var lang = fa ? "fa" : "en";
        var brand = fa ? "تارا" : "TARA";
        var submit = fa ? "ادامه به مقصد" : "Continue";
        var action = WebUtility.HtmlEncode(context.Request.Path.Value ?? "/");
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
            .card{max-width:440px;width:100%;background:#1e293b;border:1px solid #334155;border-radius:16px;padding:32px;text-align:center}
            .brand{font-weight:700;letter-spacing:.08em;color:#60a5fa;margin-bottom:16px}
            h1{font-size:1.3rem;margin:0 0 10px}
            p{margin:0 0 18px;color:#cbd5e1;line-height:1.8}
            button{width:100%;padding:11px 16px;border:0;border-radius:10px;background:#2563eb;color:#fff;font-size:1rem;font-weight:600;cursor:pointer}
          </style>
        </head>
        <body>
          <main>
            <section class="card">
              <div class="brand">{{brand}}</div>
              <h1>{{WebUtility.HtmlEncode(title)}}</h1>
              <p>{{WebUtility.HtmlEncode(subtitle)}}</p>
              <form method="post" action="{{action}}">
                <input type="hidden" name="__csrf" value="{{csrf}}">
                <input type="hidden" name="action" value="confirm">
                <button type="submit">{{submit}}</button>
              </form>
            </section>
          </main>
        </body>
        </html>
        """;
        await context.Response.WriteAsync(html, context.RequestAborted);
    }

    private static string ClientKey(IPAddress? address)
    {
        var text = address?.ToString() ?? "unknown";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant()[..32];
    }

    private static byte[] ResolveSalt(string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured))
            return SHA256.HashData(Encoding.UTF8.GetBytes(configured));
        return RandomNumberGenerator.GetBytes(32);
    }

    private static byte[] ResolveGrantKey(LinkResolverOptions options)
    {
        var configured = options.Security.GrantSigningKey;
        if (string.IsNullOrWhiteSpace(configured))
            configured = options.VisitorSalt;
        if (string.IsNullOrWhiteSpace(configured))
            return RandomNumberGenerator.GetBytes(32);
        return SHA256.HashData(Encoding.UTF8.GetBytes("tara-link-grant|" + configured));
    }

    private static string NormalizeHost(string host) => host.Trim().TrimEnd('.').ToLowerInvariant();

    private static string? ExtractReferrerHost(string? referer)
    {
        if (string.IsNullOrWhiteSpace(referer)) return null;
        if (!Uri.TryCreate(referer, UriKind.Absolute, out var uri)) return null;
        var host = uri.Host.TrimEnd('.').ToLowerInvariant();
        return host.Length > 256 ? host[..256] : host;
    }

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

    private static void ApplySecurityHeaders(HttpResponse response, bool allowForm = false, string? formOrigin = null)
    {
        response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
        response.Headers.TryAdd("X-Frame-Options", "DENY");
        response.Headers.TryAdd("Referrer-Policy", "no-referrer");
        var formAction = allowForm ? "'self'" : "'none'";
        if (allowForm && !string.IsNullOrWhiteSpace(formOrigin))
            formAction += " " + formOrigin;
        response.Headers.TryAdd("Content-Security-Policy",
            $"default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; form-action {formAction}; frame-ancestors 'none'");
    }

    private static string? DestinationFormOrigins(LinkResolverLink link)
    {
        var origins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var urls = new List<string> { link.DestinationUrl };
        if (link.Destinations is { Count: > 0 }) urls.AddRange(link.Destinations.Select(d => d.TargetUrl));
        foreach (var url in urls)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                uri.Scheme is "http" or "https" && string.IsNullOrEmpty(uri.UserInfo))
                origins.Add(uri.GetLeftPart(UriPartial.Authority));
        }
        return origins.Count == 0 ? null : string.Join(' ', origins);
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
            "rate_limit_unavailable" => (fa ? "سرویس محدودیت نرخ موقتاً در دسترس نیست" : "Rate limit service unavailable",
                fa ? "لطفاً کمی بعد دوباره تلاش کنید." : "Please try again later."),
            "method_not_allowed" => (fa ? "درخواست مجاز نیست" : "Method not allowed",
                fa ? "این نوع درخواست پشتیبانی نمی‌شود." : "This request method is not supported."),
            "no_destination" => (fa ? "مقصدی برای این لینک در دسترس نیست" : "No destination is currently available",
                fa ? "در حال حاضر مقصد سالمی برای این لینک وجود ندارد." : "No eligible healthy destination is available for this link."),
            "service_unavailable" => (fa ? "سرویس موقتاً در دسترس نیست" : "Service temporarily unavailable",
                fa ? "لطفاً کمی بعد دوباره تلاش کنید." : "Please try again later."),
            "invalid_redirect_loop" => (fa ? "مقصد لینک نامعتبر است" : "Invalid link destination",
                fa ? "مقصد این لینک پیکربندی معتبری ندارد." : "This link destination is not valid."),
            "limit_reached" => (fa ? "ظرفیت استفاده از این لینک تکمیل شده است" : "This link has reached its usage limit",
                fa ? "این لینک کوتاه دیگر قابل استفاده نیست." : "This short link can no longer be used."),
            "access_denied" => (fa ? "دسترسی مجاز نیست" : "Access denied",
                fa ? "دسترسی به این لینک برای شما مجاز نیست." : "You are not allowed to access this link."),
            "geo_unavailable" => (fa ? "سرویس موقعیت جغرافیایی در دسترس نیست" : "GeoIP service unavailable",
                fa ? "لطفاً کمی بعد دوباره تلاش کنید." : "Please try again later."),
            "bot_blocked" => (fa ? "دسترسی خودکار مجاز نیست" : "Automated access blocked",
                fa ? "این درخواست به عنوان دسترسی خودکار شناسایی شد." : "This request was identified as automated access."),
            "password_in_query" => (fa ? "درخواست نامعتبر است" : "Invalid request",
                fa ? "رمز عبور نباید در آدرس ارسال شود." : "Password must not be sent in the URL."),
            "invalid_request" => (fa ? "درخواست نامعتبر است" : "Invalid request",
                fa ? "درخواست ارسال‌شده معتبر نیست." : "The submitted request is invalid."),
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

    private sealed record LinkRateLimitedOutcome(bool Allowed, int RetryAfterSeconds, bool Unavailable);

    private bool TrySelectRoutingDestination(
        HttpContext context,
        LinkResolverState state,
        LinkResolverDomain domain,
        LinkResolverLink link,
        LinkResolverOptions settings,
        IPAddress? clientIp,
        LinkUserAgentInfo agent,
        out string targetUrl,
        out LinkRoutingEventInfo? routingInfo,
        out int failureStatus,
        out string failureCode)
    {
        targetUrl = link.DestinationUrl;
        routingInfo = null;
        failureStatus = StatusCodes.Status503ServiceUnavailable;
        failureCode = "service_unavailable";
        var document = state.Document;
        if (document is null)
        {
            var allLinks = state.LinksByDomain.Values.SelectMany(m => m.Values).ToList();
            document = new LinkResolverDocument(
                state.EnvironmentId,
                state.DomainsByHost.Values.ToList(),
                allLinks,
                new LinkResolverSettings(state.ReservedSlugs.ToList()));
        }

        var utcNow = DateTime.UtcNow;
        var country = settings.GeoIp.Enabled ? geoIpResolver.ResolveCountry(clientIp) : null;
        var language = context.Request.Headers.AcceptLanguage.ToString().Split(',')[0].Trim();
        if (language.Length == 0) language = null;
        var query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in context.Request.Query)
        {
            var value = pair.Value.FirstOrDefault();
            if (value is not null) query[pair.Key] = value;
        }
        var allowedHeaders = document.Settings.AllowedHeaders is { Count: > 0 }
            ? document.Settings.AllowedHeaders
            : LinkRoutingRuleSchema.DefaultAllowedHeaders;
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in allowedHeaders)
        {
            if (context.Request.Headers.TryGetValue(name, out var values) && values.Count > 0)
                headers[name] = values.ToString();
        }
        var referrerDomain = ExtractReferrerHost(context.Request.Headers.Referer.ToString());
        var trusted = clientIp is not null && settings.Routing.TrustedNetworks.Any(cidr =>
            LinkCidrMatcher.TryParse(cidr, out var block) && block is not null && block.Contains(clientIp));
        var userAgent = context.Request.Headers.UserAgent.ToString();
        var routingContext = new LinkRoutingContext
        {
            EnvironmentId = state.EnvironmentId,
            UtcNow = utcNow,
            Country = country,
            Region = null,
            Language = language,
            Device = agent.DeviceType,
            Browser = agent.Browser,
            OperatingSystem = agent.OperatingSystem,
            UserAgent = userAgent,
            IpAddress = clientIp?.ToString(),
            TrustedNetwork = trusted,
            ReferrerDomain = referrerDomain,
            VisitorKey = ComputeVisitorKey(clientIp, agent, userAgent),
            CorrelationId = context.TraceIdentifier,
            Query = query,
            Headers = headers,
        };
        var decision = LinkRoutingEngine.Evaluate(document, link, routingContext, routingState);
        routingInfo = new LinkRoutingEventInfo(
            decision.AppliedRuleId,
            decision.Selected?.Destination.Id,
            decision.ExperimentId,
            decision.VariantId,
            decision.DecisionReason,
            state.Version);
        var algorithm = LinkRoutingAlgorithms.Normalize(link.RoutingPolicy?.Algorithm ?? LinkRoutingAlgorithms.Priority);
        metrics.RoutingDecisionsTotal.Add(1,
            new KeyValuePair<string, object?>("reason", decision.DecisionReason),
            new KeyValuePair<string, object?>("algorithm", algorithm));
        if (decision.Selected is null)
        {
            metrics.NoDestinationTotal.Add(1,
                new KeyValuePair<string, object?>("fallback_reason", decision.FallbackReason ?? "unknown"));
            failureCode = "no_destination";
            return false;
        }
        targetUrl = decision.Selected.TargetUrl;
        return true;
    }

    private sealed record LinkRoutingEventInfo(
        Guid? RuleId,
        Guid? DestinationId,
        Guid? ExperimentId,
        Guid? VariantId,
        string? DecisionReason,
        int? PolicyVersion);
}
