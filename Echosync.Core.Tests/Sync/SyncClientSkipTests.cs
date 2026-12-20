using Echosync.Core.Sync;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Sync;

public class SyncClientSkipTests
{
    private static readonly LinePosition SkipOnLine1 = new(1, LineKind.Skip);

    private static SyncClientHarness JoinedOnLine1(CutsceneSkipMode skip = CutsceneSkipMode.Synced)
    {
        var h = new SyncClientHarness(skip);
        h.ConnectAndJoin();
        h.Client.UpdateLocation(SyncClientHarness.Here);
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ShowTalk("text 0");
        h.ShowTalk("text 1");
        h.ClearSent();
        return h;
    }

    private static void Reconnect(SyncClientHarness h, Action? whileDisconnected = null)
    {
        h.Transport.Disconnected(DisconnectReason.Network, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Client.Pump();
        whileDisconnected?.Invoke();
        h.ClearSent();
        h.Transport.Connected();
        h.Client.Pump();
        h.Receive(SyncClientHarness.Joined(token: "tok-2", resumed: true, skip: h.SkipMode));
    }

    [Fact]
    public void OpeningThePrompt_SendsSkipPrompt_AndConsumesNoLineIndex()
    {
        using var h = JoinedOnLine1();

        h.Client.OpenSkipPrompt();
        var next = h.ShowTalk("text 2");

        Assert.Equal([new SkipPromptMessage(true), new LineMessage(2, LineKind.Line, "H:text 2")], h.Sent);
        Assert.Equal(2, next);
        Assert.True(h.Client.State.SkipPromptOpen);
    }

    [Fact]
    public void AdvanceWhileThePromptIsOpen_IsALineReady()
    {
        using var h = JoinedOnLine1();
        h.Client.OpenSkipPrompt();

        var decision = h.Client.RequestAdvance();

        Assert.Equal(AdvanceDecision.Hold, decision);
        Assert.Equal([new SkipPromptMessage(true), new ReadyMessage(1, LineKind.Line)], h.Sent);
    }

    [Fact]
    public void SkipHoldAndNo_DoNotEndAHeldLine()
    {
        using var h = JoinedOnLine1();
        h.Client.RequestAdvance();
        h.Client.OpenSkipPrompt();

        var skip = h.Client.RequestSkip();
        h.Client.CloseSkipPrompt();

        Assert.Equal(AdvanceDecision.Hold, skip);
        Assert.Equal(
            [new ReadyMessage(1, LineKind.Line), new SkipPromptMessage(true), new ReadyMessage(1, LineKind.Skip), new SkipPromptMessage(false)],
            h.Sent);
        Assert.True(h.Client.State.Holding);
        Assert.Null(h.Client.State.SkipHold);
        Assert.Empty(h.Released);
    }

    [Fact]
    public void SkipRelease_EndsAHeldLineWithoutAdvancingIt_AndTheNextAdvancePasses()
    {
        using var h = JoinedOnLine1();
        h.Client.RequestAdvance();
        h.Client.OpenSkipPrompt();
        h.Client.RequestSkip();

        h.Receive(new ReleaseMessage(1, LineKind.Skip));
        h.ClearSent();
        var after = h.Client.RequestAdvance();

        Assert.Equal([SkipOnLine1], h.Released);
        Assert.False(h.Client.State.Holding);
        Assert.Equal(AdvanceDecision.Proceed, after);
        Assert.Empty(h.Sent);
    }

    [Fact]
    public void SkipRelease_WithoutAHeldLine_LetsTheNextAdvancePassWithoutReady()
    {
        using var h = JoinedOnLine1();
        h.Client.OpenSkipPrompt();
        h.Client.RequestSkip();

        h.Receive(new ReleaseMessage(1, LineKind.Skip));
        h.ClearSent();
        var after = h.Client.RequestAdvance();

        Assert.Equal(AdvanceDecision.Proceed, after);
        Assert.Empty(h.Sent);
    }

    [Fact]
    public void Continue_TargetsTheSkipHold_WhenOneExists()
    {
        using var h = JoinedOnLine1();
        h.Client.RequestAdvance();
        h.Client.OpenSkipPrompt();
        h.Client.RequestSkip();
        h.ClearSent();

        Assert.True(h.Client.ContinueWithoutWaiting());

        Assert.Equal([new ContinueWithoutWaitingMessage(1, LineKind.Skip)], h.Sent);
    }

    [Fact]
    public void Continue_WithThePromptOpenButOnlyALineHeld_TargetsTheLine()
    {
        using var h = JoinedOnLine1();
        h.Client.OpenSkipPrompt();
        h.Client.RequestAdvance();
        h.ClearSent();

        Assert.True(h.Client.ContinueWithoutWaiting());

        Assert.Equal([new ContinueWithoutWaitingMessage(1, LineKind.Line)], h.Sent);
    }

    [Fact]
    public void NewLineWhileYesIsHeld_KeepsTheSkipHold_AndTheReleaseOnTheNewLineAnswersIt()
    {
        using var h = JoinedOnLine1();
        h.Client.OpenSkipPrompt();
        h.Client.RequestSkip();

        h.ShowTalk("text 2");
        var heldAfterTheLine = h.Client.State.SkipHold;
        h.Receive(new ReleaseMessage(2, LineKind.Skip));

        Assert.Equal(SkipOnLine1, heldAfterTheLine);
        Assert.True(h.Client.State.SkipPromptOpen);
        Assert.Equal([SkipOnLine1], h.Released);
    }

    [Fact]
    public void Rejoin_WithThePromptOpen_SendsEnterLineSkipPromptAndCutscene_WithoutReady()
    {
        using var h = JoinedOnLine1();
        h.Client.SetCutscene(true);
        h.Client.OpenSkipPrompt();

        Reconnect(h);

        Assert.Equal(
            [
                h.ExpectedJoin(resumeToken: "tok-1"),
                new LocationMessage(40, 132, 1, 10f, 0f, 20f),
                new DialogueEnterMessage("npc:1003", "event:66045", "de"),
                new LineMessage(1, LineKind.Line, "H:text 1"),
                new SkipPromptMessage(true),
                new CutsceneMessage(true),
            ],
            h.Sent);
    }

    [Fact]
    public void Rejoin_AfterTheCutsceneEndedDuringTheOutage_SendsCutsceneFalse()
    {
        using var h = JoinedOnLine1();
        h.Client.SetCutscene(true);

        Reconnect(h, () => h.Client.SetCutscene(false));

        Assert.Equal(new CutsceneMessage(false), h.Sent[^1]);
    }

    [Fact]
    public void CutsceneTurningOnAfterATalkLine_SendsOnlyCutscene()
    {
        using var h = JoinedOnLine1();

        h.Client.SetCutscene(true);
        h.Client.SetCutscene(true);

        Assert.Equal([new CutsceneMessage(true)], h.Sent);
    }

    [Fact]
    public void ReEnterWithThePromptOpen_ResendsPromptThenCutscene_AndEndsAHeldSkipWithoutRelease()
    {
        using var h = JoinedOnLine1();
        h.Client.SetCutscene(true);
        h.Client.OpenSkipPrompt();
        h.Client.RequestSkip();
        h.ClearSent();

        h.Client.EnterDialogue(SyncClientHarness.Dialogue with { NpcKey = "npc:2000" });

        Assert.Equal(
            [new DialogueEnterMessage("npc:2000", "event:66045", "de"), new SkipPromptMessage(true), new CutsceneMessage(true)],
            h.Sent);
        Assert.Null(h.Client.State.SkipHold);
        Assert.Empty(h.Released);
    }

    [Fact]
    public void FreeChannel_SendsNoSkipPrompt_AndASkipProceedsAtOnce()
    {
        using var h = JoinedOnLine1(CutsceneSkipMode.Free);

        h.Client.OpenSkipPrompt();
        var decision = h.Client.RequestSkip();

        Assert.Equal(AdvanceDecision.Proceed, decision);
        Assert.Empty(h.Sent);
    }

    [Fact]
    public void SkipRejectedTwice_ResyncsOnce_ThenSkipsWithoutTheGroup()
    {
        using var h = JoinedOnLine1();
        h.Client.OpenSkipPrompt();
        h.Client.RequestSkip();
        h.ClearSent();

        h.Receive(new ErrorMessage(ErrorCode.NotReady, "stale", LineKind.Skip));
        var resync = h.Sent.ToList();
        h.Receive(new ErrorMessage(ErrorCode.NotReady, "stale", LineKind.Skip));

        Assert.Equal(new ReadyMessage(1, LineKind.Skip), resync[^1]);
        Assert.Contains(new SkipPromptMessage(true), resync);
        Assert.Equal([SkipOnLine1], h.Released);
        Assert.Null(h.Client.State.SkipHold);
    }

    [Fact]
    public void LineNotReady_WithASkipHold_LeavesTheSkipHoldUntouched()
    {
        using var h = JoinedOnLine1();
        h.Client.RequestAdvance();
        h.Client.OpenSkipPrompt();
        h.Client.RequestSkip();
        h.ClearSent();

        h.Receive(new ErrorMessage(ErrorCode.NotReady, "stale", LineKind.Line));

        Assert.Equal(new ReadyMessage(1, LineKind.Line), h.Sent[^1]);
        Assert.Equal(SkipOnLine1, h.Client.State.SkipHold);
    }

    [Fact]
    public void DisconnectWithALineAndASkipHold_SkipsWithoutReleasingTheLine()
    {
        using var h = JoinedOnLine1();
        h.Client.RequestAdvance();
        h.Client.OpenSkipPrompt();
        h.Client.RequestSkip();

        h.Transport.Disconnected(DisconnectReason.Network, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Client.Pump();

        Assert.Equal([SkipOnLine1], h.Released);
        Assert.False(h.Client.State.Holding);
    }

    [Fact]
    public void GroupStates_KeepTheLineAndTheSkipVoteApart()
    {
        using var h = JoinedOnLine1();
        h.Client.OpenSkipPrompt();

        h.Receive(new GroupStateMessage(1, LineKind.Line,
            [new GroupMemberInfo("m-1", "A", false, true), new GroupMemberInfo("m-2", "B", true, true), new GroupMemberInfo("m-3", "C", true, true)], 0));
        h.Receive(new GroupStateMessage(1, LineKind.Skip,
            [new GroupMemberInfo("m-1", "A", true, true), new GroupMemberInfo("m-2", "B", false, true)], 0, Others: []));
        var line = h.Client.State.OwnGroup;
        var skip = h.Client.State.SkipGroup;
        h.Receive(new GroupStateMessage(1, LineKind.Skip, [], 0, Others: []));

        Assert.Equal((2, 3), (line!.ReadyCount, line.Total));
        Assert.Equal((1, 2), (skip!.ReadyCount, skip.Total));
        Assert.Null(h.Client.State.SkipGroup);
        Assert.Equal(3, h.Client.State.OwnGroup!.Total);
    }
}
