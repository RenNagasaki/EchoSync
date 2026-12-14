using Echosync.Data.Protocol;

namespace Echosync.Server.Tests.Sync;

public class SyncLineKeyTests
{
    private readonly SyncTestHarness h = new();

    [Fact]
    public void SameLineKey_OnDifferentLineIndexes_FormsOneGroup_AndEachMemberGetsItsOwnIndex()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 3, lineKey: "K");
        h.PlaceInDialogue("b", 5, lineKey: "K");

        var first = h.Ready("a", 3);
        var second = h.Ready("b", 5);

        Assert.Equal(
        [
            "a groupState 3 Line [a:RC b:-C] nearby=0 hold=none",
            "b groupState 5 Line [a:RC b:-C] nearby=0 hold=none",
        ], h.Describe(first));
        Assert.Equal(["a release 3 Line", "b release 5 Line"], h.Describe(second));
    }

    [Fact]
    public void SameLineIndex_DifferentLineKeys_FormTwoGroups()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 3, lineKey: "K1");
        h.PlaceInDialogue("b", 3, lineKey: "K2");

        var outputs = h.Ready("a", 3);

        Assert.Equal(["a release 3 Line", "b groupState 3 Line [b:-C] nearby=0 hold=none"], h.Describe(outputs));
    }

    [Fact]
    public void MixedKeyPresence_KeyGroupOnOneIndex_JoinsTheIndexGroup()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 3);
        h.PlaceInDialogue("b", 3, lineKey: "K");

        var first = h.Ready("a", 3);
        var second = h.Ready("b", 3);

        Assert.Equal(
        [
            "a groupState 3 Line [a:RC b:-C] nearby=0 hold=none",
            "b groupState 3 Line [a:RC b:-C] nearby=0 hold=none",
        ], h.Describe(first));
        Assert.Equal(["a release 3 Line", "b release 3 Line"], h.Describe(second));
    }

    [Fact]
    public void MixedKeyPresence_KeyGroupSpanningTwoIndexes_StaysApartFromTheIndexGroup()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 3);
        h.PlaceInDialogue("b", 3, lineKey: "K");
        h.PlaceInDialogue("c", 4, lineKey: "K");

        var aReady = h.Ready("a", 3);
        var bReady = h.Ready("b", 3);

        Assert.Equal(
        [
            "a release 3 Line",
            "b groupState 3 Line [b:-C c:-C] nearby=0 hold=none",
            "c groupState 4 Line [b:-C c:-C] nearby=0 hold=none",
        ], h.Describe(aReady));
        Assert.Equal(
        [
            "b groupState 3 Line [b:RC c:-C] nearby=0 hold=none",
            "c groupState 4 Line [b:RC c:-C] nearby=0 hold=none",
        ], h.Describe(bReady));
    }

    [Fact]
    public void MixedKeyPresence_SameKeyMemberInAnotherInstance_StaysInItsOwnGroup()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 3, instance: 0);
        h.PlaceInDialogue("b", 3, instance: 0, lineKey: "K");
        h.PlaceInDialogue("c", 5, instance: 1, lineKey: "K");

        var aReady = h.Ready("a", 3);
        var bReady = h.Ready("b", 3);
        var cReady = h.Ready("c", 5);

        Assert.Equal(
        [
            "a groupState 3 Line [a:RC b:-C] nearby=0 hold=none",
            "b groupState 3 Line [a:RC b:-C] nearby=0 hold=none",
        ], h.Describe(aReady));
        Assert.Equal(["a release 3 Line", "b release 3 Line"], h.Describe(bReady));
        Assert.Equal(["c release 5 Line"], h.Describe(cReady));
    }

    [Fact]
    public void LineKeyGroup_IgnoresLanguageAndTextHash()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 2, language: "en", hash: "x", lineKey: "K");
        h.PlaceInDialogue("b", 3, language: "de", hash: "y", lineKey: "K");
        h.PlaceInDialogue("c", 2, language: "en", hash: "z", lineKey: "K");

        var first = new[] { h.Ready("a", 2), h.Ready("b", 3) };
        var last = h.Ready("c", 2);

        Assert.Empty(h.Releases(first.SelectMany(o => o)));
        Assert.Equal(["a release 2 Line", "b release 3 Line", "c release 2 Line"], h.Describe(last));
    }

    [Fact]
    public void IndexGroupLanguageCheck_CountsOnlyItsOwnMembers()
    {
        h.JoinAll("a", "b", "c", "d");
        h.PlaceInDialogue("a", 2, language: "en", hash: "x");
        h.PlaceInDialogue("b", 2, language: "en", hash: "y");
        h.PlaceInDialogue("c", 2, language: "de", hash: "z", lineKey: "K");
        h.PlaceInDialogue("d", 3, language: "de", hash: "z", lineKey: "K");

        var outputs = h.Ready("a", 2);

        Assert.Equal(
        [
            "a release 2 Line",
            "b groupState 2 Line [b:-C] nearby=0 hold=none",
            "c groupState 2 Line [c:-C d:-C] nearby=0 hold=none",
            "d groupState 3 Line [c:-C d:-C] nearby=0 hold=none",
        ], h.Describe(outputs));
    }

    [Fact]
    public void ReleasedMember_ReentersWithANewLineKey_AndAnIdenticalResendStaysANoOp()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 2, lineKey: "K1");
        h.PlaceInDialogue("b", 2, lineKey: "K1");
        h.PlaceInDialogue("c", 2, lineKey: "K1");
        h.Ready("a", 2);
        h.Ready("b", 2);
        h.Continue("a", 2);

        var identical = h.Line("b", 2, lineKey: "K1");
        var newKey = h.Line("a", 2, lineKey: "K2");
        var last = h.Ready("c", 2);

        Assert.Empty(identical);
        Assert.Equal(
        [
            "a groupState 2 Line [a:-C] nearby=0 hold=none",
            "c groupState 2 Line [c:-C] nearby=0 hold=none",
        ], h.Describe(newKey));
        Assert.Equal(["c release 2 Line", "a groupState 2 Line [a:-C] nearby=0 hold=none"], h.Describe(last));
    }

    [Fact]
    public void StartHold_AppliesToALineKeyMemberAtIndexZero()
    {
        h.JoinAll("a", "b");
        h.Location("b", 3);
        h.PlaceInDialogue("a", 0, lineKey: "K");

        var ready = h.Ready("a", 0);
        h.Clock.Advance(TimeSpan.FromSeconds(5));
        var atEnd = h.Tick();

        Assert.Equal(["a groupState 0 Line [a:RC] nearby=1 hold=5000"], h.Describe(ready));
        Assert.Equal(["a release 0 Line"], h.Describe(atEnd));
    }

    [Fact]
    public void StartHold_EndsWithoutRelease_WhenANewcomerReportsTheSameKeyAtIndexZero()
    {
        h.JoinAll("a", "b");
        h.Location("b", 1);
        h.PlaceInDialogue("a", 0, lineKey: "K");
        h.Ready("a", 0);

        var bEnters = h.Enter("b");
        var bJoins = h.Line("b", 0, lineKey: "K");
        h.Clock.Advance(TimeSpan.FromSeconds(30));
        var tick = h.Tick();
        var bReady = h.Ready("b", 0);

        Assert.Equal(["a groupState 0 Line [a:RC] nearby=1 hold=5000"], h.Describe(bEnters));
        Assert.Equal(
        [
            "a groupState 0 Line [a:RC b:-C] nearby=0 hold=none",
            "b groupState 0 Line [a:RC b:-C] nearby=0 hold=none",
        ], h.Describe(bJoins));
        Assert.Empty(tick);
        Assert.Equal(["a release 0 Line", "b release 0 Line"], h.Describe(bReady));
    }

    [Fact]
    public void Resume_InALineKeyGroupSpanningTwoIndexes_ResendsThePendingReleaseWithItsOwnIndex()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 3, lineKey: "K");
        h.PlaceInDialogue("b", 4, lineKey: "K");
        h.Ready("b", 4);
        h.Engine.Disconnect(h.Client("b"));
        var aReady = h.Ready("a", 3);

        var resume = h.Join("b", resumeToken: h.Token("b"));

        Assert.Equal(["a release 3 Line"], h.Describe(aReady));
        Assert.Equal(
        [
            "b joined room b resumed=True skip=Free",
            "a members [a:a:C b:b:C]",
            "b members [a:a:C b:b:C]",
            "b release 4 Line",
        ], h.Describe(resume.Outputs));
    }

    [Fact]
    public void Resume_InALineKeyGroupSpanningTwoIndexes_SendsTheGroupStateWithItsOwnIndex()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 3, lineKey: "K");
        h.PlaceInDialogue("b", 4, lineKey: "K");
        h.Ready("a", 3);
        h.Engine.Disconnect(h.Client("b"));

        var resume = h.Join("b", resumeToken: h.Token("b"));

        Assert.Equal(
        [
            "b joined room b resumed=True skip=Free",
            "a members [a:a:C b:b:C]",
            "b members [a:a:C b:b:C]",
            "a groupState 3 Line [a:RC b:-C] nearby=0 hold=none",
            "b groupState 4 Line [a:RC b:-C] nearby=0 hold=none",
        ], h.Describe(resume.Outputs));
    }
}
