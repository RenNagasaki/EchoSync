using Echosync.Server.Sync;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Echosync.Server.Hosting;

public sealed class SyncTickService(
    ISyncEngine engine,
    IJoinThrottle throttle,
    TimeProvider timeProvider,
    IOptions<EchosyncServerOptions> options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.TickInterval, timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                engine.Tick();
                throttle.Prune();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
