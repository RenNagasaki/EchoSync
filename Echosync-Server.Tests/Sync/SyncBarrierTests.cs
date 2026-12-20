using Echosync.Data.Protocol;

namespace Echosync.Server.Tests.Sync;

public class SyncBarrierTests
{
    private readonly SyncTestHarness h = new();

    [Fact]
    public void Barrier_ReleasesOnlyWhenAllMembersAreReady()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);

        var firstReady = h.Ready("a", 1);
        var secondReady = h.Ready("b", 1);

        Assert.Equal(
        [
            "a groupState 1 Line [a:RC b:-C] nearby=0 hold=none",
            "b groupState 1 Line [a:RC b:-C] nearby=0 hold=none",
        ], h.Describe(firstReady));
        Assert.Equal(["a release 1 Line", "b release 1 Line"], h.Describe(secondReady));
    }

    [Fact]
    public void ClockAdvance_WithoutStartHold_ReleasesNobodyAndKeepsGroup()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);
        h.Ready("a", 1);

        h.Clock.Advance(TimeSpan.FromDays(3));
        var tick = h.Tick();
        var lateReady = h.Ready("b", 1);

        Assert.Empty(tick);
        Assert.Equal(["a release 1 Line", "b release 1 Line"], h.Describe(lateReady));
    }

    [Fact]
    public void ContinueWithoutWaiting_ReleasesExactlyTheReadyMembers()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 2);
        h.PlaceInDialogue("b", 2);
        h.PlaceInDialogue("c", 2);
        h.Ready("a", 2);
        h.Ready("b", 2);

        var outputs = h.Continue("a", 2);

        Assert.Equal(
        [
            "a release 2 Line",
            "b release 2 Line",
            "c groupState 2 Line [c:-C] nearby=0 hold=none",
        ], h.Describe(outputs));
    }

    [Fact]
    public void LeftBehindMember_BecomingReady_ReleasesOnlyItself()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 2);
        h.PlaceInDialogue("b", 2);
        h.PlaceInDialogue("c", 2);
        h.Ready("a", 2);
        h.Ready("b", 2);
        h.Continue("a", 2);
        h.Line("a", 3);
        h.Line("b", 3);

        var outputs = h.Ready("c", 2);

        Assert.Equal(
        [
            "c release 2 Line",
            "a groupState 3 Line [a:-C b:-C] nearby=0 hold=none",
            "b groupState 3 Line [a:-C b:-C] nearby=0 hold=none",
        ], h.Describe(outputs));
    }

    [Fact]
    public void BehindMember_JoinsTheGroup_WhenItsPositionMatches()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 3);
        h.PlaceInDialogue("b", 3);
        h.PlaceInDialogue("c", 1);

        var catchUpStep = h.Line("c", 2);
        var matching = h.Line("c", 3);
        var allReady = new[] { h.Ready("a", 3), h.Ready("b", 3), h.Ready("c", 3) };

        Assert.Equal(
        [
            "a groupState 3 Line [a:-C b:-C] nearby=0 hold=none",
            "b groupState 3 Line [a:-C b:-C] nearby=0 hold=none",
            "c groupState 2 Line [c:-C] nearby=0 hold=none",
        ], h.Describe(catchUpStep));
        Assert.Equal(
        [
            "a groupState 3 Line [a:-C b:-C c:-C] nearby=0 hold=none",
            "b groupState 3 Line [a:-C b:-C c:-C] nearby=0 hold=none",
            "c groupState 3 Line [a:-C b:-C c:-C] nearby=0 hold=none",
        ], h.Describe(matching));
        Assert.Equal(["a release 3 Line", "b release 3 Line", "c release 3 Line"], h.Releases(allReady.SelectMany(o => o)));
        Assert.Empty(h.Releases(allReady[0].Concat(allReady[1])));
    }

    [Fact]
    public void StaleReady_ForAnotherLineOrKind_ChangesNothing()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 2);
        h.PlaceInDialogue("b", 2);

        var oldLine = h.Ready("a", 1);
        var otherKind = h.Ready("a", 2, LineKind.Choice);
        var other = h.Ready("b", 2);

        Assert.Empty(oldLine);
        Assert.Empty(otherKind);
        Assert.Equal(
        [
            "a groupState 2 Line [a:-C b:RC] nearby=0 hold=none",
            "b groupState 2 Line [a:-C b:RC] nearby=0 hold=none",
        ], h.Describe(other));
    }

    [Fact]
    public void ReleasedMember_IsNotCountedInItsOldGroup_EvenWhenRepeatingItsLine()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 2);
        h.PlaceInDialogue("b", 2);
        h.PlaceInDialogue("c", 2);
        h.Ready("a", 2);
        h.Ready("b", 2);
        h.Continue("a", 2);

        var repeatedLine = h.Line("b", 2);
        var repeatedReady = h.Ready("a", 2);
        var repeatedContinue = h.Continue("a", 2);
        var last = h.Ready("c", 2);

        Assert.Empty(repeatedLine);
        Assert.Empty(repeatedReady);
        Assert.Empty(repeatedContinue);
        Assert.Equal(["c release 2 Line"], h.Describe(last));
    }

    [Fact]
    public void SameLanguage_DifferentTextHash_FormsSeparateGroups()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1, language: "en", hash: "x");
        h.PlaceInDialogue("b", 1, language: "en", hash: "y");

        var outputs = h.Ready("a", 1);

        Assert.Equal(["a release 1 Line", "b groupState 1 Line [b:-C] nearby=0 hold=none"], h.Describe(outputs));
    }

    [Fact]
    public void MixedLanguages_IgnoreTheTextHash()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1, language: "en", hash: "x");
        h.PlaceInDialogue("b", 1, language: "de", hash: "y");

        var first = h.Ready("a", 1);
        var second = h.Ready("b", 1);

        Assert.Equal(
        [
            "a groupState 1 Line [a:RC b:-C] nearby=0 hold=none",
            "b groupState 1 Line [a:RC b:-C] nearby=0 hold=none",
        ], h.Describe(first));
        Assert.Equal(["a release 1 Line", "b release 1 Line"], h.Describe(second));
    }

    [Fact]
    public void ThirdLanguage_JoiningMakesHashIrrelevant_AndMergesTheSplitGroups()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 1, language: "en", hash: "x");
        h.PlaceInDialogue("b", 1, language: "en", hash: "y");

        h.Location("c", 0);
        h.Enter("c", language: "fr");
        var outputs = h.Line("c", 1, hash: "z");

        Assert.Equal(
        [
            "a groupState 1 Line [a:-C b:-C c:-C] nearby=0 hold=none",
            "b groupState 1 Line [a:-C b:-C c:-C] nearby=0 hold=none",
            "c groupState 1 Line [a:-C b:-C c:-C] nearby=0 hold=none",
        ], h.Describe(outputs));
    }

    [Fact]
    public void ChoiceAndLine_OnTheSameLineIndex_AreSeparateGroups()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 4, kind: LineKind.Line);
        h.PlaceInDialogue("b", 4, kind: LineKind.Choice);

        var lineReady = h.Ready("a", 4);
        var choiceReady = h.Ready("b", 4, LineKind.Choice);

        Assert.Equal(["a release 4 Line", "b groupState 4 Choice [b:-C] nearby=0 hold=none"], h.Describe(lineReady));
        Assert.Equal(["b release 4 Choice"], h.Describe(choiceReady));
    }

    [Theory]
    [InlineData(2u, 100u, 0u)]
    [InlineData(1u, 101u, 0u)]
    [InlineData(1u, 100u, 1u)]
    public void OtherWorldTerritoryOrInstance_IsNeverInTheSameGroup(uint world, uint territory, uint instance)
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1, world: world, territory: territory, instance: instance);

        var outputs = h.Ready("a", 1);

        Assert.Equal(["a release 1 Line"], h.Describe(outputs));
    }

    [Fact]
    public void OtherNpcOrEvent_IsNeverInTheSameGroup()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1, npc: "npc:2");
        h.PlaceInDialogue("c", 1, eventKey: "event:2");

        var outputs = h.Ready("a", 1);

        Assert.Equal(["a release 1 Line"], h.Describe(outputs));
    }

    [Fact]
    public void ContinueWithoutWaiting_FromNonReadyMember_AnswersNotReadyAndChangesNothing()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);
        h.Ready("b", 1);

        var notReady = h.Continue("a", 1);
        var staleLine = h.Continue("b", 0);
        var completing = h.Ready("a", 1);

        Assert.Equal(["a error NotReady Line"], h.Describe(notReady));
        Assert.Equal(["b error NotReady Line"], h.Describe(staleLine));
        Assert.Equal(["a release 1 Line", "b release 1 Line"], h.Describe(completing));
    }

    [Fact]
    public void RepeatedIdenticalMessages_AreNoOps_AndKeepReady()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 2);
        h.PlaceInDialogue("b", 2);
        h.Ready("a", 2);

        var repeats = new[]
        {
            h.Location("a", 0),
            h.Enter("a"),
            h.Line("a", 2),
            h.Ready("a", 2),
        };
        var completing = h.Ready("b", 2);

        Assert.All(repeats, Assert.Empty);
        Assert.Equal(["a release 2 Line", "b release 2 Line"], h.Describe(completing));
    }

    [Fact]
    public void NewLine_ClearsReady()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 2);
        h.PlaceInDialogue("b", 2);
        h.PlaceInDialogue("c", 3);
        h.Ready("a", 2);
        h.Line("a", 3);

        var outputs = h.Ready("c", 3);

        Assert.Equal(
        [
            "a groupState 3 Line [a:-C c:RC] nearby=0 hold=none",
            "c groupState 3 Line [a:-C c:RC] nearby=0 hold=none",
        ], h.Describe(outputs));
    }

    [Fact]
    public void DialogueEnterOfAnotherDialogue_ClearsReadyAndLeavesTheGroup()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 2);
        h.PlaceInDialogue("b", 2);
        h.Ready("a", 2);

        var enter = h.Enter("a", eventKey: "event:2");
        var back = h.Enter("a");
        var line = h.Line("a", 2);

        Assert.Equal(["b groupState 2 Line [b:-C] nearby=0 hold=none"], h.Describe(enter));
        Assert.Equal(["b groupState 2 Line [b:-C] nearby=0 hold=none"], h.Describe(back));
        Assert.Equal(
        [
            "a groupState 2 Line [a:-C b:-C] nearby=0 hold=none",
            "b groupState 2 Line [a:-C b:-C] nearby=0 hold=none",
        ], h.Describe(line));
    }

    [Fact]
    public void Leave_ReevaluatesTheGroupItLeft()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);
        h.Ready("a", 1);

        var outputs = h.Send("b", new LeaveMessage());

        Assert.Equal(["a members [a:a:C]", "a release 1 Line"], h.Describe(outputs));
    }

    [Fact]
    public void DialogueExit_ReevaluatesTheGroupItLeft()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);
        h.Ready("a", 1);

        var outputs = h.Send("b", new DialogueExitMessage());

        Assert.Equal(["a release 1 Line"], h.Describe(outputs));
    }

    [Fact]
    public void Outputs_AreAlsoEnqueuedToTheClients_InTheSameOrder()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);
        h.Client("a").Received.Clear();
        h.Client("b").Received.Clear();

        var outputs = h.Ready("a", 1);

        Assert.Equal(outputs.Where(o => o.MemberId == h.Id("a")).Select(o => o.Message), h.Client("a").Received);
        Assert.Equal(outputs.Where(o => o.MemberId == h.Id("b")).Select(o => o.Message), h.Client("b").Received);
        Assert.Equal(2, outputs.Count);
    }
}
