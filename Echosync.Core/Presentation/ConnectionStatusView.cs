using Echosync.Core.Sync;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Presentation;

public sealed record ConnectionStatusModel(UiText Status, UiText? Error, UiText? CutsceneSkip);

public static class ConnectionStatusView
{
    public const string DisconnectedKey = "Disconnected";
    public const string ConnectingKey = "Connecting";
    public const string JoiningKey = "Joining channel";
    public const string ConnectedToKey = "Connected to {0}";
    public const string WaitingToReconnectKey = "Waiting to reconnect";
    public const string FailedKey = "Failed";

    public const string SkipFreeKey = "Cutscene skip in this channel: free (everyone skips alone)";
    public const string SkipSyncedKey = "Cutscene skip in this channel: synced (everyone skips together)";

    public const string InvalidChannelKey = "The channel name must be 1-32 characters of A-Z, a-z, 0-9, _ or -.";

    private static readonly IReadOnlyDictionary<SyncConnectionStatus, string> StatusKeys = new Dictionary<SyncConnectionStatus, string>
    {
        [SyncConnectionStatus.Disconnected] = DisconnectedKey,
        [SyncConnectionStatus.Connecting] = ConnectingKey,
        [SyncConnectionStatus.Joining] = JoiningKey,
        [SyncConnectionStatus.Joined] = ConnectedToKey,
        [SyncConnectionStatus.WaitingToReconnect] = WaitingToReconnectKey,
        [SyncConnectionStatus.Failed] = FailedKey,
    };

    public static IReadOnlyDictionary<ErrorCode, string> ErrorCodeKeys { get; } = new Dictionary<ErrorCode, string>
    {
        [ErrorCode.ProtocolMismatch] = "The server does not support this plugin version. Update the plugin or use another server.",
        [ErrorCode.AuthFailed] = "Wrong password, or the password is not 1-64 characters.",
        [ErrorCode.InvalidChannel] = InvalidChannelKey,
        [ErrorCode.RateLimited] = "Too many failed joins from your network. Retrying automatically.",
        [ErrorCode.NotReady] = "The server did not accept your ready state.",
        [ErrorCode.NotJoined] = "The server says you are not in a channel.",
        [ErrorCode.BadMessage] = "The server rejected a message from this plugin.",
    };

    public static IReadOnlyDictionary<DisconnectReason, string> DisconnectReasonKeys { get; } = new Dictionary<DisconnectReason, string>
    {
        [DisconnectReason.ProtocolMismatch] = "The server speaks a different protocol version. Update the plugin or the server.",
        [DisconnectReason.PolicyViolation] = "The server closed the connection because of an invalid message.",
        [DisconnectReason.Replaced] = "This member connected again from another client.",
        [DisconnectReason.ServerShutdown] = "The server is shutting down.",
        [DisconnectReason.Idle] = "The server closed the idle connection.",
        [DisconnectReason.SendQueueOverflow] = "The connection was too slow and the server closed it.",
        [DisconnectReason.HandshakeTimeout] = "The server did not answer in time.",
        [DisconnectReason.UpgradeRejected] = "The server refused the connection. Check the server address.",
        [DisconnectReason.DeadConnection] = "The server stopped responding.",
        [DisconnectReason.InvalidUrl] = "The server address is not valid.",
        [DisconnectReason.Network] = "The server cannot be reached. Check the address and your network.",
    };

    public static IReadOnlyList<string> AllKeys { get; } =
        StatusKeys.Values
            .Concat(ErrorCodeKeys.Values)
            .Concat(DisconnectReasonKeys.Values)
            .Append(SkipFreeKey)
            .Append(SkipSyncedKey)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    public static ConnectionStatusModel Build(SyncClientState state)
    {
        var status = state.Status == SyncConnectionStatus.Joined
            ? UiText.Key(ConnectedToKey, UiText.Plain(state.Channel ?? string.Empty))
            : UiText.Key(StatusKeys[state.Status]);
        return new ConnectionStatusModel(status, ErrorText(state.LastError), SkipText(state));
    }

    // Requested and Left are the player's own disconnects, so they are not errors.
    public static UiText? ErrorText(SyncError? error)
    {
        if (error?.Code is { } code)
            return UiText.Key(ErrorCodeKeys[code]);
        if (error?.Reason is { } reason && DisconnectReasonKeys.TryGetValue(reason, out var key))
            return UiText.Key(key);
        return null;
    }

    private static UiText? SkipText(SyncClientState state)
    {
        if (state.Status != SyncConnectionStatus.Joined || state.Settings is not { } settings)
            return null;
        return UiText.Key(settings.CutsceneSkip == CutsceneSkipMode.Synced ? SkipSyncedKey : SkipFreeKey);
    }
}
