using Echosync.Data.Protocol;

namespace Echosync.Server.Tests.Sync;

public class SyncStartHoldTests
{
    private readonly SyncTestHarness h = new();

    [Fact]
    public void StartHold_WaitsForNearbyIdleMember_AndReleasesWhenTheWindowElapses()
    {
        h.JoinAll("a", "b");
        h.Location("b", 3);
        h.PlaceInDialogue("a", 0);

        var ready = h.Ready("a", 0);
        h.Clock.Advance(TimeSpan.FromMilliseconds(4999));
        var beforeEnd = h.Tick();
        h.Clock.Advance(TimeSpan.FromMilliseconds(1));
        var atEnd = h.Tick();

        Assert.Equal(["a groupState 0 Line [a:RC] nearby=1 hold=5000"], h.Describe(ready));
        Assert.Empty(beforeEnd);
        Assert.Equal(["a release 0 Line"], h.Describe(atEnd));
    }

    [Theory]
    [InlineData(10f, 0f, 0f, true)]
    [InlineData(6f, 8f, 0f, true)]
    [InlineData(0f, 0f, 10f, true)]
    [InlineData(10.01f, 0f, 0f, false)]
    [InlineData(0f, 8f, 6.01f, false)]
    public void ProximityRange_IsTenYalmsEuclidean_Inclusive(float x, float y, float z, bool nearby)
    {
        h.JoinAll("a", "b");
        h.Location("b", x, y, z);
        h.PlaceInDialogue("a", 0);

        var outputs = h.Ready("a", 0);

        Assert.Equal(
            nearby ? ["a groupState 0 Line [a:RC] nearby=1 hold=5000"] : ["a release 0 Line"],
            h.Describe(outputs));
    }

    [Fact]
    public void StartHold_EndsWithRelease_WhenTheNearbyMemberLeavesRange()
    {
        h.JoinAll("a", "b");
        h.Location("b", 5);
        h.PlaceInDialogue("a", 0);
        h.Ready("a", 0);

        var inRange = h.Location("b", 9);
        var outOfRange = h.Location("b", 10.5f);

        Assert.Empty(inRange);
        Assert.Equal(["a release 0 Line"], h.Describe(outOfRange));
    }

    [Fact]
    public void StartHold_EndsWithRelease_WhenTheNearbyLocationIsOlderThanFiveSeconds()
    {
        h.JoinAll("a", "b");
        h.Location("b", 1);
        h.Clock.Advance(TimeSpan.FromSeconds(2));
        h.PlaceInDialogue("a", 0);

        var ready = h.Ready("a", 0);
        h.Clock.Advance(TimeSpan.FromSeconds(3));
        var exactlyFiveSecondsOld = h.Tick();
        h.Clock.Advance(TimeSpan.FromMilliseconds(1));
        var stale = h.Tick();

        Assert.Equal(["a groupState 0 Line [a:RC] nearby=1 hold=7000"], h.Describe(ready));
        Assert.Empty(exactlyFiveSecondsOld);
        Assert.Equal(["a release 0 Line"], h.Describe(stale));
    }

    [Fact]
    public void StartHold_EndsWithoutRelease_WhenTheNearbyMemberJoinsTheGroup_WhichThenWaitsForIt()
    {
        h.JoinAll("a", "b");
        h.Location("b", 1);
        h.PlaceInDialogue("a", 0);

        var ready = h.Ready("a", 0);
        var bEnters = h.Enter("b");
        var bJoins = h.Line("b", 0);
        h.Clock.Advance(TimeSpan.FromSeconds(30));
        var tick = h.Tick();
        var bReady = h.Ready("b", 0);

        Assert.Equal(["a groupState 0 Line [a:RC] nearby=1 hold=5000"], h.Describe(ready));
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
    public void StartHold_NearbyMembersDialogueEnterOfTheSameDialogue_KeepsTheHoldUntilTheWindowElapses()
    {
        h.JoinAll("a", "b");
        h.Location("b", 1);
        h.PlaceInDialogue("a", 0);
        h.Ready("a", 0);

        var bEnters = h.Enter("b");
        h.Clock.Advance(TimeSpan.FromMilliseconds(4999));
        h.Location("b", 1);
        var beforeEnd = h.Tick();
        h.Clock.Advance(TimeSpan.FromMilliseconds(1));
        var atEnd = h.Tick();

        Assert.Equal(["a groupState 0 Line [a:RC] nearby=1 hold=5000"], h.Describe(bEnters));
        Assert.Empty(beforeEnd);
        Assert.Equal(["a release 0 Line"], h.Describe(atEnd));
    }

    [Theory]
    [InlineData("npc:2", "event:1")]
    [InlineData("npc:1", "event:2")]
    public void StartHold_NearbyMemberEnteringAnotherDialogue_EndsTheHoldWithRelease(string npc, string eventKey)
    {
        h.JoinAll("a", "b");
        h.Location("b", 1);
        h.PlaceInDialogue("a", 0);
        h.Ready("a", 0);

        var bEnters = h.Enter("b", npc, eventKey);

        Assert.Equal(["a release 0 Line"], h.Describe(bEnters));
    }

    [Fact]
    public void StartHold_NearbyMemberInTheSameDialogueOnALaterLine_IsNotNearby()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("b", 3, x: 1);
        h.PlaceInDialogue("a", 0);

        var outputs = h.Ready("a", 0);

        Assert.Equal(["a release 0 Line", "b groupState 3 Line [b:-C] nearby=0 hold=none"], h.Describe(outputs));
    }

