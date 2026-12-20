using Echosync.Core.Sync;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Integration;

public sealed class SkipIntegrationTests
{
    private static LinePosition Line(int index) => new(index, LineKind.Line);

    private static LinePosition Skip(int index) => new(index, LineKind.Skip);

    [Fact]
    public async Task SyncedSkip_RunsBesideTheLine_KeepsTheVoteAcrossLines_AndWaitsForTheOtherCutsceneWatcher()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var alpha = cluster.AddClient("Alpha");
        var bravo = cluster.AddClient("Bravo");
        await cluster.ConnectAllAsync(CutsceneSkipMode.Synced);
        Assert.Equal(new ChannelSettings(CutsceneSkipMode.Synced), alpha.State.Settings);
        cluster.EnterAll();
        alpha.Talk("Watch closely.");
        bravo.Talk("Watch closely.");
        alpha.Client.SetCutscene(true);
        bravo.Client.SetCutscene(true);

        alpha.OpenSkipPrompt();
        // Bravo's cutscene message travels on its own connection; a skip ready before it arrives has nobody to wait for.
        await cluster.UntilAsync(() => alpha.State.SkipGroup is { ReadyCount: 0, Total: 2 }, "bravo on the skip waiting list");
        Assert.Equal(AdvanceDecision.Hold, alpha.RequestSkip());
        await cluster.UntilAsync(
            () => alpha.State.SkipGroup is { ReadyCount: 1, Total: 2 } && bravo.State.SkipGroup is { ReadyCount: 1, Total: 2 },
            "both see the skip vote waiting for bravo");

        await cluster.AdvanceTogetherAsync(alpha, bravo);
        Assert.Equal([Line(0)], alpha.Releases);
        Assert.Equal(1, alpha.Talk("The ritual begins."));
        Assert.Equal(1, bravo.Talk("The ritual begins."));
        Assert.Equal(Skip(0), alpha.State.SkipHold);

        bravo.OpenSkipPrompt();
        Assert.Equal(AdvanceDecision.Hold, bravo.RequestSkip());
        await cluster.UntilAsync(() => alpha.Releases.Count == 2 && bravo.Releases.Count == 2, "the skip release");

        Assert.Equal([Line(0), Skip(0)], alpha.Releases);
        Assert.Equal([Line(0), Skip(1)], bravo.Releases);
        Assert.Null(alpha.State.SkipHold);
    }
}
