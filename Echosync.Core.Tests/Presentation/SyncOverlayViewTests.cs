using Echosync.Core.Presentation;
using Echosync.Core.Sync;
using Echosync.Core.Tests.Support;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Presentation;

public class SyncOverlayViewTests
{
    private const string Own = "m-own";

    private readonly TestClock clock = new();

    private SyncOverlayView View => new(clock);

    private static GroupSummary Group(
        IReadOnlyList<GroupMemberInfo> members,
        IReadOnlyList<OtherParticipantInfo>? others = null,
        DateTimeOffset? holdUntil = null,
        int nearby = 0) =>
        new(members.Count(m => m.Ready), members.Count, holdUntil, members, nearby, others ?? []);

    private static SyncClientState State(
        GroupSummary? group,
        int lineIndex = 3,
        LineKind kind = LineKind.Line,
        SyncConnectionStatus status = SyncConnectionStatus.Joined,
        bool holding = false) =>
        SyncClientState.Initial with
        {
            Status = status,
            MemberId = Own,
            Channel = "my-group_1",
            OwnGroup = group,
            Holding = holding,
            CurrentPosition = new LinePosition(lineIndex, kind),
        };

    private static GroupMemberInfo Me(bool ready = false) => new(Own, "Me", ready, true);

    [Fact]
    public void Hidden_WhenNotJoined()
    {
        var model = View.Build(State(Group([Me()]), status: SyncConnectionStatus.WaitingToReconnect));

        Assert.Equal(SyncOverlayModel.Hidden, model);
    }

    [Fact]
    public void Hidden_WhileJoining()
    {
        var model = View.Build(State(Group([Me()]), status: SyncConnectionStatus.Joining));

        Assert.False(model.Visible);
    }

    [Fact]
    public void Hidden_WithoutOwnGroup()
    {
        var model = View.Build(State(null));

        Assert.False(model.Visible);
    }

    [Fact]
    public void Hidden_WithoutPosition()
    {
        var model = View.Build(State(Group([Me()])) with { CurrentPosition = null });

        Assert.False(model.Visible);
    }

    [Theory]
    [InlineData(LineKind.Line)]
    [InlineData(LineKind.Choice)]
    public void Kind_IsTalk_ForLinesAndChoices(LineKind kind)
    {
        var model = View.Build(State(Group([Me()]), kind: kind));

        Assert.True(model.Visible);
        Assert.Equal(OverlayKind.Talk, model.Kind);
    }

    [Fact]
    public void Rows_ExactStates_OwnFirst_Anonymous_Disconnected()
    {
        var group = Group(
        [
            new("m-b", "Bob", true, true),
            new("m-a", "", false, true),
            Me(ready: true),
            new("m-c", "Carol", true, false),
        ]);

        var model = View.Build(State(group));

        OverlayRow[] expected =
        [
            new(Own, UiText.Plain("Me"), OverlayMemberState.Ready, true),
            new("m-a", UiText.Key("Anonymous"), OverlayMemberState.Waiting, false),
            new("m-b", UiText.Plain("Bob"), OverlayMemberState.Ready, false),
            new("m-c", UiText.Plain("Carol"), OverlayMemberState.Disconnected, false),
        ];
        Assert.Equal(expected, model.Rows);
        Assert.Equal(UiText.Key("{0}/{1} ready", UiText.Plain("3"), UiText.Plain("4")), model.ReadyCount);
        Assert.Null(model.More);
    }

    private static SyncClientState WithSkip(SyncClientState state, GroupSummary? skip, bool promptOpen,
        CutsceneSkipMode mode = CutsceneSkipMode.Synced, bool skipHeld = false) =>
        state with
        {
            Settings = new ChannelSettings(mode),
            SkipPromptOpen = promptOpen,
            SkipGroup = skip,
            SkipHold = skipHeld ? new LinePosition(3, LineKind.Skip) : null,
        };

