using Echosync.Core.Identity;
using Echosync.Core.Sync;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Integration;

public sealed class BranchIntegrationTests
{
    private const string Sheet = "quest/006/ManFst001_00039";

    private static readonly string[] Options = ["Take the left path.", "Take the right path."];

    private static LinePosition Line(int index) => new(index, LineKind.Line);

    private static readonly LinePosition ChoicePosition = new(1, LineKind.Choice);

    // The rows of the event as the game adapter would evaluate them for the local character.
    private static IReadOnlyList<LineCandidate> Rows(IntegrationClient client) =>
    [
        new($"{Sheet}/0", "Two paths lie before you."),
        new($"{Sheet}/1", "Take the left path."),
        new($"{Sheet}/2", "Take the right path."),
        new($"{Sheet}/10", "The left path is short and steep."),
        new($"{Sheet}/20", "The right path winds through the trees."),
        new($"{Sheet}/21", "Mind the roots on the right path."),
        new($"{Sheet}/22", "The right path ends at the clearing."),
        new($"{Sheet}/30", $"Well met again, {client.FirstName}."),
        new($"{Sheet}/40", "Onward to the camp."),
    ];

    [Fact]
    public async Task AheadMemberWaitingUnreleasedOnTheSharedRow_IsReleasedTogetherWithTheOther()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var (alpha, bravo) = await ThroughTheChoiceAsync(cluster);

        alpha.Talk("The left path is short and steep.", Rows(alpha));
        await cluster.AdvanceAloneAsync(alpha);
        Assert.Equal(3, alpha.Talk("Well met again, Alpha.", Rows(alpha)));

        await WalkTheRightPathAsync(cluster, bravo);
        Assert.Equal(5, bravo.Talk("Well met again, Bravo.", Rows(bravo)));
        await cluster.WaitForGroupAsync(alpha, bravo);

        Assert.Equal(AdvanceDecision.Hold, alpha.Client.RequestAdvance());
        await cluster.UntilAsync(() => bravo.State.OwnGroup is { ReadyCount: 1, Total: 2 }, "alpha ready on the shared row");
        Assert.Equal([Line(0), ChoicePosition, Line(2)], alpha.Releases);

        Assert.Equal(AdvanceDecision.Hold, bravo.Client.RequestAdvance());
        await cluster.UntilAsync(() => alpha.Releases.Count == 4 && bravo.Releases.Count == 6, "the shared row release");

        Assert.Equal([Line(0), ChoicePosition, Line(2), Line(3)], alpha.Releases);
        Assert.Equal([Line(0), ChoicePosition, Line(2), Line(3), Line(4), Line(5)], bravo.Releases);
    }

    [Fact]
    public async Task AheadMemberReadyingFirstOnTheSharedRow_IsReleasedAlone_AndStaysAhead()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var (alpha, bravo) = await ThroughTheChoiceAsync(cluster);

        alpha.Talk("The left path is short and steep.", Rows(alpha));
        await cluster.AdvanceAloneAsync(alpha);
        Assert.Equal(3, alpha.Talk("Well met again, Alpha.", Rows(alpha)));
        await cluster.AdvanceAloneAsync(alpha);
        Assert.Equal(4, alpha.Talk("Onward to the camp.", Rows(alpha)));

        await WalkTheRightPathAsync(cluster, bravo);
        Assert.Equal(5, bravo.Talk("Well met again, Bravo.", Rows(bravo)));
        await cluster.AdvanceAloneAsync(bravo);

        Assert.Equal([Line(0), ChoicePosition, Line(2), Line(3)], alpha.Releases);
        Assert.Equal([Line(0), ChoicePosition, Line(2), Line(3), Line(4), Line(5)], bravo.Releases);
        Assert.Equal(Line(4), alpha.State.CurrentPosition);
        Assert.False(alpha.State.Holding);
    }

    private static async Task<(IntegrationClient Alpha, IntegrationClient Bravo)> ThroughTheChoiceAsync(IntegrationCluster cluster)
    {
        var alpha = cluster.AddClient("Alpha");
        var bravo = cluster.AddClient("Bravo");
        await cluster.ConnectAllAsync();
        cluster.EnterAll();
        alpha.Talk("Two paths lie before you.", Rows(alpha));
        bravo.Talk("Two paths lie before you.", Rows(bravo));
        await cluster.AdvanceTogetherAsync(alpha, bravo);
        alpha.Choice(Options, Rows(alpha));
        bravo.Choice(Options, Rows(bravo));
        await cluster.AdvanceTogetherAsync(alpha, bravo);
        return (alpha, bravo);
    }

    private static async Task WalkTheRightPathAsync(IntegrationCluster cluster, IntegrationClient bravo)
    {
        Assert.Equal(2, bravo.Talk("The right path winds through the trees.", Rows(bravo)));
        await cluster.AdvanceAloneAsync(bravo);
        Assert.Equal(3, bravo.Talk("Mind the roots on the right path.", Rows(bravo)));
        await cluster.AdvanceAloneAsync(bravo);
        Assert.Equal(4, bravo.Talk("The right path ends at the clearing.", Rows(bravo)));
        await cluster.AdvanceAloneAsync(bravo);
    }
}