    [Fact]
    public void NoStartHold_ForAChoiceAtLineIndexZero()
    {
        h.JoinAll("a", "b");
        h.Location("b", 1);
        h.PlaceInDialogue("a", 0, kind: LineKind.Choice);

        var outputs = h.Ready("a", 0, LineKind.Choice);

        Assert.Equal(["a release 0 Choice"], h.Describe(outputs));
    }

    [Fact]
    public void NoStartHold_ForASkipGroupOfOne_NextToAnIdleMember()
    {
        Assert.True(h.Join("a", skip: CutsceneSkipMode.Synced).Succeeded);
        Assert.True(h.Join("b").Succeeded);
        h.Location("b", 1);
        h.PlaceInDialogue("a", 0);
        h.SkipPrompt("a");

        var outputs = h.Ready("a", 0, LineKind.Skip);

        Assert.Equal(["a release 0 Skip", "a groupState 0 Skip [] nearby=0 hold=none"], h.Describe(outputs));
    }

    [Fact]
    public void StartHold_NearbyMemberWatchingACutsceneWithoutALine_IsNotNearby()
    {
        h.JoinAll("a", "b");
        h.Location("b", 1);
        h.Enter("b");
        h.Cutscene("b");
        h.PlaceInDialogue("a", 0);

        var outputs = h.Ready("a", 0);

        Assert.Equal(["a release 0 Line"], h.Releases(outputs));
        Assert.DoesNotContain(outputs, o => o.Message is GroupStateMessage { HoldUntil: not null });
    }

    [Fact]
    public void NoStartHold_OnLineIndexAboveZero()
    {
        h.JoinAll("a", "b");
        h.Location("b", 1);
        h.PlaceInDialogue("a", 1);

        var outputs = h.Ready("a", 1);

        Assert.Equal(["a release 1 Line"], h.Describe(outputs));
    }

    [Theory]
    [InlineData(2u, 100u, 0u)]
    [InlineData(1u, 101u, 0u)]
    [InlineData(1u, 100u, 1u)]
    public void OtherWorldTerritoryOrInstance_IsNeverNearby(uint world, uint territory, uint instance)
    {
        h.JoinAll("a", "b");
        h.Location("b", 0, world: world, territory: territory, instance: instance);
        h.PlaceInDialogue("a", 0);

        var outputs = h.Ready("a", 0);

        Assert.Equal(["a release 0 Line"], h.Describe(outputs));
    }

    [Fact]
    public void MemberInAnotherDialogue_IsNotNearby()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("b", 4, npc: "npc:9", eventKey: "event:9");
        h.PlaceInDialogue("a", 0);

        var outputs = h.Ready("a", 0);

        Assert.Equal(["a release 0 Line"], h.Describe(outputs));
    }

    [Fact]
    public void MemberWithoutLocation_IsNotNearby()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 0);

        var outputs = h.Ready("a", 0);

        Assert.Equal(["a release 0 Line"], h.Describe(outputs));
    }

    [Fact]
    public void StartHold_IsMeasuredAroundTheRequestersLastLocation()
    {
        h.JoinAll("a", "b");
        h.Location("b", 25);
        h.PlaceInDialogue("a", 0, x: 0);
        h.Location("a", 20);

        var outputs = h.Ready("a", 0);

        Assert.Equal(["a groupState 0 Line [a:RC] nearby=1 hold=5000"], h.Describe(outputs));
    }

    [Fact]
    public void ContinueWithoutWaiting_DuringStartHold_ReleasesAtOnce()
    {
        h.JoinAll("a", "b");
        h.Location("b", 1);
        h.PlaceInDialogue("a", 0);
        h.Ready("a", 0);

        var outputs = h.Continue("a", 0, LineKind.Line);

        Assert.Equal(["a release 0 Line"], h.Describe(outputs));
    }
}