    private static GroupSummary SkipVote() => Group(
    [
        Me(ready: true),
        new("m-s", "Sam", false, true),
        new("m-w", "Wendy", false, true),
    ]);

    [Fact]
    public void OwnPromptOpen_ShowsOnlyTheSkipVote_WithWaitingMembers_AndNoOthers()
    {
        var line = Group([Me(), new("m-b", "Bob", true, true)], [new OtherParticipantInfo("m-o", "Olga", true, false, 1)]);

        var model = View.Build(WithSkip(State(line), SkipVote(), promptOpen: true, skipHeld: true));

        Assert.Equal(OverlayKind.SkipPrompt, model.Kind);
        Assert.Equal(
            [(Own, OverlayMemberState.Ready), ("m-s", OverlayMemberState.Waiting), ("m-w", OverlayMemberState.Waiting)],
            model.Rows.Select(r => (r.MemberId, r.State)).ToList());
        Assert.Equal(UiText.Key("{0}/{1} ready", UiText.Plain("1"), UiText.Plain("3")), model.ReadyCount);
        Assert.Empty(model.OthersLines);
        Assert.Null(model.SkipHint);
        Assert.True(model.ContinueEnabled);
    }

    [Fact]
    public void OwnPromptOpen_BeforeTheSkipStateArrives_IsHidden()
    {
        var model = View.Build(WithSkip(State(Group([Me()])), null, promptOpen: true));

        Assert.False(model.Visible);
    }

    [Fact]
    public void SkipVoteListingTheMember_AddsTheHintWithTheSkipCount_ToTheTalkOverlay()
    {
        var model = View.Build(WithSkip(State(Group([Me(), new("m-b", "Bob", true, true)])), SkipVote(), promptOpen: false));

        Assert.Equal(OverlayKind.Talk, model.Kind);
        Assert.Equal(UiText.Key("{0}/{1} ready", UiText.Plain("1"), UiText.Plain("2")), model.ReadyCount);
        Assert.Equal(UiText.Key("Waiting for skip: {0}/{1}", UiText.Plain("1"), UiText.Plain("3")), model.SkipHint);
    }

    [Fact]
    public void NoSkipVote_NoHint()
    {
        var model = View.Build(WithSkip(State(Group([Me()])), null, promptOpen: false));

        Assert.Null(model.SkipHint);
    }

    [Fact]
    public void FreeChannel_WithThePromptOpen_ShowsTheTalkOverlayWithoutHint()
    {
        var model = View.Build(WithSkip(State(Group([Me()])), null, promptOpen: true, mode: CutsceneSkipMode.Free));

        Assert.Equal(OverlayKind.Talk, model.Kind);
        Assert.Null(model.SkipHint);
    }

    [Fact]
    public void NineMembers_OwnSortsLastByName_OwnFirst_EightRowsAndMoreOne()
    {
        var members = Enumerable.Range(0, 8).Select(i => new GroupMemberInfo($"m-{i}", $"A{i}", false, true)).ToList();
        members.Add(new GroupMemberInfo(Own, "Zzz", false, true));

        var model = View.Build(State(Group(members)));

        Assert.Equal(8, model.Rows.Count);
        Assert.Equal([Own, "m-0", "m-1", "m-2", "m-3", "m-4", "m-5", "m-6"], model.Rows.Select(r => r.MemberId).ToList());
        Assert.True(model.Rows[0].IsSelf);
        Assert.Equal(UiText.Key("+{0} more", UiText.Plain("1")), model.More);
    }

