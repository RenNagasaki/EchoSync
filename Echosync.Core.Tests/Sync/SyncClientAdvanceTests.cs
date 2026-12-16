using Echosync.Core.Sync;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Sync;

public class SyncClientAdvanceTests
{
    private static SyncClientHarness JoinedOnLine(int lines = 1, CutsceneSkipMode skip = CutsceneSkipMode.Free)
    {
        var h = new SyncClientHarness(skip);
        h.ConnectAndJoin();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        for (var i = 0; i < lines; i++)
            h.ShowTalk($"text {i}");
        h.ClearSent();
        return h;
    }

    [Fact]
    public void RequestAdvance_ReturnsProceed_WhenNeverJoined()
    {
        using var h = new SyncClientHarness();
        h.Client.Connect(h.Options());
        h.Transport.Connected();
        h.Client.Pump();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ShowTalk("hello");
        h.ClearSent();

        Assert.Equal(AdvanceDecision.Proceed, h.Client.RequestAdvance());
        Assert.Empty(h.Sent);
        Assert.False(h.Client.State.Holding);
    }

    [Fact]
    public void RequestAdvance_ReturnsProceed_AfterTransportLoss()
    {
        using var h = JoinedOnLine();
        h.Transport.Disconnected(DisconnectReason.Network, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Client.Pump();

        Assert.Equal(AdvanceDecision.Proceed, h.Client.RequestAdvance());
        Assert.Empty(h.Sent);
        Assert.Equal(SyncConnectionStatus.WaitingToReconnect, h.Client.State.Status);
    }

    [Fact]
    public void RequestAdvance_WhenJoined_SendsReadyAndHolds()
    {
        using var h = JoinedOnLine(lines: 2);

        Assert.Equal(AdvanceDecision.Hold, h.Client.RequestAdvance());

        Assert.Equal([new ReadyMessage(1, LineKind.Line)], h.Sent);
        Assert.True(h.Client.State.Holding);
        Assert.Equal(new LinePosition(1, LineKind.Line), h.Client.State.CurrentPosition);
    }

    [Fact]
    public void RequestAdvance_WhileHolding_ReturnsHoldAndSendsNothing()
    {
        using var h = JoinedOnLine();
        h.Client.RequestAdvance();
        h.ClearSent();

        Assert.Equal(AdvanceDecision.Hold, h.Client.RequestAdvance());
        Assert.Empty(h.Sent);
    }

    [Fact]
    public void MatchingRelease_RaisesAdvanceReleasedOnce()
    {
        using var h = JoinedOnLine();
        h.Client.RequestAdvance();

        h.Receive(new ReleaseMessage(0, LineKind.Line));
        h.Receive(new ReleaseMessage(0, LineKind.Line));

        Assert.Equal([new LinePosition(0, LineKind.Line)], h.Released);
        Assert.False(h.Client.State.Holding);
    }

    // The server ignores a second ready for a line it already released, so holding again would never end.
    [Fact]
    public void RequestAdvance_OnAlreadyReleasedLine_ProceedsWithoutReady()
    {
        using var h = JoinedOnLine();
        h.Client.RequestAdvance();
        h.Receive(new ReleaseMessage(0, LineKind.Line));
        h.ClearSent();

        Assert.Equal(AdvanceDecision.Proceed, h.Client.RequestAdvance());
        Assert.Empty(h.Sent);
        Assert.False(h.Client.State.Holding);
    }

    [Fact]
    public void RequestAdvance_OnNewLineAfterRelease_HoldsAgain()
    {
        using var h = JoinedOnLine();
        h.Client.RequestAdvance();
        h.Receive(new ReleaseMessage(0, LineKind.Line));
        h.ShowTalk("next");
        h.ClearSent();

        Assert.Equal(AdvanceDecision.Hold, h.Client.RequestAdvance());
        Assert.Equal([new ReadyMessage(1, LineKind.Line)], h.Sent);
    }

    [Fact]
    public void RequestAdvance_AfterReenteringDialogue_HoldsOnLineZeroAgain()
    {
        using var h = JoinedOnLine();
        h.Client.RequestAdvance();
        h.Receive(new ReleaseMessage(0, LineKind.Line));
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ShowTalk("text 0");
        h.ClearSent();

        Assert.Equal(AdvanceDecision.Hold, h.Client.RequestAdvance());
        Assert.Equal([new ReadyMessage(0, LineKind.Line)], h.Sent);
    }

    [Fact]
    public void NonMatchingRelease_IsIgnored()
    {
        using var h = JoinedOnLine(lines: 2);
        h.Client.RequestAdvance();

        h.Receive(new ReleaseMessage(0, LineKind.Line));
        h.Receive(new ReleaseMessage(1, LineKind.Choice));

        Assert.Empty(h.Released);
        Assert.True(h.Client.State.Holding);
    }

    [Fact]
    public void TransportLoss_WhileHolding_FailsOpen()
    {
        using var h = JoinedOnLine();
        h.Client.RequestAdvance();

        h.Transport.Disconnected(DisconnectReason.Network, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Client.Pump();

        Assert.Equal([new LinePosition(0, LineKind.Line)], h.Released);
        Assert.False(h.Client.State.Holding);
    }

    [Fact]
    public void Disconnect_WhileHolding_FailsOpenAtOnce()
    {
        using var h = JoinedOnLine();
        h.Client.RequestAdvance();

        h.Client.Disconnect();

        Assert.Equal([new LinePosition(0, LineKind.Line)], h.Released);
        Assert.Equal([new ReadyMessage(0, LineKind.Line), new LeaveMessage()], h.Sent);
    }

    [Fact]
    public void Dispose_WhileHolding_FailsOpenAndDisposesTransport()
    {
        var h = JoinedOnLine();
        h.Client.RequestAdvance();

        h.Client.Dispose();

        Assert.Equal([new LinePosition(0, LineKind.Line)], h.Released);
        Assert.True(h.Transport.Disposed);
    }

    public static TheoryData<string> HoldEnders => ["line", "enter", "exit", "cancel"];

    [Theory]
    [MemberData(nameof(HoldEnders))]
    public void HoldEnds_WithoutEvent(string ender)
    {
        using var h = JoinedOnLine();
        h.Client.RequestAdvance();

        switch (ender)
        {
            case "line":
                h.ShowTalk("next");
                break;
            case "enter":
                h.Client.EnterDialogue(SyncClientHarness.Dialogue with { EventKey = "event:2" });
                break;
            case "exit":
                h.Client.ExitDialogue();
                break;
            case "cancel":
                h.Client.CancelHold();
                break;
        }
        h.Receive(new ReleaseMessage(0, LineKind.Line));

        Assert.Empty(h.Released);
        Assert.False(h.Client.State.Holding);
    }

    [Fact]
    public void ContinueWithoutWaiting_OnlyWhileHolding()
    {
        using var h = JoinedOnLine(lines: 3);

        Assert.False(h.Client.ContinueWithoutWaiting());
        Assert.Empty(h.Sent);

        h.Client.RequestAdvance();
        Assert.True(h.Client.ContinueWithoutWaiting());

        Assert.Equal([new ReadyMessage(2, LineKind.Line), new ContinueWithoutWaitingMessage(2, LineKind.Line)], h.Sent);
        Assert.Contains(h.Log.Lines, line => line.StartsWith("INFO ContinueWithoutWaiting:", StringComparison.Ordinal));
    }

    [Fact]
    public void FreeSkip_ProceedsWithoutMessages_AndConsumesNoIndex()
    {
        using var h = JoinedOnLine(lines: 2, CutsceneSkipMode.Free);

        var skipIndex = h.Client.ShowLine(new LineInput(LineKind.Skip, [], []));
        var decision = h.Client.RequestAdvance();
        var nextIndex = h.ShowTalk("after the cutscene");

        Assert.Equal(-1, skipIndex);
        Assert.Equal(AdvanceDecision.Proceed, decision);
        Assert.Equal(2, nextIndex);
        Assert.Equal([new LineMessage(2, LineKind.Line, "H:after the cutscene")], h.Sent);
    }

    [Fact]
    public void SyncedSkip_ReportsPositionAndHolds()
    {
        using var h = JoinedOnLine(lines: 2, CutsceneSkipMode.Synced);

        var skipIndex = h.Client.ShowLine(new LineInput(LineKind.Skip, [], []));
        var decision = h.Client.RequestAdvance();
        h.Receive(new ReleaseMessage(2, LineKind.Skip));

        Assert.Equal(2, skipIndex);
        Assert.Equal(AdvanceDecision.Hold, decision);
        Assert.Equal([new LineMessage(2, LineKind.Skip, ""), new ReadyMessage(2, LineKind.Skip)], h.Sent);
        Assert.Equal([new LinePosition(2, LineKind.Skip)], h.Released);
    }

    [Fact]
    public void NotReadyWhileHolding_ResyncsOnce_ThenFailsOpen()
    {
        using var h = JoinedOnLine(lines: 2);
        h.Client.UpdateLocation(SyncClientHarness.Here);
        h.Client.RequestAdvance();
        h.ClearSent();

        h.Receive(new ErrorMessage(ErrorCode.NotReady, "Not ready."));

        Assert.Equal(
            [
                new LocationMessage(40, 132, 1, 10f, 0f, 20f),
                new DialogueEnterMessage("npc:1003", "event:66045", "de"),
                new LineMessage(1, LineKind.Line, "H:text 1"),
                new ReadyMessage(1, LineKind.Line),
            ],
            h.Sent);
        Assert.Empty(h.Released);
        h.ClearSent();

        h.Receive(new ErrorMessage(ErrorCode.NotJoined, "Not joined."));

        Assert.Empty(h.Sent);
        Assert.Equal([new LinePosition(1, LineKind.Line)], h.Released);
        Assert.False(h.Client.State.Holding);
    }

    [Fact]
    public void OwnGroupState_IgnoresGroupStateForAnotherPosition()
    {
        using var h = JoinedOnLine(lines: 2);
        GroupMemberInfo[] mine =
        [
            new("m-1", "A", true, true),
            new("m-2", "B", false, true),
            new("m-3", "C", true, false),
        ];

        h.Receive(new GroupStateMessage(1, LineKind.Line, mine, 2, 1765620000000));
        h.Receive(new GroupStateMessage(0, LineKind.Line, [new("m-1", "A", false, true)], 0));
        h.Receive(new GroupStateMessage(1, LineKind.Choice, [new("m-1", "A", false, true)], 0));

        var own = h.Client.State.OwnGroup;
        Assert.NotNull(own);
        Assert.Equal(2, own.ReadyCount);
        Assert.Equal(3, own.Total);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1765620000000), own.HoldUntil);
        Assert.Equal(mine, own.Members);
    }
}
