using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Transport;

public sealed class TransportCloseTests
{
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task ProtocolMismatch_StopsWithoutReconnect()
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();
        harness.Transport.Start(server.Url);
        var connection = await server.NextConnectionAsync();
        await connection.NextAsync<HelloMessage>();

        await connection.SendAsync(new ErrorMessage(ErrorCode.ProtocolMismatch, "protocol 2 required"));
        await connection.CloseAsync(ProtocolCloseCodes.PolicyViolation);

        Assert.Equal(new TransportDisconnected(DisconnectReason.ProtocolMismatch, false, null),
            await harness.Transport.NextEventAsync());
        AssertNoReconnect(harness, server, TransportStatus.Failed);
    }

    [Theory]
    [InlineData(ProtocolCloseCodes.PolicyViolation, DisconnectReason.PolicyViolation)]
    [InlineData(ProtocolCloseCodes.Replaced, DisconnectReason.Replaced)]
    public async Task ServerClose_WithoutRetryCode_StopsWithoutReconnect(int closeCode, DisconnectReason expected)
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();
        var connection = await harness.ConnectAsync(server);

        await connection.CloseAsync(closeCode);

        Assert.Equal(new TransportDisconnected(expected, false, null), await harness.Transport.NextEventAsync());
        AssertNoReconnect(harness, server, TransportStatus.Failed);
    }

    [Fact]
    public async Task NormalClose_AfterASentLeave_StopsWithoutReconnect()
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();
        var connection = await harness.ConnectAsync(server);

        Assert.True(harness.Transport.Send(new LeaveMessage()));
        Assert.Equal(new LeaveMessage(), await connection.NextAsync());
        await connection.CloseAsync(ProtocolCloseCodes.Normal);

        Assert.Equal(new TransportDisconnected(DisconnectReason.Left, false, null), await harness.Transport.NextEventAsync());
        AssertNoReconnect(harness, server, TransportStatus.Stopped);
    }

    [Theory]
    [InlineData(ProtocolCloseCodes.Normal, DisconnectReason.Network)]
    [InlineData(ProtocolCloseCodes.ServerShutdown, DisconnectReason.ServerShutdown)]
    [InlineData(ProtocolCloseCodes.Idle, DisconnectReason.Idle)]
    [InlineData(ProtocolCloseCodes.SendQueueOverflow, DisconnectReason.SendQueueOverflow)]
    public async Task ServerClose_WithRetryCode_Reconnects(int closeCode, DisconnectReason expected)
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();
        var connection = await harness.ConnectAsync(server);

        await connection.CloseAsync(closeCode);

        Assert.Equal(new TransportDisconnected(expected, true, OneSecond), await harness.Transport.NextEventAsync());
        Assert.Equal(TransportStatus.WaitingToReconnect, harness.Transport.Status);
        harness.Clock.Advance(OneSecond);
        var next = await server.NextConnectionAsync();
        Assert.Equal(TransportHarness.ExpectedHello, await next.NextAsync());
    }

    [Fact]
    public async Task AbnormalClose_Reconnects()
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();
        var connection = await harness.ConnectAsync(server);

        connection.Abort();

        Assert.Equal(new TransportDisconnected(DisconnectReason.Network, true, OneSecond), await harness.Transport.NextEventAsync());
        harness.Clock.Advance(OneSecond);
        var next = await server.NextConnectionAsync();
        Assert.Equal(TransportHarness.ExpectedHello, await next.NextAsync());
    }

    [Fact]
    public async Task Stop_ClosesWith1000_AndNeverReconnects()
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();
        var connection = await harness.ConnectAsync(server);

        harness.Transport.Stop();

        Assert.True(harness.Transport.TryDequeue(out var stopped));
        Assert.Equal(new TransportDisconnected(DisconnectReason.Requested, false, null), stopped);
        Assert.Equal(TransportStatus.Stopped, harness.Transport.Status);
        Assert.False(harness.Transport.Send(new DialogueExitMessage()));
        Assert.Equal(ProtocolCloseCodes.Normal, await connection.ClientClose.WaitAsync(Polling.Timeout));
        AssertNoReconnect(harness, server, TransportStatus.Stopped);
    }

    [Fact]
    public async Task LateCloseFromAnAbortedOlderSocket_DoesNotStopTheTransport()
    {
        var first = new ScriptedWebSocket();
        var second = new ScriptedWebSocket();
        using var harness = new TransportHarness(new QueueConnector(first, second));
        harness.Transport.Start("wss://example.org");
        Assert.Equal(TransportHarness.ExpectedHello, await first.NextSentAsync());
        first.Deliver(new WelcomeMessage(ProtocolConstants.ProtocolVersion, "fake"));
        Assert.Equal(new TransportConnected("fake"), await harness.Transport.NextEventAsync());

        harness.Clock.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(new PingMessage(), await first.NextSentAsync());
        harness.Clock.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(new TransportDisconnected(DisconnectReason.DeadConnection, true, OneSecond),
            await harness.Transport.NextEventAsync());
        await Polling.UntilAsync(() => first.Aborted, "the abort of the dead socket");

        harness.Clock.Advance(OneSecond);
        Assert.Equal(TransportHarness.ExpectedHello, await second.NextSentAsync());
        second.Deliver(new WelcomeMessage(ProtocolConstants.ProtocolVersion, "fake"));
        Assert.Equal(new TransportConnected("fake"), await harness.Transport.NextEventAsync());

        first.Deliver(new ReleaseMessage(9, LineKind.Line));
        first.DeliverClose(ProtocolCloseCodes.Replaced);
        await harness.Log.WaitForAsync(entry => entry.Contains("Ignored close 4001 of retired connection"));

        Assert.Contains(harness.Log.Entries, entry => entry.Contains("Dropped ReleaseMessage of retired connection"));
        Assert.False(harness.Transport.TryDequeue(out _));
        Assert.Equal(TransportStatus.Connected, harness.Transport.Status);
        Assert.True(harness.Transport.Send(new DialogueExitMessage()));
        Assert.Equal(new DialogueExitMessage(), await second.NextSentAsync());
    }

    private static void AssertNoReconnect(TransportHarness harness, ScriptedServer server, TransportStatus status)
    {
        Assert.Equal(status, harness.Transport.Status);
        Assert.DoesNotContain(OneSecond, harness.TimerDueTimes);
        harness.Clock.Advance(TimeSpan.FromSeconds(60));
        Assert.Equal(1, server.ConnectionCount);
        Assert.False(harness.Transport.TryDequeue(out _));
    }
}
