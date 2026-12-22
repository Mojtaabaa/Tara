using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TARA.Contracts.Nodes;

namespace TARA.Node.Agent;

public sealed class NodeAgentHostedService(
    IOptions<NodeAgentOptions> options,
    INodeDestinationProbeProvider probeProvider,
    ILogger<NodeAgentHostedService> logger,
    INodeRuntimePresenceProvider? presenceProvider = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("TARA node agent is disabled.");
            return;
        }

        if (settings.NodeId == Guid.Empty)
        {
            logger.LogWarning("TARA node agent is enabled but NodeId is not configured.");
            return;
        }

        if (!settings.UseMutualTls && string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            logger.LogWarning("TARA node agent requires ApiKey unless UseMutualTls is enabled.");
            return;
        }

        HttpClient http;
        try
        {
            http = NodeAgentHttpClientFactory.Create(settings);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to configure node agent HTTP client.");
            return;
        }
        try
        {
            var client = new NodeManagementClient(http, settings, probeProvider, presenceProvider);
            logger.LogInformation(
                "TARA node agent started for node {NodeId} targeting {ManagementApi}.",
                settings.NodeId,
                settings.ManagementApiBaseUri);

            var heartbeat = TimeSpan.FromSeconds(Math.Max(5, settings.HeartbeatIntervalSeconds));
            var poll = TimeSpan.FromSeconds(Math.Max(5, settings.SnapshotPollIntervalSeconds));
            var nextHeartbeat = DateTime.UtcNow;
            var nextPoll = DateTime.UtcNow;

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var now = DateTime.UtcNow;
                    if (now >= nextPoll)
                    {
                        await client.RunCycleAsync(stoppingToken);
                        nextPoll = now + poll;
                        nextHeartbeat = now + heartbeat;
                    }
                    else if (now >= nextHeartbeat)
                    {
                        await client.RunCycleAsync(stoppingToken);
                        nextHeartbeat = now + heartbeat;
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "TARA node agent cycle failed; retrying.");
                }

                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
        }
        finally
        {
            http.Dispose();
        }
    }
}