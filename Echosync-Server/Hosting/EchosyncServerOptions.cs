using Echosync.Server.Sync;

namespace Echosync.Server.Hosting;

public sealed class EchosyncServerOptions
{
    public const string SectionName = "Echosync";

    public int Port { get; set; } = 2053;

    // Empty = all interfaces.
    public string ListenAddress { get; set; } = string.Empty;

    // Comma separated IP addresses or CIDR networks, e.g. "10.0.0.5, 172.16.0.0/12".
    public string TrustedProxies { get; set; } = string.Empty;

    public int ForwardLimit { get; set; } = 1;

    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromSeconds(45);

    public int SendQueueCapacity { get; set; } = 256;

    public TimeSpan CloseTimeout { get; set; } = TimeSpan.FromSeconds(10);

    public TimeSpan TickInterval { get; set; } = TimeSpan.FromSeconds(1);

    public TimeSpan EmptyChannelRemovalDelay { get; set; } = SyncEngineOptions.DefaultEmptyChannelRemovalDelay;

    public int FailedJoinLimit { get; set; } = 5;

    public TimeSpan FailedJoinWindow { get; set; } = TimeSpan.FromMinutes(1);

    // Relative to the content root; empty disables the file log.
    public string LogDirectory { get; set; } = "Logs";
}
