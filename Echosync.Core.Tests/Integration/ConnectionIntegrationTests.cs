using Echosync.Core.Sync;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Integration;

public sealed class ConnectionIntegrationTests
{
    private static LinePosition Line(int index) => new(index, LineKind.Line);

    [Fact]
    public async Task ServerStoppingWhileHolding_ReleasesTheHeldLineAtOnce()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var alpha = cluster.AddClient("Alpha");
        var bravo = cluster.AddClient("Bravo");
        await cluster.ConnectAllAsync();
        cluster.EnterAll();
        alpha.Talk("Something stirs in the dark.");
        bravo.Talk("Something stirs in the dark.");
        await cluster.WaitForGroupAsync(alpha, bravo);
        Assert.Equal(AdvanceDecision.Hold, alpha.Client.RequestAdvance());
        await cluster.UntilAsync(() => bravo.State.OwnGroup is { ReadyCount: 1, Total: 2 }, "alpha ready");
        Assert.Empty(alpha.Releases);

        await cluster.Server.StopAsync();
        await cluster.UntilAsync(() => alpha.Releases.Count == 1, "alpha's fail-open release");

        Assert.Equal([Line(0)], alpha.Releases);
        Assert.False(alpha.State.Holding);
        Assert.Equal(SyncConnectionStatus.WaitingToReconnect, alpha.State.Status);
        Assert.Equal(DisconnectReason.ServerShutdown, alpha.State.LastError!.Reason);
        Assert.Equal(AdvanceDecision.Proceed, alpha.Client.RequestAdvance());
        Assert.Empty(bravo.Releases);
    }

    [Fact]
    public async Task DroppedConnection_ResumesWithTheSameMemberId_AndKeepsTheGroup()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var connector = new AbortableConnector();
        var alpha = cluster.AddClient("Alpha", connector);
        var bravo = cluster.AddClient("Bravo");
        await cluster.ConnectAllAsync();
        var alphaId = alpha.MemberId;
        cluster.EnterAll();
        alpha.Talk("Stay close.");
        bravo.Talk("Stay close.");
        await cluster.WaitForGroupAsync(alpha, bravo);

        connector.Abort();
        await cluster.UntilAsync(() => alpha.Received.OfType<JoinedMessage>().Count() == 2, "alpha's second join");

        var joins = alpha.Received.OfType<JoinedMessage>().ToList();
        Assert.False(joins[0].Resumed);
        Assert.True(joins[1].Resumed);
        Assert.Equal(alphaId, joins[1].MemberId);
        Assert.Equal(alphaId, alpha.State.MemberId);
        Assert.Equal(SyncConnectionStatus.Joined, alpha.State.Status);
        await cluster.UntilAsync(() => bravo.State.Members.All(m => m.Connected), "bravo sees alpha connected");
        Assert.Equal(
            new[] { alphaId, bravo.MemberId }.Order(StringComparer.Ordinal),
            bravo.State.Members.Select(m => m.MemberId).Order(StringComparer.Ordinal));

        await cluster.AdvanceTogetherAsync(alpha, bravo);
        Assert.Equal([Line(0)], alpha.Releases);
        Assert.Equal([Line(0)], bravo.Releases);
    }
}
