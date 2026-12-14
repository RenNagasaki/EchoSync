using Echosync.Core.Sync;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Integration;

public sealed class BarrierIntegrationTests
{
    private static LinePosition Line(int index) => new(index, LineKind.Line);

    [Fact]
    public async Task TwoMembers_AreReleasedTogether_OnlyWhenBothAreReady()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var alpha = cluster.AddClient("Alpha");
        var bravo = cluster.AddClient("Bravo");
        await cluster.ConnectAllAsync();
        cluster.EnterAll();
        Assert.Equal(0, alpha.Talk("Welcome to Gridania."));
        Assert.Equal(0, bravo.Talk("Welcome to Gridania."));
        await cluster.WaitForGroupAsync(alpha, bravo);

        Assert.Equal(AdvanceDecision.Hold, alpha.Client.RequestAdvance());
        await cluster.UntilAsync(() => bravo.State.OwnGroup is { ReadyCount: 1, Total: 2 }, "alpha ready in bravo's group");
        Assert.Empty(alpha.Releases);
        Assert.True(alpha.State.Holding);

        Assert.Equal(AdvanceDecision.Hold, bravo.Client.RequestAdvance());
        await cluster.UntilAsync(() => alpha.Releases.Count == 1 && bravo.Releases.Count == 1, "both releases");

        Assert.Equal([Line(0)], alpha.Releases);
        Assert.Equal([Line(0)], bravo.Releases);
        Assert.False(alpha.State.Holding);
        Assert.False(bravo.State.Holding);
    }

    [Fact]
    public async Task Choice_IsABarrier_LikeATalkLine()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var alpha = cluster.AddClient("Alpha");
        var bravo = cluster.AddClient("Bravo");
        await cluster.ConnectAllAsync();
        cluster.EnterAll();
        alpha.Talk("Will you help us?");
        bravo.Talk("Will you help us?");
        await cluster.AdvanceTogetherAsync(alpha, bravo);

        Assert.Equal(1, alpha.Choice(["Of course.", "Not now."]));
        Assert.Equal(1, bravo.Choice(["Of course.", "Not now."]));
        await cluster.WaitForGroupAsync(alpha, bravo);
        Assert.Equal(AdvanceDecision.Hold, alpha.Client.RequestAdvance());
        await cluster.UntilAsync(() => bravo.State.OwnGroup is { ReadyCount: 1, Total: 2 }, "alpha ready on the choice");
        Assert.Equal([Line(0)], alpha.Releases);

        Assert.Equal(AdvanceDecision.Hold, bravo.Client.RequestAdvance());
        await cluster.UntilAsync(() => alpha.Releases.Count == 2 && bravo.Releases.Count == 2, "the choice release");

        var choice = new LinePosition(1, LineKind.Choice);
        Assert.Equal([Line(0), choice], alpha.Releases);
        Assert.Equal([Line(0), choice], bravo.Releases);
    }

    [Fact]
    public async Task ManualContinue_ReleasesAllReadyMembers_AndTheNonReadyMemberStaysOnItsLine()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var alpha = cluster.AddClient("Alpha");
        var bravo = cluster.AddClient("Bravo");
        var charlie = cluster.AddClient("Charlie");
        await cluster.ConnectAllAsync();
        cluster.EnterAll();
        alpha.Talk("The forest is restless.");
        bravo.Talk("The forest is restless.");
        charlie.Talk("The forest is restless.");
        await cluster.WaitForGroupAsync(alpha, bravo, charlie);

        alpha.Client.RequestAdvance();
        bravo.Client.RequestAdvance();
        await cluster.UntilAsync(() => charlie.State.OwnGroup is { ReadyCount: 2, Total: 3 }, "two ready of three");
        Assert.Empty(alpha.Releases);

        Assert.True(alpha.Client.ContinueWithoutWaiting());
        await cluster.UntilAsync(() => alpha.Releases.Count == 1 && bravo.Releases.Count == 1, "the ready members' release");
        await cluster.UntilAsync(() => charlie.State.OwnGroup is { Total: 1 }, "charlie alone in its group");

        Assert.Equal([Line(0)], alpha.Releases);
        Assert.Equal([Line(0)], bravo.Releases);
        Assert.Empty(charlie.Releases);
        Assert.Equal([charlie.MemberId], charlie.OwnGroupMemberIds);
        Assert.Equal(0, charlie.State.OwnGroup!.ReadyCount);
        Assert.Equal(Line(0), charlie.State.CurrentPosition);
        Assert.False(charlie.State.Holding);

        Assert.Equal(AdvanceDecision.Hold, charlie.Client.RequestAdvance());
        await cluster.UntilAsync(() => charlie.Releases.Count == 1, "charlie's own release");
        Assert.Equal([Line(0)], charlie.Releases);
        Assert.Equal([Line(0)], alpha.Releases);
    }

    [Fact]
    public async Task BehindMember_CatchesUp_AndJoinsTheBarrierOfTheMemberAhead()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var alpha = cluster.AddClient("Alpha");
        var bravo = cluster.AddClient("Bravo");
        await cluster.ConnectAllAsync();

        alpha.Enter();
        alpha.Talk("Greetings, traveler.");
        await cluster.AdvanceAloneAsync(alpha);
        Assert.Equal(1, alpha.Talk("The road ahead is long."));

        bravo.Enter();
        bravo.Talk("Greetings, traveler.");
        await cluster.AdvanceAloneAsync(bravo);
        Assert.Equal(1, bravo.Talk("The road ahead is long."));
        await cluster.WaitForGroupAsync(alpha, bravo);

        Assert.Equal(AdvanceDecision.Hold, alpha.Client.RequestAdvance());
        await cluster.UntilAsync(() => bravo.State.OwnGroup is { ReadyCount: 1, Total: 2 }, "alpha ready while bravo catches up");
        Assert.Equal([Line(0)], alpha.Releases);

        Assert.Equal(AdvanceDecision.Hold, bravo.Client.RequestAdvance());
        await cluster.UntilAsync(() => alpha.Releases.Count == 2 && bravo.Releases.Count == 2, "the shared release");

        Assert.Equal([Line(0), Line(1)], alpha.Releases);
        Assert.Equal([Line(0), Line(1)], bravo.Releases);
    }
}
