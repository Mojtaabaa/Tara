using System.Diagnostics;
using TARA.Health.OutlierDetection;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Forwarder;
using Yarp.ReverseProxy.Health;
using Yarp.ReverseProxy.Model;

namespace TARA.Health.CircuitBreaker;

public sealed class TaraCircuitBreakerOutcomeMiddleware(
    RequestDelegate next,
    TaraDestinationCircuitRegistry registry,
    TaraDestinationOutlierRegistry outlierRegistry,
    IProxyStateLookup stateLookup,
    IClusterDestinationsUpdater destinationsUpdater)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();
        await next(context);
        stopwatch.Stop();

        var proxyFeature = context.Features.Get<IReverseProxyFeature>();
        var destination = proxyFeature?.ProxiedDestination ?? ResolveSingleDestination(proxyFeature);
        if (destination is null)
        {
            return;
        }

        var destinationId = destination.DestinationId;
        var error = context.Features.Get<IForwarderErrorFeature>()?.Error ?? ForwarderError.None;
        var statusCode = context.Response.StatusCode;

        var success = error == ForwarderError.None && statusCode > 0 && statusCode < 500;
        var wasOutlierEjected = outlierRegistry.IsEjected(destinationId);
        if (outlierRegistry.RecordOutcome(destinationId, success, stopwatch.ElapsedMilliseconds)
            || (wasOutlierEjected && !outlierRegistry.IsEjected(destinationId)))
        {
            RefreshDestinations(destinationId);
        }

        if (error != ForwarderError.None || statusCode >= 500)
        {
            var wasOpen = registry.IsOpen(destinationId);
            registry.RecordFailure(destinationId);
            if (!wasOpen && registry.IsOpen(destinationId))
            {
                RefreshDestinations(destinationId);
            }

            return;
        }

        if (statusCode > 0 && statusCode < 500)
        {
            var wasOpen = registry.IsOpen(destinationId);
            registry.RecordSuccess(destinationId);
            if (wasOpen && !registry.IsOpen(destinationId))
            {
                RefreshDestinations(destinationId);
            }
        }
    }

    private void RefreshDestinations(string destinationId)
    {
        foreach (var cluster in stateLookup.GetClusters())
        {
            if (!cluster.Destinations.ContainsKey(destinationId))
            {
                continue;
            }

            destinationsUpdater.UpdateAvailableDestinations(cluster);
        }
    }

    private static DestinationState? ResolveSingleDestination(IReverseProxyFeature? feature)
    {
        if (feature is null)
        {
            return null;
        }

        if (feature.AllDestinations.Count == 1)
        {
            return feature.AllDestinations[0];
        }

        if (feature.AvailableDestinations.Count == 1)
        {
            return feature.AvailableDestinations[0];
        }

        return null;
    }
}