    [Fact]
    public void Others_SplitIntoBehindAheadElsewhere()
    {
        OtherParticipantInfo[] others =
        [
            new("o-1", "Lower", true, false, 1),
            new("o-2", "NoLine", true, false),
            new("o-3", "Higher", true, false, 5),
            new("o-4", "ReleasedSame", true, true, 3),
            new("o-5", "OtherGroupSame", false, false, 3),
            new("o-6", "", true, true, 2),
        ];

        var model = View.Build(State(Group([Me()], others), lineIndex: 3));

        Assert.Equal([UiText.Key("Anonymous"), UiText.Plain("Lower"), UiText.Plain("NoLine")], model.Behind);
        Assert.Equal([UiText.Plain("Higher"), UiText.Plain("ReleasedSame")], model.Ahead);
        Assert.Equal([UiText.Plain("OtherGroupSame")], model.Elsewhere);
        Assert.Equal(
            [
                UiText.Key("Behind: {0}", UiText.List([UiText.Key("Anonymous"), UiText.Plain("Lower"), UiText.Plain("NoLine")])),
                UiText.Key("Ahead: {0}", UiText.List([UiText.Plain("Higher"), UiText.Plain("ReleasedSame")])),
                UiText.Key("Elsewhere in this dialogue: {0}", UiText.List([UiText.Plain("OtherGroupSame")])),
            ],
            model.OthersLines);
    }

    [Fact]
    public void NoOthers_NoOthersLines()
    {
        var model = View.Build(State(Group([Me()])));

        Assert.Empty(model.OthersLines);
        Assert.Empty(model.Behind);
    }

    [Fact]
    public void StartHold_RemainingSecondsRoundedUp()
    {
        var group = Group([Me(ready: true)], holdUntil: clock.GetUtcNow().AddSeconds(4.2), nearby: 2);

        var model = View.Build(State(group, holding: true));

        Assert.Equal(UiText.Key("Waiting for {0} nearby players: {1} s", UiText.Plain("2"), UiText.Plain("5")), model.StartHold);
    }

    [Fact]
    public void StartHold_ClampedToFiveSeconds()
    {
        var group = Group([Me(ready: true)], holdUntil: clock.GetUtcNow().AddSeconds(12), nearby: 1);

        var model = View.Build(State(group, holding: true));

        Assert.Equal(UiText.Key("Waiting for {0} nearby players: {1} s", UiText.Plain("1"), UiText.Plain("5")), model.StartHold);
    }

    [Fact]
    public void StartHold_GoneAtAndAfterHoldUntil()
    {
        var group = Group([Me(ready: true)], holdUntil: clock.GetUtcNow().AddSeconds(1), nearby: 1);
        clock.Advance(TimeSpan.FromSeconds(1));

        var atDeadline = View.Build(State(group, holding: true));
        clock.Advance(TimeSpan.FromMilliseconds(1));
        var after = View.Build(State(group, holding: true));

        Assert.Null(atDeadline.StartHold);
        Assert.Null(after.StartHold);
    }

    [Fact]
    public void Continue_EnabledWhileHoldingWithNonReadyMember()
    {
        var model = View.Build(State(Group([Me(ready: true), new("m-b", "Bob", false, true)]), holding: true));

        Assert.True(model.ContinueEnabled);
    }

    [Fact]
    public void Continue_EnabledWhileHoldUntilSet_EvenWhenClientClockIsPastIt()
    {
        var group = Group([Me(ready: true)], holdUntil: clock.GetUtcNow().AddSeconds(-3), nearby: 1);

        var model = View.Build(State(group, holding: true));

        Assert.True(model.ContinueEnabled);
        Assert.Null(model.StartHold);
    }

    [Fact]
    public void Continue_DisabledWhenAllReadyAndNoHoldUntil()
    {
        var model = View.Build(State(Group([Me(ready: true), new("m-b", "Bob", true, true)]), holding: true));

        Assert.False(model.ContinueEnabled);
    }

    [Fact]
    public void Continue_DisabledWhenNotHolding()
    {
        var group = Group([Me(), new("m-b", "Bob", false, true)], holdUntil: clock.GetUtcNow().AddSeconds(3));

        var model = View.Build(State(group, holding: false));

        Assert.False(model.ContinueEnabled);
    }
}
