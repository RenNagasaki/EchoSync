using Echosync.Core.Identity;
using Echosync.Core.Sync;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Sync;

public class SyncClientDialogueTests
{
    private static readonly LineCandidate RowA = new("quest/000/Sheet/1", "Row A text");
    private static readonly LineCandidate RowB = new("quest/000/Sheet/2", "Row B text");

    private static SyncClientHarness Joined()
    {
        var h = new SyncClientHarness();
        h.ConnectAndJoin();
        h.ClearSent();
        return h;
    }

    [Fact]
    public void LineCounter_StartsAtZeroPerEnter()
    {
        using var h = Joined();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        var first = h.ShowTalk("a");
        var second = h.ShowTalk("b");
        h.Client.EnterDialogue(SyncClientHarness.Dialogue with { EventKey = "event:2" });
        var afterEnter = h.ShowTalk("c");

        Assert.Equal((0, 1, 0), (first, second, afterEnter));
        Assert.Equal(
            [
                new DialogueEnterMessage("npc:1003", "event:66045", "de"),
                new LineMessage(0, LineKind.Line, "H:a"),
                new LineMessage(1, LineKind.Line, "H:b"),
                new DialogueEnterMessage("npc:1003", "event:2", "de"),
                new LineMessage(0, LineKind.Line, "H:c"),
            ],
            h.Sent);
    }

