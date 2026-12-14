using Echosync.Core.Sync;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Integration;

public sealed class OthersIntegrationTests
{
    private static readonly string[] Script = ["Greetings, traveler.", "The road ahead is long.", "Mind the wolves."];

    [Fact]
    public async Task MemberAhead_SeesTheMemberBehind_UntilItCatchesUp()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var alpha = cluster.AddClient("Alpha");
        var bravo = cluster.AddClient("Bravo");
        await cluster.ConnectAllAsync();

        alpha.Enter();
        Assert.Equal(0, alpha.Talk(Script[0]));
        await cluster.AdvanceAloneAsync(alpha);
        Assert.Equal(1, alpha.Talk(Script[1]));
        await cluster.AdvanceAloneAsync(alpha);
        Assert.Equal(2, alpha.Talk(Script[2]));

        bravo.Enter();
        Assert.Equal(0, bravo.Talk(Script[0]));
        OtherParticipantInfo[] bravoBehind = [new(bravo.MemberId, "Bravo", Connected: true, Released: false, LineIndex: 0)];
        OtherParticipantInfo[] alphaAhead = [new(alpha.MemberId, "Alpha", Connected: true, Released: false, LineIndex: 2)];
        await cluster.UntilAsync(
            () => alpha.State.OwnGroup?.Others.SequenceEqual(bravoBehind) == true
                && bravo.State.OwnGroup?.Others.SequenceEqual(alphaAhead) == true,
            "alpha and bravo listing each other as others");

        Assert.Equal([alpha.MemberId], alpha.OwnGroupMemberIds);
        Assert.Equal([bravo.MemberId], bravo.OwnGroupMemberIds);
        Assert.Equal(bravoBehind, alpha.State.OwnGroup!.Others);
        Assert.Equal(alphaAhead, bravo.State.OwnGroup!.Others);

        await cluster.AdvanceAloneAsync(bravo);
        Assert.Equal(1, bravo.Talk(Script[1]));
        await cluster.AdvanceAloneAsync(bravo);
        Assert.Equal(2, bravo.Talk(Script[2]));
        await cluster.WaitForGroupAsync(alpha, bravo);

        Assert.Empty(alpha.State.OwnGroup!.Others);
        Assert.Empty(bravo.State.OwnGroup!.Others);
        Assert.Equal(new LinePosition(2, LineKind.Line), alpha.State.CurrentPosition);
        Assert.Equal(new LinePosition(2, LineKind.Line), bravo.State.CurrentPosition);
        Assert.Equal(0, alpha.State.OwnGroup.ReadyCount);
        Assert.Equal(2, alpha.State.OwnGroup.Total);
    }
}
