using Echosync.Data.Protocol;
using Echosync.Server.Sync;

namespace Echosync.Server.Tests.Sync;

public class SyncOthersTests
{
    private readonly SyncTestHarness h = new();

    private OtherParticipantInfo Other(string alias, int? lineIndex, bool released = false, bool connected = true) =>
        new(h.Id(alias), alias, connected, released, lineIndex);

    private List<OtherParticipantInfo> Sorted(params OtherParticipantInfo[] others) =>
        others.OrderBy(o => o.MemberId, StringComparer.Ordinal).ToList();

    private GroupStateMessage LastGroupState(string alias) =>
        h.Client(alias).Received.OfType<GroupStateMessage>().Last();

    private static GroupStateMessage SingleGroupStateFor(IEnumerable<OutboundMessage> outputs, string memberId) =>
        Assert.IsType<GroupStateMessage>(Assert.Single(outputs, o => o.MemberId == memberId && o.Message is GroupStateMessage).Message);

    [Fact]
    public void MemberBehindOnALowerLine_IsListedWithItsOwnLine()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 3);
        h.PlaceInDialogue("b", 3);
        h.PlaceInDialogue("c", 1);

        Assert.Equal([Other("c", 1)], LastGroupState("a").Others);
        Assert.Equal([Other("c", 1)], LastGroupState("b").Others);
    }

    [Fact]
    public void MemberAheadOnAHigherLine_IsListedWithItsOwnLine()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 2);
        h.PlaceInDialogue("b", 5);

        Assert.Equal([Other("b", 5)], LastGroupState("a").Others);
        Assert.Equal([Other("a", 2)], LastGroupState("b").Others);
    }

    [Fact]
    public void MemberInTheDialogueWithoutALine_IsListedWithoutLineIndex()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 0);
        h.Location("b", 50);

        var outputs = h.Enter("b");

        Assert.Equal([Other("b", null)], SingleGroupStateFor(outputs, h.Id("a")).Others);
    }

    [Fact]
    public void ReleasedMembers_AreListedAsReleasedOnTheirPosition()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 2);
        h.PlaceInDialogue("b", 2);
        h.PlaceInDialogue("c", 2);
        h.Ready("a", 2);
        h.Ready("b", 2);

        var outputs = h.Continue("a", 2);

        Assert.Equal(
            Sorted(Other("a", 2, released: true), Other("b", 2, released: true)),
            SingleGroupStateFor(outputs, h.Id("c")).Others);
    }

    [Fact]
    public void MemberWithTheSkipPromptOpen_StaysInItsLineGroup_AndTheSkipStateListsNoOthers()
    {
        Assert.True(h.Join("a", skip: CutsceneSkipMode.Synced).Succeeded);
        h.JoinAll("b", "c");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 5);
        h.PlaceInDialogue("c", 7, npc: "npc:2");

        h.SkipPrompt("b");
        var skipState = h.Client("b").Received.OfType<GroupStateMessage>().Last(g => g.Kind == LineKind.Skip);
        var lineState = h.Client("b").Received.OfType<GroupStateMessage>().Last(g => g.Kind == LineKind.Line);

        Assert.Equal([h.Id("a"), h.Id("b")], lineState.Members.Select(m => m.MemberId));
        Assert.Equal([h.Id("b")], skipState.Members.Select(m => m.MemberId));
        Assert.Equal([], skipState.Others!);
    }

    [Fact]
    public void MembersOfAnotherNpcEventOrArea_AndUnlocatedMembers_AreNotListed()
    {
        h.JoinAll("a", "b", "c", "d", "e");
        h.PlaceInDialogue("a", 3);
        h.PlaceInDialogue("b", 1, npc: "npc:2");
        h.PlaceInDialogue("c", 1, eventKey: "event:2");
        h.PlaceInDialogue("d", 1, instance: 2);
        h.Enter("e");
        h.Line("e", 1);

        Assert.Equal(new List<OtherParticipantInfo>(), LastGroupState("a").Others);
        Assert.Equal(new List<OtherParticipantInfo>(), LastGroupState("e").Others);
    }

    [Fact]
    public void DisconnectedOther_IsListedAsNotConnected_AndTheResumedMemberGetsTheOthers()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 3);
        h.PlaceInDialogue("b", 1);

        var disconnect = h.Engine.Disconnect(h.Client("b"));
        var resume = h.Join("b", resumeToken: h.Token("b"));

        Assert.Equal([Other("b", 1, connected: false)], SingleGroupStateFor(disconnect, h.Id("a")).Others);
        Assert.True(resume.Resumed);
        Assert.Equal([Other("b", 1)], SingleGroupStateFor(resume.Outputs, h.Id("a")).Others);
        Assert.Equal([Other("a", 3)], SingleGroupStateFor(resume.Outputs, h.Id("b")).Others);
    }

    [Fact]
    public void OthersLineChange_ResendsTheGroupState()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 3);
        h.PlaceInDialogue("b", 1);

        var outputs = h.Line("b", 2);

        Assert.Equal(
        [
            "a groupState 3 Line [a:-C] nearby=0 hold=none",
            "b groupState 2 Line [b:-C] nearby=0 hold=none",
        ], h.Describe(outputs));
        Assert.Equal([Other("b", 2)], SingleGroupStateFor(outputs, h.Id("a")).Others);
    }

    [Fact]
    public void OtherMovingBetweenTwoGroupsNotTheReceivers_ResendsOnce()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 1);
        h.PlaceInDialogue("c", 2);

        var outputs = h.Line("b", 2);

        Assert.Equal(Sorted(Other("b", 2), Other("c", 2)), SingleGroupStateFor(outputs, h.Id("a")).Others);
    }

    [Fact]
    public void LocationUpdateInsideTheSameArea_SendsNothing()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 3);
        h.PlaceInDialogue("b", 1);

        var outputs = h.Location("b", 9, y: 2, z: 3);

        Assert.Empty(outputs);
    }

    [Fact]
    public void ChangeThatLeavesTheOthersListUnchanged_DoesNotResendToTheReceiver()
    {
        h.JoinAll("a", "b", "c");
        h.PlaceInDialogue("a", 5);
        h.PlaceInDialogue("b", 1);
        h.PlaceInDialogue("c", 1);

        var ready = h.Ready("b", 1);
        var identical = h.Line("c", 1);

        Assert.Equal(
        [
            "b groupState 1 Line [b:RC c:-C] nearby=0 hold=none",
            "c groupState 1 Line [b:RC c:-C] nearby=0 hold=none",
        ], h.Describe(ready));
        Assert.Empty(identical);
    }
}
