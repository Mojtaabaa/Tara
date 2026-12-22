using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Application.Release;
using TARA.Contracts.Release;
using TARA.Persistence;
using TARA.Persistence.Release;

namespace TARA.Management.API.Release;

public sealed class CanaryReleaseWatchdogHostedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    ILogger<CanaryReleaseWatchdogHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var section = configuration.GetSection("Tara:Release:AutoRollback");
        if (!section.GetValue("Enabled", false))
        {
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Clamp(section.GetValue("IntervalSeconds", 30), 5, 300));
        var minRequests = section.GetValue("MinCanaryRequests", 20L);
        var maxErrorPercent = section.GetValue("MaxCanaryErrorPercent", 30.0);

        using var timer = new PeriodicTimer(interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await TickAsync(minRequests, maxErrorPercent, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Canary auto-rollback tick failed.");
            }
        }
    }

    private async Task TickAsync(long minRequests, double maxErrorPercent, CancellationToken cancellationToken)
    {
        var proxyBase = configuration["Tara:Analytics:ProxyBaseUri"];
        if (string.IsNullOrWhiteSpace(proxyBase))
        {
            return;
        }

        var client = httpClientFactory.CreateClient();
        var uri = new Uri(new Uri(proxyBase.TrimEnd('/') + "/"), "ops/analytics/canary");
        CanaryAnalyticsDto? canary;
        try
        {
            canary = await client.GetFromJsonAsync<CanaryAnalyticsDto>(uri, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            logger.LogDebug(ex, "Proxy canary analytics unavailable.");
            return;
        }

        if (canary is null || !CanaryAutoRollbackEvaluator.ShouldRollback(canary, minRequests, maxErrorPercent))
        {
            return;
        }

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        var releases = scope.ServiceProvider.GetRequiredService<ReleaseAdminService>();
        var audit = scope.ServiceProvider.GetRequiredService<IAuditWriter>();

        var active = await db.ReleasePolicies.AsNoTracking()
            .Where(p => p.CanaryWeightPercent > 0)
            .ToListAsync(cancellationToken);

        var publisher = scope.ServiceProvider.GetRequiredService<ReleaseChangePublisher>();
        foreach (var policy in active)
        {
            await releases.RollbackAsync(policy.EnvironmentId, policy.RouteId, cancellationToken);
            await publisher.RepublishIfEnabledAsync(policy.EnvironmentId, cancellationToken);
            await audit.AppendAsync(
                "system/canary-watchdog",
                "Release.AutoRollback",
                $"{policy.EnvironmentId}/{policy.RouteId}",
                $"Canary error {canary.ErrorPercent}% ({canary.ServerErrorCount}/{canary.RequestCount})",
                traceId: null,
                cancellationToken);
            logger.LogWarning(
                "Auto-rollback canary for route {RouteId} in environment {EnvironmentId} (canary errors {ErrorPercent}%).",
                policy.RouteId,
                policy.EnvironmentId,
                canary.ErrorPercent);
        }
    }
}