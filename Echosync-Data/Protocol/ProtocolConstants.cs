namespace Echosync.Data.Protocol;

public static class ProtocolConstants
{
    public const int ProtocolVersion = 2;
    public const string WebSocketPath = "/ws";
    public const string LegacyWebSocketPath = "/main";
    public const string LegacyClientCloseReason = "Echosync protocol v2 required, update the plugin";
}

public static class ProtocolCloseCodes
{
    public const int Normal = 1000;
    public const int ServerShutdown = 1001;
    public const int PolicyViolation = 1008;
    public const int Idle = 4000;
    public const int Replaced = 4001;
    public const int SendQueueOverflow = 4002;
}
