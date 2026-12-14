using Echosync.Core.Sync;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Integration;

public sealed class SkipIntegrationTests
{
    private static LinePosition Line(int index) => new(index, LineKind.Line);

    private static LinePosition Skip(int index) => new(index, LineKind.Skip);

    [Fact]
    public async Task SyncedSkip_WaitsForTheMemberStillOnALine_EvenAfterThatLineIsReleased()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var alpha = cluster.AddClient("Alpha");
        var bravo = cluster.AddClient("Bravo");
        await cluster.ConnectAllAsync(CutsceneSkipMode.Synced);
        Assert.Equal(new ChannelSettings(CutsceneSkipMode.Synced), alpha.State.Settings);
        cluster.EnterAll();
        alpha.Talk("Watch closely.");
        bravo.Talk("Watch closely.");
        await cluster.AdvanceTogetherAsync(alpha, bravo);

        Assert.Equal(1, alpha.Skip());
        Assert.Equal(1, bravo.Talk("The ritual begins."));
        Assert.Equal(AdvanceDecision.Hold, alpha.Client.RequestAdvance());
        await cluster.UntilAsync(
            () => alpha.State.OwnGroup is { ReadyCount: 1, Total: 2 }
                  && alpha.OwnGroupMemberIds.SequenceEqual(new[] { alpha.MemberId, bravo.MemberId }.Order(StringComparer.Ordinal)),
            "alpha's skip group waiting for bravo");
        Assert.Equal([Line(0)], alpha.Releases);

        await cluster.AdvanceAloneAsync(bravo);
        Assert.Equal([Line(0), Line(1)], bravo.Releases);

        var skipStatesBefore = alpha.CountGroupStates(Skip(1));
        Assert.Equal(2, bravo.Skip());
        await cluster.UntilAsync(() => alpha.CountGroupStates(Skip(1)) > skipStatesBefore, "alpha's skip group with bravo on the prompt");
        Assert.Equal([Line(0)], alpha.Releases);
        Assert.True(alpha.State.Holding);
        Assert.Equal(new { ReadyCount = 1, Total = 2 }, new { alpha.State.OwnGroup!.ReadyCount, alpha.State.OwnGroup.Total });

        Assert.Equal(AdvanceDecision.Hold, bravo.Client.RequestAdvance());
        await cluster.UntilAsync(() => alpha.Releases.Count == 2 && bravo.Releases.Count == 3, "the skip release");

        Assert.Equal([Line(0), Skip(1)], alpha.Releases);
        Assert.Equal([Line(0), Line(1), Skip(2)], bravo.Releases);
    }
}
