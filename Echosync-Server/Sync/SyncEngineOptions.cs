namespace Echosync.Server.Sync;

public sealed class SyncEngineOptions
{
    public static readonly TimeSpan DefaultEmptyChannelRemovalDelay = TimeSpan.FromSeconds(120);

    public TimeSpan EmptyChannelRemovalDelay { get; init; } = DefaultEmptyChannelRemovalDelay;
}
