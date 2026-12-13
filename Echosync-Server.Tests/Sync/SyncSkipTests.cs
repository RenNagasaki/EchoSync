using Echosync.Data.Protocol;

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

    [Fact]
    public void SyncedSkip_WaitsForAll_AndIgnoresNpcKeyAndLineIndex()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5, npc: "npc:1", kind: LineKind.Skip);
        h.PlaceInDialogue("b", 7, npc: "npc:2", kind: LineKind.Skip);

        var first = h.Ready("a", 5, LineKind.Skip);
        var second = h.Ready("b", 7, LineKind.Skip);

        Assert.Equal(
        [
            "a groupState 5 Skip [a:RC b:-C] nearby=0 hold=none",
            "b groupState 7 Skip [a:RC b:-C] nearby=0 hold=none",
        ], h.Describe(first));
        Assert.Equal(["a release 5 Skip", "b release 7 Skip"], h.Describe(second));
    }

    [Fact]
    public void SyncedSkip_AcceptsContinueWithoutWaiting()
    {
        JoinSynced("a", "b");
        h.PlaceInDialogue("a", 5, kind: LineKind.Skip);
        h.PlaceInDialogue("b", 7, kind: LineKind.Skip);
        h.Ready("a", 5, LineKind.Skip);

        var outputs = h.Continue("a", 5, LineKind.Skip);

        Assert.Equal(["a release 5 Skip", "b groupState 7 Skip [b:-C] nearby=0 hold=none"], h.Describe(outputs));
    }

    [Fact]
    public void SkipGroup_ExcludesMembersOnATalkLine_AndOtherEvents()
    {
        JoinSynced("a", "b", "c");
        h.PlaceInDialogue("a", 5, kind: LineKind.Skip);
        h.PlaceInDialogue("b", 5, kind: LineKind.Line);
        h.PlaceInDialogue("c", 5, eventKey: "event:2", kind: LineKind.Skip);

        var outputs = h.Ready("a", 5, LineKind.Skip);

        Assert.Equal(["a release 5 Skip"], h.Describe(outputs));
    }

    [Fact]
    public void FreeSkip_ReleasesTheSenderAtOnce_AndLeavesOthersUntouched()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 3);
        h.PlaceInDialogue("b", 3);

        var outputs = h.Ready("a", 3, LineKind.Skip);
        var lineReady = h.Ready("b", 3);

        Assert.Equal(["a release 3 Skip"], h.Describe(outputs));
        Assert.Equal(
        [
            "a groupState 3 Line [a:-C b:RC] nearby=0 hold=none",
            "b groupState 3 Line [a:-C b:RC] nearby=0 hold=none",
        ], h.Describe(lineReady));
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
