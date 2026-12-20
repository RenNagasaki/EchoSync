using Echosync.Data.Protocol;
using Echosync.Server.Sync;

namespace Echosync.Server.Tests.Sync;

public class SyncSkipTests
{
    private readonly SyncTestHarness h = new();

    private void JoinSynced(params string[] aliases)
    {
        Assert.True(h.Join(aliases[0], skip: CutsceneSkipMode.Synced).Succeeded);
        foreach (var alias in aliases.Skip(1))
            Assert.True(h.Join(alias).Succeeded);
    }

    private void WatchWithoutLine(string alias)
    {
        h.Location(alias, 0);
        h.Enter(alias);
        h.Cutscene(alias);
    }

    private string LastSkipState(string alias) =>
        h.Describe(new OutboundMessage(h.Id(alias), h.Client(alias).Received.OfType<GroupStateMessage>().Last(g => g.Kind == LineKind.Skip)));

    [Fact]
    public void LineGroup_IgnoresAnOpenSkipPrompt()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 5);
        h.SkipPrompt("a");
        h.Ready("a", 5);

        var outputs = h.Ready("b", 5);

        Assert.Equal(["a release 5 Line", "b release 5 Line"], h.Releases(outputs));
    }

    [Fact]
    public void SkipMembersOnDifferentLines_AreReleasedTogether_EachWithItsOwnLineIndex()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5, npc: "npc:1");
        h.PlaceInDialogue("b", 7, npc: "npc:2");
        h.SkipPrompt("a");
        h.SkipPrompt("b");

        var first = h.Ready("a", 5, LineKind.Skip);
        var second = h.Ready("b", 7, LineKind.Skip);

        Assert.Equal(
        [
            "a groupState 5 Skip [a:RC b:-C] nearby=0 hold=none",
            "b groupState 7 Skip [a:RC b:-C] nearby=0 hold=none",
        ], h.Describe(first));
        Assert.Equal(["a release 5 Skip", "b release 7 Skip"], h.Releases(second));
    }

    [Fact]
    public void CutsceneWatcherWithoutALine_WaitsAndGetsTheSkipState_UntilItSkipsToo()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5);
        h.SkipPrompt("a");
        WatchWithoutLine("b");

        var aReady = h.Ready("a", 5, LineKind.Skip);
        h.SkipPrompt("b");
        var bReady = h.Ready("b", -1, LineKind.Skip);

        Assert.Equal(
        [
            "a groupState 5 Skip [a:RC b:-C] nearby=0 hold=none",
            "b groupState -1 Skip [a:RC b:-C] nearby=0 hold=none",
        ], h.Describe(aReady));
        Assert.Equal(["a release 5 Skip", "b release -1 Skip"], h.Releases(bReady));
    }

    [Fact]
    public void SkipMemberWithoutALine_IsReleasedWithLineIndexMinusOne()
    {
        JoinSynced("a");
        WatchWithoutLine("a");
        h.SkipPrompt("a");

        var outputs = h.Ready("a", -1, LineKind.Skip);

        var release = Assert.Single(outputs, o => o.Message is ReleaseMessage);
        Assert.Equal("""{"type":"release","lineIndex":-1,"kind":"skip"}""", new ProtocolCodec().Encode(release.Message));
    }

    [Fact]
    public void MemberInAnOrdinaryNpcTalkOfTheSameArea_DoesNotWait()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 5);
        h.SkipPrompt("a");

        var outputs = h.Ready("a", 5, LineKind.Skip);

        Assert.Equal(["a release 5 Skip"], h.Releases(outputs));
    }

    [Fact]
    public void CutsceneWatcherInAnotherEventOrArea_DoesNotWait()
    {
        JoinSynced("a", "b", "c");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 5, eventKey: "event:2");
        h.Cutscene("b");
        h.PlaceInDialogue("c", 5, territory: 200);
        h.Cutscene("c");
        h.SkipPrompt("a");

        var outputs = h.Ready("a", 5, LineKind.Skip);

        Assert.Equal(["a release 5 Skip"], h.Releases(outputs));
    }

    [Fact]
    public void ReleasedSkipMember_WithItsPromptStillOpen_DoesNotBlockTheOthers()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 5);
        h.SkipPrompt("a");
        h.SkipPrompt("b");
        h.Ready("a", 5, LineKind.Skip);

        var continued = h.Continue("a", 5, LineKind.Skip);
        var bReady = h.Ready("b", 5, LineKind.Skip);

        Assert.Equal(["a release 5 Skip"], h.Releases(continued));
        Assert.Equal(["b release 5 Skip"], h.Releases(bReady));
    }

    [Fact]
    public void ReleasedSkipMember_ReadyAgain_GetsTheReleaseAgain_WithoutAnyStateChange()
    {
        JoinSynced("a");
        h.PlaceInDialogue("a", 5);
        h.SkipPrompt("a");
        h.Ready("a", 5, LineKind.Skip);

        var again = h.Ready("a", 5, LineKind.Skip);

        Assert.Equal(["a release 5 Skip"], h.Describe(again));
    }

    [Fact]
    public void ReleasedSkipMember_DoesNotWait_UntilItReportsItsNextLine()
    {
        JoinSynced("a", "b", "c");
        h.PlaceInDialogue("a", 5);
        h.Cutscene("a");
        h.PlaceInDialogue("b", 5);
        h.Cutscene("b");
        h.SkipPrompt("a");
        h.Ready("a", 5, LineKind.Skip);
        h.Continue("a", 5, LineKind.Skip);
        h.SkipPrompt("a", open: false);

        h.SkipPrompt("b");
        var bReady = h.Ready("b", 5, LineKind.Skip);
        h.Line("a", 6);
        h.PlaceInDialogue("c", 6);
        h.SkipPrompt("c");
        var cReady = h.Ready("c", 6, LineKind.Skip);

        Assert.Equal(["b release 5 Skip"], h.Releases(bReady));
        Assert.Empty(h.Releases(cReady));
        Assert.Equal("c groupState 6 Skip [c:RC a:-C] nearby=0 hold=none", LastSkipState("c"));
    }

    [Fact]
    public void ClosingThePrompt_ClearsSkipReady_AndKeepsTheLineReady()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 5);
        h.Cutscene("b");
        h.SkipPrompt("a");
        h.Ready("a", 5, LineKind.Skip);
        h.Ready("a", 5);

        h.SkipPrompt("a", open: false);
        h.SkipPrompt("a");
        var bReady = h.Ready("b", 5);

        Assert.Equal("a groupState 5 Skip [a:-C b:-C] nearby=0 hold=none", LastSkipState("a"));
        Assert.Equal(["a release 5 Line", "b release 5 Line"], h.Releases(bReady));
    }

    [Fact]
    public void ContinueByASkipMember_WhileAnotherOnlyWaits_SendsBothAFinalEmptySkipState()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5);
        h.SkipPrompt("a");
        WatchWithoutLine("b");
        h.Ready("a", 5, LineKind.Skip);

        var outputs = h.Continue("a", 5, LineKind.Skip);

        Assert.Equal(
        [
            "a release 5 Skip",
            "a groupState 5 Skip [] nearby=0 hold=none",
            "b groupState -1 Skip [] nearby=0 hold=none",
        ], h.Describe(outputs));
    }

    [Fact]
    public void ContinueByASkipMember_ReleasesOnlyTheReadySkipMembers()
    {
        JoinSynced("a", "b", "c");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 5);
        h.PlaceInDialogue("c", 5);
        h.SkipPrompt("a");
        h.SkipPrompt("b");
        h.SkipPrompt("c");
        h.Ready("a", 5, LineKind.Skip);
        h.Ready("b", 5, LineKind.Skip);

        var outputs = h.Continue("a", 5, LineKind.Skip);

        Assert.Equal(["a release 5 Skip", "b release 5 Skip"], h.Releases(outputs));
    }

    [Fact]
    public void WaitingMemberEndingItsCutscene_ReleasesTheReadySkipGroup()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5);
        h.SkipPrompt("a");
        WatchWithoutLine("b");
        h.Ready("a", 5, LineKind.Skip);

        var outputs = h.Cutscene("b", active: false);

        Assert.Equal(["a release 5 Skip"], h.Releases(outputs));
        Assert.Contains("b groupState -1 Skip [] nearby=0 hold=none", h.Describe(outputs));
    }

    [Fact]
    public void ResumedWaitingMember_GetsTheSkipState()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5);
        h.SkipPrompt("a");
        WatchWithoutLine("b");
        h.Ready("a", 5, LineKind.Skip);
        h.Engine.Disconnect(h.Client("b"));

        var resume = h.Join("b", resumeToken: h.Token("b"));

        Assert.Contains("b groupState -1 Skip [a:RC b:-C] nearby=0 hold=none", h.Describe(resume.Outputs));
    }

    [Fact]
    public void ResumeWithThePromptOpen_SendsLineAndSkipState()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 5);
        h.SkipPrompt("a");

        var resume = h.Join("a", resumeToken: h.Token("a"));

        Assert.Equal(
        [
            "a groupState 5 Line [a:-C b:-C] nearby=0 hold=none",
            "a groupState 5 Skip [a:-C] nearby=0 hold=none",
        ], h.Describe(resume.Outputs.Where(o => o.Message is GroupStateMessage)));
    }

    [Fact]
    public void ResumeOfASkipReleasedMember_WithThePromptOpen_ResendsOnlyTheSkipRelease()
    {
        JoinSynced("a");
        h.PlaceInDialogue("a", 5);
        h.SkipPrompt("a");
        h.Ready("a", 5, LineKind.Skip);

        var resume = h.Join("a", resumeToken: h.Token("a"));

        Assert.Equal(["a release 5 Skip"], h.Releases(resume.Outputs));
    }

    [Theory]
    [InlineData("exit")]
    [InlineData("enter")]
    [InlineData("leave")]
    [InlineData("disconnect")]
    public void PromptIsCleared_ByExitEnterLeaveAndDisconnect(string action)
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 5);
        h.SkipPrompt("a");
        h.SkipPrompt("b");
        h.Ready("a", 5, LineKind.Skip);

        switch (action)
        {
            case "exit": h.Send("a", new DialogueExitMessage()); break;
            case "enter": h.Enter("a", npc: "npc:2"); break;
            case "leave": h.Send("a", new LeaveMessage()); break;
            default: h.Engine.Disconnect(h.Client("a")); break;
        }
        var bReady = h.Ready("b", 5, LineKind.Skip);

        Assert.Equal(["b release 5 Skip"], h.Releases(bReady));
    }

    [Fact]
    public void NewLine_KeepsThePromptAndTheSkipVote()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 5);
        h.SkipPrompt("a");
        h.SkipPrompt("b");
        var aReady = h.Ready("a", 5, LineKind.Skip);

        h.Line("a", 6);
        var bReady = h.Ready("b", 5, LineKind.Skip);

        Assert.Empty(h.Releases(aReady));
        Assert.Equal(["a release 6 Skip", "b release 5 Skip"], h.Releases(bReady));
    }

    [Fact]
    public void CutsceneMessage_KeepsPositionReadyAndThePrompt()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 5);
        h.SkipPrompt("a");
        h.Ready("a", 5);

        h.Cutscene("a");
        var bReady = h.Ready("b", 5);
        var aSkip = h.Ready("a", 5, LineKind.Skip);

        Assert.Equal(["a release 5 Line", "b release 5 Line"], h.Releases(bReady));
        Assert.Equal(["a release 5 Skip"], h.Releases(aSkip));
    }

    [Fact]
    public void SkipReady_WithoutAnOpenPrompt_IsNotReady_AndCountsOnAnyLineIndex()
    {
        JoinSynced("a");
        h.PlaceInDialogue("a", 5);

        var withoutPrompt = h.Ready("a", 5, LineKind.Skip);
        h.SkipPrompt("a");
        var olderLine = h.Ready("a", 4, LineKind.Skip);

        Assert.Equal(["a error NotReady Skip"], h.Describe(withoutPrompt));
        Assert.Equal(["a release 5 Skip"], h.Releases(olderLine));
    }

    [Fact]
    public void SkipPromptAndCutscene_OutsideADialogue_AreIgnored()
    {
        JoinSynced("a");
        h.Location("a", 0);

        var prompt = h.SkipPrompt("a");
        var cutscene = h.Cutscene("a");
        var ready = h.Ready("a", -1, LineKind.Skip);

        Assert.Empty(prompt);
        Assert.Empty(cutscene);
        Assert.Equal(["a error NotReady Skip"], h.Describe(ready));
    }

    [Fact]
    public void LineContinue_NotReady_CarriesTheKind()
    {
        JoinSynced("a");
        h.PlaceInDialogue("a", 5, kind: LineKind.Choice);

        var outputs = h.Continue("a", 5, LineKind.Choice);

        Assert.Equal(["a error NotReady Choice"], h.Describe(outputs));
    }

    [Fact]
    public void FreeChannel_IgnoresThePrompt_AndASkipReadyLeavesTheLineUntouched()
    {
        Assert.True(h.Join("a", skip: CutsceneSkipMode.Free).Succeeded);
        Assert.True(h.Join("b").Succeeded);
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 5);

        var prompt = h.SkipPrompt("a");
        var skipReady = h.Ready("a", 5, LineKind.Skip);
        var bReady = h.Ready("b", 5);

        Assert.Empty(prompt);
        Assert.Equal(["a release 5 Skip"], h.Describe(skipReady));
        Assert.Empty(h.Releases(bReady));
    }

    [Fact]
    public void ChannelSettings_FromTheCreator_ReachLaterJoiners()
    {
        var creator = h.Join("a", skip: CutsceneSkipMode.Synced);
        var joiner = h.Join("b", skip: CutsceneSkipMode.Free);
        var plain = h.Join("c");

        Assert.Equal("a joined room a resumed=False skip=Synced", h.Describe(creator.Outputs[0]));
        Assert.Equal("b joined room b resumed=False skip=Synced", h.Describe(joiner.Outputs[0]));
        Assert.Equal("c joined room c resumed=False skip=Synced", h.Describe(plain.Outputs[0]));
    }
}
