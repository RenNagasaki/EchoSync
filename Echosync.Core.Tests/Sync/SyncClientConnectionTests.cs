using Echosync.Core.Sync;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Sync;

public class SyncClientConnectionTests
{
    [Fact]
    public void Connect_StartsTransport_AndJoinsOnlyAfterWelcome()
    {
        using var h = new SyncClientHarness();

        h.Client.Connect(h.Options());
        h.Client.Pump();
        var beforeWelcome = h.Sent.ToList();
        var statusBeforeWelcome = h.Client.State.Status;
        h.Transport.Connected();
        h.Client.Pump();
        var statusAfterWelcome = h.Client.State.Status;
        h.Receive(SyncClientHarness.Joined());

        Assert.Equal([SyncClientHarness.ServerUrl], h.Transport.StartedUrls);
        Assert.Empty(beforeWelcome);
        Assert.Equal(SyncConnectionStatus.Connecting, statusBeforeWelcome);
        Assert.Equal(SyncConnectionStatus.Joining, statusAfterWelcome);
        Assert.Equal([h.ExpectedJoin(), new DialogueExitMessage()], h.Sent);
        Assert.Equal(
            (SyncConnectionStatus.Joined, "my-group_1", "m-1"),
            (h.Client.State.Status, h.Client.State.Channel, h.Client.State.MemberId));
    }

    [Theory]
    [InlineData("bad channel!", "pw", ErrorCode.InvalidChannel)]
    [InlineData("", "pw", ErrorCode.InvalidChannel)]
    [InlineData("my-group_1", "", ErrorCode.AuthFailed)]
    public void InvalidChannelOrPassword_IsNotSent(string channel, string password, ErrorCode expected)
    {
        using var h = new SyncClientHarness();

        h.Client.Connect(new ChannelOptions(SyncClientHarness.ServerUrl, channel, password, "A", CutsceneSkipMode.Free));
        h.Client.Pump();

        Assert.Empty(h.Transport.StartedUrls);
        Assert.Empty(h.Sent);
        Assert.Equal(SyncConnectionStatus.Failed, h.Client.State.Status);
        Assert.Equal(expected, h.Client.State.LastError?.Code);
    }

    [Fact]
    public void InvalidPasswordTooLong_IsNotSent()
    {
        using var h = new SyncClientHarness();

        h.Client.Connect(new ChannelOptions(SyncClientHarness.ServerUrl, "ok", new string('x', 65), "A", CutsceneSkipMode.Free));

        Assert.Empty(h.Transport.StartedUrls);
        Assert.Equal(ErrorCode.AuthFailed, h.Client.State.LastError?.Code);
    }

    [Theory]
    [InlineData(ErrorCode.AuthFailed)]
    [InlineData(ErrorCode.InvalidChannel)]
    public void AuthFailedOrInvalidChannel_StopsWithoutRetry(ErrorCode code)
    {
        using var h = new SyncClientHarness();
        h.Client.Connect(h.Options());
        h.Transport.Connected();
        h.Client.Pump();

        h.Receive(new ErrorMessage(code, "Rejected."));
        h.Clock.Advance(TimeSpan.FromSeconds(120));
        h.Client.Pump();

        Assert.Equal([h.ExpectedJoin()], h.Sent);
        Assert.Equal(1, h.Transport.StopCount);
        Assert.Equal(SyncConnectionStatus.Failed, h.Client.State.Status);
        Assert.Equal(new SyncError(code, null, "Rejected."), h.Client.State.LastError);
    }

    [Fact]
    public void RateLimited_RetriesJoinAfterSixtySeconds()
    {
        using var h = new SyncClientHarness();
        h.Client.Connect(h.Options());
        h.Transport.Connected();
        h.Client.Pump();

        h.Receive(new ErrorMessage(ErrorCode.RateLimited, "Too many attempts."));
        h.Clock.Advance(TimeSpan.FromSeconds(59.999));
        h.Client.Pump();
        var beforeRetry = h.Sent.Count;
        h.Clock.Advance(TimeSpan.FromMilliseconds(1));
        h.Client.Pump();
        h.Clock.Advance(TimeSpan.FromSeconds(60));
        h.Client.Pump();

        Assert.Equal(1, beforeRetry);
        Assert.Equal([h.ExpectedJoin(), h.ExpectedJoin()], h.Sent);
        Assert.Equal(0, h.Transport.StopCount);
        Assert.Equal(ErrorCode.RateLimited, h.Client.State.LastError?.Code);
    }

    [Fact]
    public void Disconnect_SendsLeaveFirst_ThenStopsAfterServerClose()
    {
        using var h = new SyncClientHarness();
        h.ConnectAndJoin();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ClearSent();

        h.Client.Disconnect();
        var stopsBeforeClose = h.Transport.StopCount;
        h.Transport.Disconnected(DisconnectReason.Left, willReconnect: false);
        h.Client.Pump();

        Assert.Equal([new LeaveMessage()], h.Sent);
        Assert.Equal((0, 1), (stopsBeforeClose, h.Transport.StopCount));
        Assert.Equal(SyncConnectionStatus.Disconnected, h.Client.State.Status);
        Assert.Null(h.Client.State.Channel);
    }

    [Fact]
    public void Disconnect_StopsAfterTwoSecondsWithoutServerClose()
    {
        using var h = new SyncClientHarness();
        h.ConnectAndJoin();
        h.ClearSent();

        h.Client.Disconnect();
        h.Clock.Advance(TimeSpan.FromMilliseconds(1999));
        h.Client.Pump();
        var stopsBeforeTimeout = h.Transport.StopCount;
        h.Clock.Advance(TimeSpan.FromMilliseconds(1));
        h.Client.Pump();

        Assert.Equal([new LeaveMessage()], h.Sent);
        Assert.Equal((0, 1), (stopsBeforeTimeout, h.Transport.StopCount));
    }

