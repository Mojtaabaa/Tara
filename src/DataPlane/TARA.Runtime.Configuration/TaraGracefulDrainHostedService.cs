using Microsoft.Extensions.Hosting;

namespace TARA.Runtime.Configuration;

public sealed class TaraGracefulDrainHostedService(
    IHostApplicationLifetime lifetime,
    TaraGracefulDrainState drainState) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        lifetime.ApplicationStopping.Register(drainState.BeginDrain);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}