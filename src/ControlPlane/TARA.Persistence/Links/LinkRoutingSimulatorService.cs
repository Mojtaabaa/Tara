using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TARA.Common.Links;
using TARA.Contracts.Links;

namespace TARA.Persistence.Links;

public sealed class LinkRoutingSimulatorService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkSnapshotCompiler compiler,
    IConfiguration configuration)
{
    public async Task<LinkRoutingSimulationResponse> SimulateAsync(
        LinkAccessContext access,
        LinkRoutingSimulationRequest request,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var link = await tenants.ScopeLinks(db.Links.AsNoTracking(), access)
            .FirstOrDefaultAsync(l => l.Id == request.LinkId && l.DeletedUtc == null, cancellationToken)
            ?? throw new LinkNotFoundException("Link was not found.");
        if (link.IsQuarantined)
            throw new LinkPolicyException(["Quarantined links are excluded from routing until released and republished."]);

        var document = await compiler.CompileDocumentAsync(access.EnvironmentId, cancellationToken);
        var snapshotLink = document.Links.FirstOrDefault(l => l.Id == request.LinkId)
            ?? throw new LinkPolicyException(["Link has no eligible destination in the compiled snapshot."]);

        var now = request.TimeUtc?.ToUniversalTime() ?? DateTime.UtcNow;
        var agent = LinkUserAgentClassifier.Classify(request.UserAgent);
        var device = string.IsNullOrWhiteSpace(request.Device) ? agent.DeviceType : request.Device.Trim();
        var browser = string.IsNullOrWhiteSpace(request.Browser) ? agent.Browser : request.Browser.Trim();
        var os = string.IsNullOrWhiteSpace(request.OperatingSystem) ? agent.OperatingSystem : request.OperatingSystem.Trim();
        var language = request.Language;
        if (string.IsNullOrWhiteSpace(language) &&
            request.Headers is not null &&
            request.Headers.TryGetValue("Accept-Language", out var acceptLanguage))
        {
            language = acceptLanguage.Split(',')[0].Trim();
        }
        language = string.IsNullOrWhiteSpace(language) ? null : language;
        var query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (request.QueryParameters is not null)
        {
            foreach (var pair in request.QueryParameters)
                query[pair.Key] = pair.Value;
        }
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (request.Headers is not null)
        {
            foreach (var pair in request.Headers)
                headers[pair.Key] = pair.Value;
        }
        string? referrerDomain = null;
        if (!string.IsNullOrWhiteSpace(request.Referrer))
        {
            if (Uri.TryCreate(request.Referrer.Trim(), UriKind.Absolute, out var refUri))
                referrerDomain = refUri.Host.TrimEnd('.').ToLowerInvariant();
            else
                referrerDomain = request.Referrer.Trim().TrimEnd('.').ToLowerInvariant();
        }

        IPAddress? ip = null;
        if (!string.IsNullOrWhiteSpace(request.IpAddress))
            IPAddress.TryParse(request.IpAddress.Trim(), out ip);
        var trusted = IsTrustedNetwork(ip);
        var visitorKey = ip is not null || !string.IsNullOrWhiteSpace(request.UserAgent)
            ? $"{ip}|{request.UserAgent}|{request.Language}"
            : "simulation-visitor";
        var context = new LinkRoutingContext
        {
            EnvironmentId = access.EnvironmentId,
            UtcNow = now,
            Country = request.Country,
            Region = request.Region,
            Language = language,
            Device = device,
            Browser = browser,
            OperatingSystem = os,
            UserAgent = request.UserAgent,
            IpAddress = ip?.ToString(),
            TrustedNetwork = trusted,
            ReferrerDomain = referrerDomain,
            VisitorKey = visitorKey,
            CorrelationId = "simulation",
            Query = query,
            Headers = headers,
            HealthOverrides = request.DestinationHealthOverrides,
        };

        var decision = LinkRoutingEngine.Evaluate(
            document,
            snapshotLink,
            context,
            new StatelessLinkRoutingSelectionState());

        var latestVersion = await db.ConfigurationVersions.AsNoTracking()
            .Where(v => v.EnvironmentId == access.EnvironmentId)
            .MaxAsync(v => (int?)v.VersionNumber, cancellationToken) ?? 0;
        var policyVersion = latestVersion > 0 ? $"v{latestVersion}+draft" : "draft";

        return new LinkRoutingSimulationResponse(
            request.LinkId,
            decision.Selected?.Destination.Id,
            decision.Selected?.Name,
            decision.Selected?.TargetUrl,
            decision.AppliedRuleId,
            decision.AppliedRuleName,
            decision.ExperimentId,
            decision.VariantId,
            decision.DecisionReason,
            decision.FallbackReason,
            decision.WeightDecision,
            decision.HealthDecision,
            policyVersion,
            decision.RuleEvaluations,
            decision.DestinationDecisions);
    }

    private bool IsTrustedNetwork(IPAddress? ip)
    {
        if (ip is null) return false;
        var configured = configuration.GetSection("Tara:Link:Routing:TrustedNetworks").Get<string[]>();
        if (configured is not { Length: > 0 }) return false;
        return configured.Any(cidr => LinkCidrMatcher.TryParse(cidr, out var block) &&
                                      block is not null && block.Contains(ip));
    }
}
