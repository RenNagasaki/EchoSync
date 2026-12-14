using Echosync.Core.Sync;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Sync;

public class SyncClientOwnGroupTests
{
    private static readonly GroupMemberInfo[] Members =
    [
        new("m-1", "Alice", true, true),
        new("m-2", "Bob", false, true),
    ];

    private static readonly OtherParticipantInfo[] Others =
    [
        new("m-3", "Carol", true, false, 0),
        new("m-4", "Dave", false, false),
        new("m-5", "Eve", true, true, 2),
    ];

    private static SyncClientHarness JoinedOnLine(int lines)
    {
        var h = new SyncClientHarness();
        h.ConnectAndJoin();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        for (var i = 0; i < lines; i++)
            h.ShowTalk($"text {i}");
        h.ClearSent();
        return h;
    }

    [Fact]
    public void GroupState_FillsNearbyCountAndOthers()
    {
        using var h = JoinedOnLine(lines: 2);

        h.Receive(new GroupStateMessage(1, LineKind.Line, Members, 4, 1765620000000, Others));

        var own = h.Client.State.OwnGroup;
        Assert.NotNull(own);
        Assert.Equal(4, own.NearbyCount);
        Assert.Equal(Others, own.Others);
        Assert.Equal(1, own.ReadyCount);
        Assert.Equal(2, own.Total);
    }

    [Fact]
    public void GroupStateWithoutOthers_GivesEmptyOthers()
    {
        using var h = JoinedOnLine(lines: 1);

        h.Receive(new GroupStateMessage(0, LineKind.Line, Members, 0));

        Assert.Empty(h.Client.State.OwnGroup!.Others);
        Assert.Equal(0, h.Client.State.OwnGroup.NearbyCount);
    }

    [Fact]
    public void OwnRelease_ClearsOwnGroup()
    {
        using var h = JoinedOnLine(lines: 1);
        h.Client.RequestAdvance();
        h.Receive(new GroupStateMessage(0, LineKind.Line, Members, 1, null, Others));

        h.Receive(new ReleaseMessage(0, LineKind.Line));

        Assert.Null(h.Client.State.OwnGroup);
        Assert.False(h.Client.State.Holding);
        Assert.Equal([new LinePosition(0, LineKind.Line)], h.Released);
    }

    [Fact]
    public void FailOpenByTransportLoss_ClearsOwnGroup()
    {
        using var h = JoinedOnLine(lines: 1);
        h.Client.RequestAdvance();
        h.Receive(new GroupStateMessage(0, LineKind.Line, Members, 1, null, Others));

        h.Transport.Disconnected(DisconnectReason.Network, willReconnect: true, TimeSpan.FromSeconds(1));
        h.Client.Pump();

        Assert.Null(h.Client.State.OwnGroup);
        Assert.Equal([new LinePosition(0, LineKind.Line)], h.Released);
    }

    [Fact]
    public void FailOpenAfterSecondRejection_ClearsOwnGroup()
    {
        using var h = JoinedOnLine(lines: 1);
        h.Client.RequestAdvance();
        h.Receive(new GroupStateMessage(0, LineKind.Line, Members, 1, null, Others));

        h.Receive(new ErrorMessage(ErrorCode.NotReady, "Not ready."));
        Assert.NotNull(h.Client.State.OwnGroup);
        h.Receive(new ErrorMessage(ErrorCode.NotReady, "Not ready."));

        Assert.Null(h.Client.State.OwnGroup);
        Assert.False(h.Client.State.Holding);
        Assert.Equal([new LinePosition(0, LineKind.Line)], h.Released);
    }
}
