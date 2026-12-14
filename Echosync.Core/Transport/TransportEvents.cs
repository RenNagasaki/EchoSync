using Echosync.Data.Protocol;

namespace Echosync.Core.Transport;

public enum TransportStatus
{
    Stopped,
    Connecting,
    Connected,
    WaitingToReconnect,
    Failed,
}

public enum DisconnectReason
{
    Requested,
    Left,
    ProtocolMismatch,
    PolicyViolation,
    Replaced,
    ServerShutdown,
    Idle,
    SendQueueOverflow,
    HandshakeTimeout,
    UpgradeRejected,
    DeadConnection,
    InvalidUrl,
    Network,
}

public abstract record TransportEvent;

public sealed record TransportConnected(string ServerVersion) : TransportEvent;

public sealed record TransportMessage(ProtocolMessage Message) : TransportEvent;

public sealed record TransportDisconnected(DisconnectReason Reason, bool WillReconnect, TimeSpan? RetryIn) : TransportEvent;
