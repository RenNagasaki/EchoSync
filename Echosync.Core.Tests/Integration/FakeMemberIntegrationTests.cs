#if DEBUG
using Echosync.Core.Debugging;
using Echosync.Core.Identity;
using Echosync.Core.Sync;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Integration;

public sealed class FakeMemberIntegrationTests
{
    [Fact]
    public async Task FakeMember_IsABarrierMember_ReleasedTogetherWithTheRealClient()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        RecordingTransport? fakeTransport = null;
        var fake = new FakeMember(
            () => fakeTransport = IntegrationClient.CreateTransport(new ClientWebSocketConnector()),
            new LineIdentity(), TimeProvider.System, new SilentLog());
        var alpha = cluster.AddClient("Alpha", wrap: client => new MirroringSyncClient(client, fake));
        await cluster.ConnectAllAsync();

        fake.Start(new ChannelOptions(cluster.Server.Url, cluster.Channel, "pw", "ignored", CutsceneSkipMode.Free));
        await cluster.UntilAsync(
            () => fake.State.Status == SyncConnectionStatus.Joined && alpha.State.Members.Count == 2,
            "the fake member joined");
        Assert.Equal(FakeMemberPhase.WaitingForDialogue, fake.Phase);
        Assert.Contains(alpha.State.Members, m => m.MemberId == fake.State.MemberId && m.DisplayName == FakeMember.DisplayName);

        alpha.Enter();
        Assert.Equal(0, alpha.Talk("Welcome to Gridania."));
        Assert.Equal(FakeMemberPhase.Mirroring, fake.Phase);
        string[] expected = [alpha.MemberId, fake.State.MemberId!];
        Array.Sort(expected, StringComparer.Ordinal);
        await cluster.UntilAsync(
            () => alpha.OwnGroupMemberIds.SequenceEqual(expected)
                && fake.State.OwnGroup?.Members.Select(m => m.MemberId).Order(StringComparer.Ordinal).SequenceEqual(expected) == true,
            "alpha and the fake member in one group");
        Assert.Empty(alpha.Releases);
        Assert.Equal(new LinePosition(0, LineKind.Line), alpha.State.CurrentPosition);
        Assert.Equal(new LinePosition(0, LineKind.Line), fake.State.CurrentPosition);

        Assert.Equal(AdvanceDecision.Hold, alpha.Client.RequestAdvance());
        await cluster.UntilAsync(() => fake.State.OwnGroup is { ReadyCount: 1, Total: 2 }, "alpha ready in the fake member's group");
        Assert.Empty(alpha.Releases);
        Assert.True(alpha.State.Holding);
        Assert.Empty(fakeTransport!.Received.OfType<ReleaseMessage>());

        Assert.Equal(AdvanceDecision.Hold, fake.Ready());
        await cluster.UntilAsync(
            () => alpha.Releases.Count == 1 && fakeTransport.Received.OfType<ReleaseMessage>().Any(),
            "the release of alpha and the fake member");

        Assert.Equal([new LinePosition(0, LineKind.Line)], alpha.Releases);
        Assert.Equal([new ReleaseMessage(0, LineKind.Line)], fakeTransport.Received.OfType<ReleaseMessage>());
        Assert.False(alpha.State.Holding);
        Assert.False(fake.State.Holding);
    }
}
#endif
