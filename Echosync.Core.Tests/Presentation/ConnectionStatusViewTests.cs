using Echosync.Core.Presentation;
using Echosync.Core.Sync;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Presentation;

public class ConnectionStatusViewTests
{
    private const string RawMessage = "raw server text 0xDEAD";

    private static SyncClientState StateWith(SyncConnectionStatus status, SyncError? error = null, ChannelSettings? settings = null) =>
        SyncClientState.Initial with { Status = status, LastError = error, Channel = "my-group_1", Settings = settings };

    [Theory]
    [InlineData(SyncConnectionStatus.Disconnected, "Disconnected")]
    [InlineData(SyncConnectionStatus.Connecting, "Connecting")]
    [InlineData(SyncConnectionStatus.Joining, "Joining channel")]
    [InlineData(SyncConnectionStatus.WaitingToReconnect, "Waiting to reconnect")]
    [InlineData(SyncConnectionStatus.Failed, "Failed")]
    public void Status_MapsToItsKey(SyncConnectionStatus status, string expectedKey)
    {
        var model = ConnectionStatusView.Build(StateWith(status));

        Assert.Equal(UiText.Key(expectedKey), model.Status);
        Assert.Null(model.Error);
        Assert.Null(model.CutsceneSkip);
    }

    [Fact]
    public void Joined_ShowsChannelNameAndSkipMode()
    {
        var model = ConnectionStatusView.Build(StateWith(SyncConnectionStatus.Joined, settings: new ChannelSettings(CutsceneSkipMode.Synced)));

        Assert.Equal(UiText.Key("Connected to {0}", UiText.Plain("my-group_1")), model.Status);
        Assert.Equal(UiText.Key("Cutscene skip in this channel: synced (everyone skips together)"), model.CutsceneSkip);
    }

    [Fact]
    public void Joined_FreeSkipMode()
    {
        var model = ConnectionStatusView.Build(StateWith(SyncConnectionStatus.Joined, settings: new ChannelSettings(CutsceneSkipMode.Free)));

        Assert.Equal(UiText.Key("Cutscene skip in this channel: free (everyone skips alone)"), model.CutsceneSkip);
    }

    [Fact]
    public void SkipMode_HiddenWhenNotJoined()
    {
        var model = ConnectionStatusView.Build(StateWith(SyncConnectionStatus.Joining, settings: new ChannelSettings(CutsceneSkipMode.Synced)));

        Assert.Null(model.CutsceneSkip);
    }

    [Theory]
    [InlineData(ErrorCode.ProtocolMismatch, "The server does not support this plugin version. Update the plugin or use another server.")]
    [InlineData(ErrorCode.AuthFailed, "Wrong password, or the password is not 1-64 characters.")]
    [InlineData(ErrorCode.InvalidChannel, "The channel name must be 1-32 characters of A-Z, a-z, 0-9, _ or -.")]
    [InlineData(ErrorCode.RateLimited, "Too many failed joins from your network. Retrying automatically.")]
    [InlineData(ErrorCode.NotReady, "The server did not accept your ready state.")]
    [InlineData(ErrorCode.NotJoined, "The server says you are not in a channel.")]
    [InlineData(ErrorCode.BadMessage, "The server rejected a message from this plugin.")]
    public void ErrorCode_MapsToItsKey_WithoutRawMessage(ErrorCode code, string expectedKey)
    {
        var model = ConnectionStatusView.Build(StateWith(SyncConnectionStatus.Failed, new SyncError(code, null, RawMessage)));

        Assert.Equal(UiText.Key(expectedKey), model.Error);
        Assert.DoesNotContain(AllTexts(model), text => text.Contains("DEAD", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(DisconnectReason.ProtocolMismatch, "The server speaks a different protocol version. Update the plugin or the server.")]
    [InlineData(DisconnectReason.PolicyViolation, "The server closed the connection because of an invalid message.")]
    [InlineData(DisconnectReason.Replaced, "This member connected again from another client.")]
    [InlineData(DisconnectReason.ServerShutdown, "The server is shutting down.")]
    [InlineData(DisconnectReason.Idle, "The server closed the idle connection.")]
    [InlineData(DisconnectReason.SendQueueOverflow, "The connection was too slow and the server closed it.")]
    [InlineData(DisconnectReason.HandshakeTimeout, "The server did not answer in time.")]
    [InlineData(DisconnectReason.UpgradeRejected, "The server refused the connection. Check the server address.")]
    [InlineData(DisconnectReason.DeadConnection, "The server stopped responding.")]
    [InlineData(DisconnectReason.InvalidUrl, "The server address is not valid.")]
    [InlineData(DisconnectReason.Network, "The server cannot be reached. Check the address and your network.")]
    public void DisconnectReason_MapsToItsKey_WithoutRawMessage(DisconnectReason reason, string expectedKey)
    {
        var model = ConnectionStatusView.Build(StateWith(SyncConnectionStatus.WaitingToReconnect, new SyncError(null, reason, RawMessage)));

        Assert.Equal(UiText.Key(expectedKey), model.Error);
        Assert.DoesNotContain(AllTexts(model), text => text.Contains("DEAD", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(DisconnectReason.Requested)]
    [InlineData(DisconnectReason.Left)]
    public void OwnDisconnectReasons_ShowNoError(DisconnectReason reason)
    {
        var model = ConnectionStatusView.Build(StateWith(SyncConnectionStatus.Disconnected, new SyncError(null, reason, RawMessage)));

        Assert.Null(model.Error);
    }

    [Fact]
    public void EveryErrorCodeAndShownReason_HasItsOwnKey()
    {
        var codeKeys = Enum.GetValues<ErrorCode>().Select(c => ConnectionStatusView.ErrorText(new SyncError(c, null, RawMessage))!.Value);
        var reasonKeys = Enum.GetValues<DisconnectReason>()
            .Where(r => r is not DisconnectReason.Requested and not DisconnectReason.Left)
            .Select(r => ConnectionStatusView.ErrorText(new SyncError(null, r, RawMessage))!.Value);

        var all = codeKeys.Concat(reasonKeys).ToList();

        Assert.Equal(Enum.GetValues<ErrorCode>().Length + Enum.GetValues<DisconnectReason>().Length - 2, all.Distinct().Count());
    }

    private static List<string> AllTexts(ConnectionStatusModel model) =>
        new[] { model.Status, model.Error, model.CutsceneSkip }
            .Where(text => text is not null)
            .SelectMany(text => Flatten(text!))
            .ToList();

    private static IEnumerable<string> Flatten(UiText text) => text.Args.SelectMany(Flatten).Prepend(text.Value);
}