    [Fact]
    public void LineCounter_ContinuesWhileDisconnected_AndNothingIsSent()
    {
        using var h = Joined();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ShowTalk("a");
        h.Transport.Disconnected(DisconnectReason.Network, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Client.Pump();
        h.ClearSent();

        var second = h.ShowTalk("b");
        var third = h.ShowTalk("c");

        Assert.Equal((1, 2), (second, third));
        Assert.Empty(h.Sent);
        Assert.Equal(new LinePosition(2, LineKind.Line), h.Client.State.CurrentPosition);
    }

    [Fact]
    public void ChoiceLine_SendsJoinedHashAndJoinedRowKeys()
    {
        using var h = Joined();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ClearSent();

        h.Client.ShowLine(new LineInput(LineKind.Choice, ["Row A text", "Row B text"], [RowA, RowB]));

        Assert.Equal(
            [new LineMessage(0, LineKind.Choice, "H:Row A text|Row B text", "K:quest/000/Sheet/1\nquest/000/Sheet/2#0")],
            h.Sent);
    }

    [Fact]
    public void RowKeyOccurrence_FollowsRunsAndResetsOnEnter()
    {
        using var h = Joined();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ClearSent();

        h.ShowTalk("Row A text", RowA, RowB);
        h.ShowTalk("Row A text", RowA, RowB);
        h.ShowTalk("unknown box", RowA, RowB);
        h.ShowTalk("Row A text", RowA, RowB);
        h.ShowTalk("Row B text", RowA, RowB);
        h.ShowTalk("Row A text", RowA, RowB);
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ShowTalk("Row A text", RowA, RowB);

        Assert.Equal(
            [
                new LineMessage(0, LineKind.Line, "H:Row A text", "K:quest/000/Sheet/1#0"),
                new LineMessage(1, LineKind.Line, "H:Row A text", "K:quest/000/Sheet/1#0"),
                new LineMessage(2, LineKind.Line, "H:unknown box"),
                new LineMessage(3, LineKind.Line, "H:Row A text", "K:quest/000/Sheet/1#0"),
                new LineMessage(4, LineKind.Line, "H:Row B text", "K:quest/000/Sheet/2#0"),
                new LineMessage(5, LineKind.Line, "H:Row A text", "K:quest/000/Sheet/1#1"),
                new DialogueEnterMessage("npc:1003", "event:66045", "de"),
                new LineMessage(0, LineKind.Line, "H:Row A text", "K:quest/000/Sheet/1#0"),
            ],
            h.Sent);
    }

    [Fact]
    public void RowKeyOccurrence_RestartsAtEveryChoice_SoAHubMenuLoopKeepsItsKeys()
    {
        using var h = Joined();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ClearSent();
        var menu = new LineInput(LineKind.Choice, ["Row A text", "Row B text"], [RowA, RowB]);

        h.ShowTalk("Row A text", RowA, RowB);
        h.Client.ShowLine(menu);
        h.ShowTalk("Row B text", RowA, RowB);
        h.Client.ShowLine(menu);
        h.ShowTalk("Row B text", RowA, RowB);
        h.Client.ShowLine(menu);

        const string menuHash = "H:Row A text|Row B text";
        const string menuKey = "K:quest/000/Sheet/1\nquest/000/Sheet/2#0";
        Assert.Equal(
            [
                new LineMessage(0, LineKind.Line, "H:Row A text", "K:quest/000/Sheet/1#0"),
                new LineMessage(1, LineKind.Choice, menuHash, menuKey),
                new LineMessage(2, LineKind.Line, "H:Row B text", "K:quest/000/Sheet/2#0"),
                new LineMessage(3, LineKind.Choice, menuHash, menuKey),
                new LineMessage(4, LineKind.Line, "H:Row B text", "K:quest/000/Sheet/2#0"),
                new LineMessage(5, LineKind.Choice, menuHash, menuKey),
            ],
            h.Sent);
    }

    [Fact]
    public void StateSync_AfterFirstJoinMidDialogue_SendsLocationEnterAndLine()
    {
        using var h = new SyncClientHarness();
        h.Client.UpdateLocation(SyncClientHarness.Here);
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ShowTalk("a");
        h.ShowTalk("b");
        h.Client.RequestAdvance();

        h.ConnectAndJoin();

        Assert.Equal(
            [
                h.ExpectedJoin(),
                new LocationMessage(40, 132, 1, 10f, 0f, 20f),
                new DialogueEnterMessage("npc:1003", "event:66045", "de"),
                new LineMessage(1, LineKind.Line, "H:b"),
                new CutsceneMessage(false),
            ],
            h.Sent);
    }

    [Fact]
    public void StateSync_AfterResume_ResendsPositionWithoutReady()
    {
        using var h = Joined();
        h.Client.UpdateLocation(SyncClientHarness.Here);
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ShowTalk("a");
        h.Client.RequestAdvance();
        h.Transport.Disconnected(DisconnectReason.Network, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Client.Pump();
        h.ClearSent();

        h.Transport.Connected();
        h.Receive(SyncClientHarness.Joined(token: "tok-2", resumed: true));

        Assert.Equal(
            [
                h.ExpectedJoin(resumeToken: "tok-1"),
                new LocationMessage(40, 132, 1, 10f, 0f, 20f),
                new DialogueEnterMessage("npc:1003", "event:66045", "de"),
                new LineMessage(0, LineKind.Line, "H:a"),
                new CutsceneMessage(false),
            ],
            h.Sent);
        Assert.Equal(SyncConnectionStatus.Joined, h.Client.State.Status);
    }

    [Fact]
    public void StateSync_AfterResumedFalse_ResendsPosition()
    {
        using var h = Joined();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ShowTalk("a");
        h.Transport.Disconnected(DisconnectReason.ServerShutdown, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Client.Pump();
        h.ClearSent();

        h.Transport.Connected();
        h.Receive(SyncClientHarness.Joined(token: "tok-new", resumed: false));

        Assert.Equal(
            [
                h.ExpectedJoin(resumeToken: "tok-1"),
                new DialogueEnterMessage("npc:1003", "event:66045", "de"),
                new LineMessage(0, LineKind.Line, "H:a"),
                new CutsceneMessage(false),
            ],
            h.Sent);
    }

    [Fact]
    public void StateSync_AfterChannelSwitch_SendsExitWhenNotInDialogue()
    {
        using var h = Joined();
        h.Client.UpdateLocation(SyncClientHarness.Here);
        h.ClearSent();

        h.Client.Connect(h.Options("other"));
        h.Receive(SyncClientHarness.Joined("other", "tok-other"));

        Assert.Equal(
            [
                h.ExpectedJoin("other"),
                new LocationMessage(40, 132, 1, 10f, 0f, 20f),
                new DialogueExitMessage(),
            ],
            h.Sent);
        Assert.Equal("other", h.Client.State.Channel);
    }

    [Fact]
    public void DialogueMessages_BeforeJoin_OnlyUpdateLocalState()
    {
        using var h = new SyncClientHarness();
        h.Client.Connect(h.Options());
        h.Transport.Connected();
        h.Client.Pump();
        h.ClearSent();

        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ShowTalk("a");
        h.Client.ExitDialogue();

        Assert.Empty(h.Sent);
        Assert.Null(h.Client.State.CurrentPosition);
    }

    [Fact]
    public void LocationNull_EndsTheDialogue()
    {
        using var h = Joined();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ShowTalk("a");
        h.ClearSent();

        h.Client.UpdateLocation(null);

        Assert.Equal([new DialogueExitMessage()], h.Sent);
        Assert.Null(h.Client.State.CurrentPosition);
    }

    [Fact]
    public void Location_IsSentOnChangeAtMostTwicePerSecond_AndAtLeastEveryTwoSeconds()
    {
        using var h = Joined();
        var a = SyncClientHarness.Here;
        var b = a with { X = 11f };
        var c = a with { X = 12f };

        h.Client.UpdateLocation(a);
        h.Clock.Advance(TimeSpan.FromMilliseconds(100));
        h.Client.UpdateLocation(b);
        h.Clock.Advance(TimeSpan.FromMilliseconds(399));
        h.Client.UpdateLocation(b);
        h.Clock.Advance(TimeSpan.FromMilliseconds(1));
        h.Client.UpdateLocation(b);
        h.Clock.Advance(TimeSpan.FromMilliseconds(1999));
        h.Client.UpdateLocation(b);
        h.Clock.Advance(TimeSpan.FromMilliseconds(1));
        h.Client.Pump();
        h.Clock.Advance(TimeSpan.FromMilliseconds(500));
        h.Client.UpdateLocation(c);

        Assert.Equal(
            [
                new LocationMessage(40, 132, 1, 10f, 0f, 20f),
                new LocationMessage(40, 132, 1, 11f, 0f, 20f),
                new LocationMessage(40, 132, 1, 11f, 0f, 20f),
                new LocationMessage(40, 132, 1, 12f, 0f, 20f),
            ],
            h.Sent);
    }

    [Fact]
    public void Location_IsNotSentWhileNotJoined()
    {
        using var h = new SyncClientHarness();
        h.Client.Connect(h.Options());

        h.Client.UpdateLocation(SyncClientHarness.Here);
        h.Clock.Advance(TimeSpan.FromSeconds(5));
        h.Client.Pump();

        Assert.Empty(h.Sent);
    }
}
