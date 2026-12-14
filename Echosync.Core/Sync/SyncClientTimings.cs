namespace Echosync.Core.Sync;

public static class SyncClientTimings
{
    public static readonly TimeSpan LeaveTimeout = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan RateLimitRetry = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan LocationMinInterval = TimeSpan.FromMilliseconds(500);
    public static readonly TimeSpan LocationMaxInterval = TimeSpan.FromSeconds(2);
}
