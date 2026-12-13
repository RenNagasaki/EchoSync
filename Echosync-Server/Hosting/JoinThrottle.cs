using System.Net;
using Microsoft.Extensions.Options;

namespace Echosync.Server.Hosting;

public interface IJoinThrottle
{
    bool IsLimited(IPAddress client);

    void RecordFailure(IPAddress client);

    void Prune();
}

public sealed class JoinThrottle(TimeProvider timeProvider, IOptions<EchosyncServerOptions> options) : IJoinThrottle
{
    private readonly Dictionary<IPAddress, FailureWindow> windows = new();
    private readonly int limit = options.Value.FailedJoinLimit;
    private readonly TimeSpan windowLength = options.Value.FailedJoinWindow;

    public bool IsLimited(IPAddress client)
    {
        ArgumentNullException.ThrowIfNull(client);
        lock (windows)
        {
            return windows.TryGetValue(client, out var window)
                   && !IsExpired(window, timeProvider.GetUtcNow())
                   && window.Failures >= limit;
        }
    }

    public void RecordFailure(IPAddress client)
    {
        ArgumentNullException.ThrowIfNull(client);
        lock (windows)
        {
            var now = timeProvider.GetUtcNow();
            windows[client] = windows.TryGetValue(client, out var window) && !IsExpired(window, now)
                ? window with { Failures = window.Failures + 1 }
                : new FailureWindow(now, 1);
        }
    }

    public void Prune()
    {
        lock (windows)
        {
            var now = timeProvider.GetUtcNow();
            foreach (var (client, window) in windows)
            {
                if (IsExpired(window, now))
                    windows.Remove(client);
            }
        }
    }

    private bool IsExpired(FailureWindow window, DateTimeOffset now) => now - window.Start >= windowLength;

    private readonly record struct FailureWindow(DateTimeOffset Start, int Failures);
}
