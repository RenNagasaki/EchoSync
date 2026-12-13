using Echosync.Data.Protocol;
using Echosync.Server.Sync;

namespace Echosync.Server.Tests.Sync;

public class SyncConnectionTests
{
    private readonly SyncTestHarness h = new();

    [Fact]
    public void Disconnect_KeepsMemberAsNotConnectedInItsGroup_ForAnyClockAdvance()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);

        var disconnect = h.Engine.Disconnect(h.Client("b"));
        h.Clock.Advance(TimeSpan.FromDays(2));
        var tick = h.Tick();
        var aReady = h.Ready("a", 1);
        var aContinue = h.Continue("a", 1);

        Assert.Equal(
        [
            "a members [a:a:C b:b:D]",
            "a groupState 1 Line [a:-C b:-D] nearby=0 hold=none",
        ], h.Describe(disconnect));
        Assert.Empty(tick);
        Assert.Equal(["a groupState 1 Line [a:RC b:-D] nearby=0 hold=none"], h.Describe(aReady));
        Assert.Equal(["a release 1 Line"], h.Describe(aContinue));
        Assert.Equal(2, h.Engine.GetChannels().Single().MemberCount);
    }

    [Fact]
    public void Resume_RestoresTheMember_AndResendsThePendingRelease()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);
        h.Ready("b", 1);
        var bId = h.Id("b");
        h.Engine.Disconnect(h.Client("b"));
        var aReady = h.Ready("a", 1);

        var resume = h.Join("b", resumeToken: h.Token("b"));

        Assert.Equal(["a release 1 Line"], h.Describe(aReady));
        Assert.True(resume.Resumed);
        Assert.Equal(bId, resume.MemberId);
        Assert.Null(resume.ReplacedClient);
        Assert.Equal(
        [
            "b joined room b resumed=True skip=Free",
            "a members [a:a:C b:b:C]",
            "b members [a:a:C b:b:C]",
            "b release 1 Line",
        ], h.Describe(resume.Outputs));
    }

    [Fact]
    public void Resume_ResendsTheCurrentGroupState()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);
        h.Ready("b", 1);
        h.Engine.Disconnect(h.Client("b"));

        var resume = h.Join("b", resumeToken: h.Token("b"));
        var resentState = new[] { h.Location("b", 0), h.Enter("b"), h.Line("b", 1), h.Ready("b", 1) };

        Assert.Equal(
        [
            "b joined room b resumed=True skip=Free",
            "a members [a:a:C b:b:C]",
            "b members [a:a:C b:b:C]",
            "a groupState 1 Line [a:-C b:RC] nearby=0 hold=none",
            "b groupState 1 Line [a:-C b:RC] nearby=0 hold=none",
        ], h.Describe(resume.Outputs));
        Assert.All(resentState, Assert.Empty);
    }

    [Fact]
    public void Resume_WhileTheOldConnectionIsOpen_ReplacesItWithoutDisconnectPhase()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);
        var oldClient = h.Client("b");

        var resume = h.Join("b", resumeToken: h.Token("b"));
        var fromOldClient = h.Engine.Handle(oldClient, new ReadyMessage(1, LineKind.Line));
        var oldDisconnect = h.Engine.Disconnect(oldClient);

        Assert.Same(oldClient, resume.ReplacedClient);
        Assert.Equal(
        [
            "b joined room b resumed=True skip=Free",
            "a members [a:a:C b:b:C]",
            "b members [a:a:C b:b:C]",
            "b groupState 1 Line [a:-C b:-C] nearby=0 hold=none",
        ], h.Describe(resume.Outputs));
        Assert.Empty(fromOldClient);
        Assert.Empty(oldDisconnect);
        Assert.Equal(2, h.Engine.GetChannels().Single().ConnectedCount);
    }

    [Fact]
    public void ChannelWithoutConnectedMembers_IsRemovedAfter120Seconds()
    {
        h.JoinAll("a", "b");
        h.Engine.Disconnect(h.Client("a"));
        h.Clock.Advance(TimeSpan.FromSeconds(60));
        h.Engine.Disconnect(h.Client("b"));
        var oldToken = h.Token("b");

        h.Clock.Advance(TimeSpan.FromMilliseconds(119_999));
        h.Tick();
        var beforeRemoval = h.Engine.GetChannels();
        h.Clock.Advance(TimeSpan.FromMilliseconds(1));
        var removalTick = h.Tick();
        var afterRemoval = h.Engine.GetChannels();
        var rejoin = h.Join("b2", resumeToken: oldToken);

        Assert.Equal(("room", 2, 0), beforeRemoval.Select(c => (c.Name, c.MemberCount, c.ConnectedCount)).Single());
        Assert.Empty(removalTick);
        Assert.Empty(afterRemoval);
        Assert.False(rejoin.Resumed);
        Assert.Equal(["b2 joined room b2 resumed=False skip=Free", "b2 members [b2:b2:C]"], h.Describe(rejoin.Outputs));
    }

    [Fact]
    public void EmptyChannelRemovalDelay_ComesFromTheOptions()
    {
        var shortened = new SyncTestHarness(new SyncEngineOptions { EmptyChannelRemovalDelay = TimeSpan.FromSeconds(10) });
        shortened.JoinAll("a");
        shortened.Engine.Disconnect(shortened.Client("a"));

        shortened.Clock.Advance(TimeSpan.FromMilliseconds(9_999));
        shortened.Tick();
        var beforeRemoval = shortened.Engine.GetChannels().Count;
        shortened.Clock.Advance(TimeSpan.FromMilliseconds(1));
        shortened.Tick();

        Assert.Equal(1, beforeRemoval);
        Assert.Empty(shortened.Engine.GetChannels());
    }

    [Fact]
    public void ReconnectWithinTheDelay_KeepsTheChannel()
    {
        h.JoinAll("a");
        h.Engine.Disconnect(h.Client("a"));
        h.Clock.Advance(TimeSpan.FromSeconds(100));
        h.Join("a", resumeToken: h.Token("a"));
        h.Engine.Disconnect(h.Client("a"));

        h.Clock.Advance(TimeSpan.FromSeconds(100));
        h.Tick();

        Assert.Equal(("room", 1, 0), h.Engine.GetChannels().Select(c => (c.Name, c.MemberCount, c.ConnectedCount)).Single());
    }

    [Fact]
    public void ChannelLeftByEveryone_IsRemovedAfter120Seconds()
    {
        h.JoinAll("a");
        h.Send("a", new LeaveMessage());

        h.Clock.Advance(TimeSpan.FromSeconds(119));
        h.Tick();
        var beforeRemoval = h.Engine.GetChannels().Count;
        h.Clock.Advance(TimeSpan.FromSeconds(1));
        h.Tick();

        Assert.Equal(1, beforeRemoval);
        Assert.Empty(h.Engine.GetChannels());
    }

    [Fact]
    public void MessagesFromALeftClient_AreIgnored()
    {
        h.JoinAll("a", "b");
        var leftClient = h.Client("b");
        h.Send("b", new LeaveMessage());

        var outputs = h.Engine.Handle(leftClient, new LocationMessage(1, 100, 0, 0, 0, 0));

        Assert.Empty(outputs);
        Assert.Equal(1, h.Engine.GetChannels().Single().MemberCount);
    }
}
