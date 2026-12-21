using Yarp.ReverseProxy.Forwarder;
using Yarp.ReverseProxy.Model;

namespace TARA.Health.CircuitBreaker;

public sealed class TaraCircuitBreakerOutcomeMiddleware(
    RequestDelegate next,
    TaraDestinationCircuitRegistry registry)
{
    public async Task InvokeAsync(HttpContext context)
    {
        await next(context);

        var destination = context.Features.Get<IReverseProxyFeature>()?.ProxiedDestination;
        if (destination is null)
        {
            return;
        }

        var destinationId = destination.DestinationId;
        var error = context.Features.Get<IForwarderErrorFeature>()?.Error ?? ForwarderError.None;
        var statusCode = context.Response.StatusCode;

        if (error != ForwarderError.None || statusCode >= 500)
        {
            registry.RecordFailure(destinationId);
            return;
        }

        if (statusCode > 0 && statusCode < 500)
        {
            registry.RecordSuccess(destinationId);
        }
    }
}