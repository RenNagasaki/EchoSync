using Microsoft.Extensions.Hosting;

namespace Echosync.Server.Hosting;

public sealed class ConsoleCommandService(IConsoleCommandReader reader) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // A blocked ReadLine cannot be cancelled, so it runs on its own background thread and is abandoned on stop.
        var reading = Task.Factory.StartNew(
            () => reader.Run(stoppingToken), stoppingToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var stopping = Task.Delay(Timeout.Infinite, stoppingToken);
        await Task.WhenAny(reading, stopping);
    }
}
