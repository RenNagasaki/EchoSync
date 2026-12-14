using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Transport;

public sealed class TransportStreamTests
{
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task Ping_IsSentAfter15SecondsWithoutServerMessage_EvenWhileTheClientSendsEvery2Seconds()
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();
        var connection = await harness.ConnectAsync(server);

        for (var second = 0; second < 14; second += 2)
        {
            Assert.True(harness.Transport.Send(Location(second)));
            harness.Clock.Advance(TimeSpan.FromSeconds(2));
        }
        Assert.True(harness.Transport.Send(Location(14)));
        harness.Clock.Advance(OneSecond);

        for (var second = 0; second <= 14; second += 2)
            Assert.Equal(Location(second), await connection.NextAsync());
        Assert.Equal(new PingMessage(), await connection.NextAsync());
        Assert.False(harness.Transport.TryDequeue(out _));
    }

    [Fact]
    public async Task UnansweredPing_MarksTheConnectionDead15SecondsLater_AndReconnects()
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();
        var connection = await harness.ConnectAsync(server);

        harness.Clock.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(new PingMessage(), await connection.NextAsync());
        harness.Clock.Advance(TimeSpan.FromSeconds(15) - TimeSpan.FromMilliseconds(1));
        Assert.False(harness.Transport.TryDequeue(out _));

        harness.Clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(new TransportDisconnected(DisconnectReason.DeadConnection, true, OneSecond),
            await harness.Transport.NextEventAsync());
        Assert.Null(await connection.ClientClose.WaitAsync(Polling.Timeout));
        harness.Clock.Advance(OneSecond);
        var next = await server.NextConnectionAsync();
        Assert.Equal(TransportHarness.ExpectedHello, await next.NextAsync());
    }

    [Fact]
    public async Task ServerMessageAfterPing_KeepsTheConnectionAlive()
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();
        var connection = await harness.ConnectAsync(server);

        harness.Clock.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(new PingMessage(), await connection.NextAsync());
        await connection.SendAsync(new ReleaseMessage(4, LineKind.Choice));
        Assert.Equal(new TransportMessage(new ReleaseMessage(4, LineKind.Choice)), await harness.Transport.NextEventAsync());

        harness.Clock.Advance(TimeSpan.FromSeconds(15));

        Assert.Equal(new PingMessage(), await connection.NextAsync());
        Assert.False(harness.Transport.TryDequeue(out _));
        Assert.Equal(TransportStatus.Connected, harness.Transport.Status);
    }

    [Fact]
    public async Task Pong_IsNotForwardedButCountsAsServerMessage()
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();
        var connection = await harness.ConnectAsync(server);

        harness.Clock.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(new PingMessage(), await connection.NextAsync());
        await connection.SendAsync(new PongMessage());
        await connection.SendAsync(new ReleaseMessage(1, LineKind.Line));

        Assert.Equal(new TransportMessage(new ReleaseMessage(1, LineKind.Line)), await harness.Transport.NextEventAsync());
        harness.Clock.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(new PingMessage(), await connection.NextAsync());
        Assert.Equal(TransportStatus.Connected, harness.Transport.Status);
    }

    [Fact]
    public async Task Receive_DropsOversizedAndUndecodableFrames_AndDecodesServerMessagesOver4KiB()
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();
        var connection = await harness.ConnectAsync(server);
        var codec = new ProtocolCodec();
        var oversized = GroupState(900);
        var large = GroupState(70);
        Assert.True(codec.Encode(oversized).Length > ProtocolLimits.MaxServerMessageBytes);
        Assert.InRange(codec.Encode(large).Length, 5 * 1024, ProtocolLimits.MaxServerMessageBytes);

        await connection.SendAsync(oversized);
        await connection.SendRawAsync("{\"type\":\"release\",");
        await connection.SendAsync(large);
        await connection.SendAsync(new ReleaseMessage(3, LineKind.Line));

        var groupState = Assert.IsType<GroupStateMessage>(Assert.IsType<TransportMessage>(await harness.Transport.NextEventAsync()).Message);
        Assert.Equal(70, groupState.Members.Count);
        Assert.Equal("m69", groupState.Members[69].MemberId);
        Assert.Equal(new TransportMessage(new ReleaseMessage(3, LineKind.Line)), await harness.Transport.NextEventAsync());
        Assert.Contains("error ReceiveLoopAsync: Dropped a server message over 65536 bytes", harness.Log.Entries);
        Assert.Contains("error HandleFrame: Dropped an undecodable server message (BadMessage)", harness.Log.Entries);
        Assert.Equal(TransportStatus.Connected, harness.Transport.Status);
    }

    [Fact]
    public async Task Dispose_DuringBackoff_ReturnsAtOnceAndQueuesNothing()
    {
        await using var server = await ScriptedServer.StartAsync();
        server.RejectStatusCode = 403;
        using var harness = new TransportHarness();
        harness.Transport.Start(server.Url);
        Assert.Equal(new TransportDisconnected(DisconnectReason.UpgradeRejected, true, OneSecond),
            await harness.Transport.NextEventAsync());

        harness.Transport.Dispose();

        Assert.False(harness.Transport.TryDequeue(out _));
        await Polling.UntilAsync(() => harness.Clock.ActiveTimerCount == 0, "no active timer");
        harness.Clock.Advance(TimeSpan.FromSeconds(60));
        Assert.Equal(1, server.ConnectionCount);
        Assert.False(harness.Transport.TryDequeue(out _));
        Assert.Equal(TransportStatus.Stopped, harness.Transport.Status);
    }

    [Fact]
    public async Task Dispose_RightAfterLeave_ReturnsAtOnce_FlushesLeave_ClosesWith1000_AndAbortsAfter2Seconds()
    {
        await using var server = await ScriptedServer.StartAsync();
        server.AnswerClientClose = false;
        using var harness = new TransportHarness();
        var connection = await harness.ConnectAsync(server);

        Assert.True(harness.Transport.Send(new LeaveMessage()));
        // The clock is frozen and the server never answers the close, so a blocking Dispose would never return.
        await Task.Run(harness.Transport.Dispose).WaitAsync(Polling.Timeout);

        Assert.False(harness.Transport.TryDequeue(out _));
        Assert.Equal(new LeaveMessage(), await connection.NextAsync());
        Assert.Equal(ProtocolCloseCodes.Normal, await connection.ClientClose.WaitAsync(Polling.Timeout));
        Assert.False(connection.Completion.IsCompleted);

        await harness.Clock.WaitForTimersAsync(1, Polling.Timeout);
        Assert.Equal(TimeSpan.FromSeconds(2), harness.Clock.CreatedTimers[^1].DueTime);
        harness.Clock.Advance(TimeSpan.FromSeconds(2));

        await connection.Completion.WaitAsync(Polling.Timeout);
        Assert.False(harness.Transport.TryDequeue(out _));
    }

    private static LocationMessage Location(int second) => new(1, 2, 3, second, 0, 0);

    private static GroupStateMessage GroupState(int memberCount) => new(
        2,
        LineKind.Line,
        Enumerable.Range(0, memberCount)
            .Select(i => new GroupMemberInfo($"m{i}", $"Member number {i:D3}", i % 2 == 0, true))
            .ToList(),
        memberCount);
}