    [Fact]
    public void Disconnect_WhenNotJoined_StopsAtOnceWithoutLeave()
    {
        using var h = new SyncClientHarness();
        h.Client.Connect(h.Options());

        h.Client.Disconnect();

        Assert.Empty(h.Sent);
        Assert.Equal(1, h.Transport.StopCount);
        Assert.Equal(SyncConnectionStatus.Disconnected, h.Client.State.Status);
    }

    [Fact]
    public void ResumeToken_IsSentOnlyWhenRejoiningTheSameChannel()
    {
        using var h = new SyncClientHarness();
        h.ConnectAndJoin(token: "tok-1");
        h.Transport.Disconnected(DisconnectReason.Network, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Client.Pump();
        h.Transport.Connected();
        h.Receive(SyncClientHarness.Joined(token: "tok-2", resumed: true));
        h.ClearSent();

        h.Client.Connect(h.Options("other"));
        h.Receive(SyncClientHarness.Joined("other", "tok-other"));
        h.Client.Connect(h.Options());

        var joins = h.Sent.OfType<JoinMessage>().ToList();
        Assert.Equal([h.ExpectedJoin("other"), h.ExpectedJoin()], joins);
    }

    [Fact]
    public void ResumeToken_ReconnectUsesLatestTokenOfThatChannel()
    {
        using var h = new SyncClientHarness();
        h.ConnectAndJoin(token: "tok-1");
        h.Transport.Disconnected(DisconnectReason.Network, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Client.Pump();
        h.Transport.Connected();
        h.Receive(SyncClientHarness.Joined(token: "tok-2", resumed: true));
        h.Transport.Disconnected(DisconnectReason.Idle, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Client.Pump();
        h.ClearSent();

        h.Transport.Connected();
        h.Client.Pump();

        Assert.Equal([h.ExpectedJoin(resumeToken: "tok-2")], h.Sent);
    }

    [Fact]
    public void Connect_WithAnotherServerUrl_LeavesThenStartsTheNewServer()
    {
        using var h = new SyncClientHarness();
        h.ConnectAndJoin();
        h.ClearSent();

        h.Client.Connect(h.Options(serverUrl: "wss://other.example.org"));
        var startsWhileLeaving = h.Transport.StartedUrls.Count;
        h.Transport.Disconnected(DisconnectReason.Left, willReconnect: false);
        h.Client.Pump();

        Assert.Equal([new LeaveMessage()], h.Sent);
        Assert.Equal(1, startsWhileLeaving);
        Assert.Equal([SyncClientHarness.ServerUrl, "wss://other.example.org"], h.Transport.StartedUrls);
        Assert.Equal(1, h.Transport.StopCount);
        Assert.Equal(SyncConnectionStatus.Connecting, h.Client.State.Status);
    }

    [Fact]
    public void ChangedDisplayName_AppliesAtNextJoin()
    {
        using var h = new SyncClientHarness();
        h.ConnectAndJoin();
        h.ClearSent();

        h.Client.Connect(h.Options() with { DisplayName = "Renamed" });
        var sentOnSameChannel = h.Sent.Count;
        h.Transport.Disconnected(DisconnectReason.Network, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Transport.Connected();
        h.Client.Pump();

        Assert.Equal(0, sentOnSameChannel);
        Assert.Equal([h.ExpectedJoin(resumeToken: "tok-1") with { DisplayName = "Renamed" }], h.Sent);
    }

    [Fact]
    public void TransportClosedWithoutReconnect_IsReportedAsFailed()
    {
        using var h = new SyncClientHarness();
        h.ConnectAndJoin();

        h.Transport.Disconnected(DisconnectReason.Replaced, willReconnect: false);
        h.Client.Pump();

        Assert.Equal(SyncConnectionStatus.Failed, h.Client.State.Status);
        Assert.Equal(DisconnectReason.Replaced, h.Client.State.LastError?.Reason);
    }

    [Fact]
    public void MembersMessage_UpdatesState_AndRaisesStateChanged()
    {
        using var h = new SyncClientHarness();
        h.ConnectAndJoin();
        var changes = 0;
        h.Client.StateChanged += () => changes++;
        MemberInfo[] members = [new("m-1", "A", true), new("m-2", "B", false)];

        h.Receive(new MembersMessage(members));
        h.Client.Pump();

        Assert.Equal(members, h.Client.State.Members);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void Logs_ContainNoPasswordTokenOrDisplayName()
    {
        using var h = new SyncClientHarness();
        h.ConnectAndJoin(token: "secret-token-1");
        h.Transport.Disconnected(DisconnectReason.Network, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Client.Pump();
        h.Transport.Connected();
        h.Receive(SyncClientHarness.Joined(token: "secret-token-2", resumed: true));
        h.Client.Connect(h.Options("other"));
        h.Receive(new ErrorMessage(ErrorCode.AuthFailed, "Wrong password."));

        Assert.Contains(h.Log.Lines, line => line == "INFO SendJoin: join channel=my-group_1 cutsceneSkip=Free resume=False");
        Assert.Contains(h.Log.Lines, line => line == "INFO SendJoin: join channel=my-group_1 cutsceneSkip=Free resume=True");
        Assert.DoesNotContain(h.Log.Lines, line =>
            line.Contains(SyncClientHarness.Password, StringComparison.Ordinal)
            || line.Contains("secret-token", StringComparison.Ordinal)
            || line.Contains(SyncClientHarness.DisplayName, StringComparison.Ordinal));
    }
}
