using Echosync.Core.Presentation;
using Echosync.Core.Sync;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Presentation;

public class MemberListViewTests
{
    private static SyncClientState Joined(string ownId, params MemberInfo[] members) =>
        SyncClientState.Initial with { Status = SyncConnectionStatus.Joined, MemberId = ownId, Members = members };

    [Fact]
    public void Rows_OwnFirst_ThenNameIgnoringCase_ThenMemberId_WithMarkersAndStates()
    {
        var state = Joined(
            "m-9",
            new MemberInfo("m-3", "bob", true),
            new MemberInfo("m-1", "Bob", false),
            new MemberInfo("m-9", "Zed", true),
            new MemberInfo("m-2", "", true),
            new MemberInfo("m-4", "alice", true));

        var model = MemberListView.Build(state);

        MemberRow[] expected =
        [
            new("m-9", UiText.Plain("Zed"), UiText.Key("(you)"), true, UiText.Key("Connected")),
            new("m-2", UiText.Key("Anonymous"), null, true, UiText.Key("Connected")),
            new("m-4", UiText.Plain("alice"), null, true, UiText.Key("Connected")),
            new("m-1", UiText.Plain("Bob"), null, false, UiText.Key("Disconnected")),
            new("m-3", UiText.Plain("bob"), null, true, UiText.Key("Connected")),
        ];
        Assert.Equal(expected, model.Rows);
        Assert.Null(model.More);
    }

    [Fact]
    public void WhitespaceName_IsAnonymous()
    {
        var model = MemberListView.Build(Joined("m-1", new MemberInfo("m-2", "   ", true)));

        Assert.Equal(UiText.Key("Anonymous"), model.Rows.Single().Name);
    }

    [Fact]
    public void NoOwnMemberId_NoMarker()
    {
        var state = SyncClientState.Initial with { Members = [new MemberInfo("m-1", "Ann", true)] };

        var model = MemberListView.Build(state);

        Assert.Null(model.Rows.Single().Marker);
    }

    [Fact]
    public void TwentyFourMembers_NoMoreLine()
    {
        var members = Enumerable.Range(0, 24).Select(i => new MemberInfo($"m-{i:00}", $"N{i:00}", true)).ToArray();

        var model = MemberListView.Build(Joined("m-00", members));

        Assert.Equal(24, model.Rows.Count);
        Assert.Null(model.More);
    }

    [Fact]
    public void TwentySixMembers_TwentyFourRowsAndMoreTwo_OwnRowKept()
    {
        var members = Enumerable.Range(0, 26).Select(i => new MemberInfo($"m-{i:00}", $"N{i:00}", true)).ToArray();

        var model = MemberListView.Build(Joined("m-25", members));

        Assert.Equal(24, model.Rows.Count);
        Assert.Equal("m-25", model.Rows[0].MemberId);
        Assert.Equal("m-22", model.Rows[^1].MemberId);
        Assert.Equal(UiText.Key("+{0} more", UiText.Plain("2")), model.More);
    }
}
