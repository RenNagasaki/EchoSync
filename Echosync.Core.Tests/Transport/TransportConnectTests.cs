using System.Net.WebSockets;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Transport;

public sealed class TransportConnectTests
{
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task Start_ReturnsBeforeTheConnectionIsOpen()
    {
        await using var server = await ScriptedServer.StartAsync();
        server.AcceptGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var harness = new TransportHarness();

        harness.Transport.Start(server.Url);

        Assert.Equal(TransportStatus.Connecting, harness.Transport.Status);
        await Polling.UntilAsync(() => server.ConnectionCount == 1, "the upgrade request");
        Assert.Equal(TransportStatus.Connecting, harness.Transport.Status);
        Assert.False(harness.Transport.TryDequeue(out _));

        server.AcceptGate.SetResult();
        var connection = await server.NextConnectionAsync();
        Assert.Equal(TransportHarness.ExpectedHello, await connection.NextAsync());
    }

    [Fact]
    public async Task Hello_IsSentFirst_AndConnectedOnlyAfterWelcome()
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();

        harness.Transport.Start(server.Url);
        var connection = await server.NextConnectionAsync();
        Assert.Equal(TransportHarness.ExpectedHello, await connection.NextAsync());

        Assert.Equal(TransportStatus.Connecting, harness.Transport.Status);
        Assert.False(harness.Transport.Send(new DialogueExitMessage()));
        Assert.False(harness.Transport.TryDequeue(out _));

        await connection.WelcomeAsync();
        Assert.Equal(new TransportConnected("test-server"), await harness.Transport.NextEventAsync());
        Assert.Equal(TransportStatus.Connected, harness.Transport.Status);

        Assert.True(harness.Transport.Send(new DialogueExitMessage()));
        Assert.Equal(new DialogueExitMessage(), await connection.NextAsync());
        Assert.Equal([TransportHarness.ExpectedHello, new DialogueExitMessage()], connection.History);
    }

    [Fact]
    public async Task Handshake_FailsWhenNoWelcomeWithProtocol2ArrivesWithin10Seconds()
    {
        await using var server = await ScriptedServer.StartAsync();
        using var harness = new TransportHarness();
        harness.Transport.Start(server.Url);
        var connection = await server.NextConnectionAsync();
        await connection.NextAsync<HelloMessage>();

        await connection.SendAsync(new WelcomeMessage(3, "future-server"));
        await harness.Log.WaitForAsync(entry => entry.Contains("Ignored WelcomeMessage before a valid welcome"));
        await harness.Clock.WaitForTimersAsync(1, Polling.Timeout);
        harness.Clock.Advance(TimeSpan.FromSeconds(10) - TimeSpan.FromMilliseconds(1));
        Assert.False(harness.Transport.TryDequeue(out _));

        harness.Clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(new TransportDisconnected(DisconnectReason.HandshakeTimeout, true, OneSecond),
            await harness.Transport.NextEventAsync());
        Assert.Equal(TransportStatus.WaitingToReconnect, harness.Transport.Status);
        Assert.Equal([TimeSpan.FromSeconds(10), OneSecond], harness.TimerDueTimes);
    }

    [Fact]
    public async Task UpgradeRejected_ReconnectsWithBackoff_1_2_5_10_30_30()
    {
        await using var server = await ScriptedServer.StartAsync();
        server.RejectStatusCode = 403;
        using var harness = new TransportHarness();
        harness.Transport.Start(server.Url);

        var expected = new[] { 1, 2, 5, 10, 30, 30 }.Select(seconds => TimeSpan.FromSeconds(seconds)).ToList();
        var actual = new List<TimeSpan>();
        foreach (var delay in expected)
        {
            var disconnected = await harness.Transport.NextEventAsync<TransportDisconnected>();
            Assert.Equal(DisconnectReason.UpgradeRejected, disconnected.Reason);
            Assert.True(disconnected.WillReconnect);
            actual.Add(disconnected.RetryIn!.Value);
            Assert.Equal(disconnected.RetryIn, harness.Clock.CreatedTimers[^1].DueTime);
            harness.Clock.Advance(disconnected.RetryIn.Value);
        }

        Assert.Equal(expected, actual);
        await Polling.UntilAsync(() => server.ConnectionCount == 7, "the seventh attempt");
    }

    [Fact]
    public async Task UnreachableServer_IsLoggedAsWarning_AndReconnects()
    {
        using var harness = new TransportHarness(new UnreachableConnector());
        harness.Transport.Start("ws://192.0.2.1:2053/ws");

        var disconnected = await harness.Transport.NextEventAsync<TransportDisconnected>();

        Assert.Equal(DisconnectReason.Network, disconnected.Reason);
        Assert.True(disconnected.WillReconnect);
        Assert.Equal(["warning RunAttemptAsync: Connect failed: Unable to connect to the remote server"],
            harness.Log.Entries.Where(e => !e.StartsWith("info ") && !e.StartsWith("debug ")));
    }

    private sealed class UnreachableConnector : IWebSocketConnector
    {
        public Task<WebSocket> ConnectAsync(Uri uri, CancellationToken cancellationToken) =>
            throw new WebSocketException(WebSocketError.Faulted, "Unable to connect to the remote server");
    }

    [Theory]
    [InlineData(0.0, 800)]
    [InlineData(0.75, 1100)]
    [InlineData(1.0, 1200)]
    public async Task Backoff_AppliesInjectedJitterOfPlusMinus20Percent(double unit, int expectedMilliseconds)
    {
        await using var server = await ScriptedServer.StartAsync();
        server.RejectStatusCode = 426;
        using var harness = new TransportHarness(jitter: unit);
        harness.Transport.Start(server.Url);

        Assert.Equal(
            new TransportDisconnected(DisconnectReason.UpgradeRejected, true, TimeSpan.FromMilliseconds(expectedMilliseconds)),
            await harness.Transport.NextEventAsync());
    }

    [Theory]
    [InlineData(0, 0.5, 1000)]
    [InlineData(3, 0.5, 10000)]
    [InlineData(4, 0.25, 27000)]
    [InlineData(12, 0.5, 30000)]
    public void BackoffDelay_FollowsTheStepTableWithJitter(int failedAttempts, double unit, int expectedMilliseconds)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMilliseconds), ReconnectBackoff.Delay(failedAttempts, unit));
    }

    [Fact]
    public async Task Backoff_ResetsAfterASuccessfulHandshake()
    {
        await using var server = await ScriptedServer.StartAsync();
        server.RejectStatusCode = 403;
        using var harness = new TransportHarness();
        harness.Transport.Start(server.Url);

        Assert.Equal(OneSecond, (await harness.Transport.NextEventAsync<TransportDisconnected>()).RetryIn);
        harness.Clock.Advance(OneSecond);
        Assert.Equal(TimeSpan.FromSeconds(2), (await harness.Transport.NextEventAsync<TransportDisconnected>()).RetryIn);

        server.RejectStatusCode = 0;
        harness.Clock.Advance(TimeSpan.FromSeconds(2));
        var connection = await server.NextConnectionAsync();
        await connection.NextAsync<HelloMessage>();
        await connection.WelcomeAsync();
        Assert.Equal(new TransportConnected("test-server"), await harness.Transport.NextEventAsync());
        await connection.CloseAsync(ProtocolCloseCodes.ServerShutdown);

        Assert.Equal(new TransportDisconnected(DisconnectReason.ServerShutdown, true, OneSecond),
            await harness.Transport.NextEventAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("example.org")]
    [InlineData("localhost:2053")]
    [InlineData("ftp://example.org")]
    [InlineData("/relative/path")]
    public void Start_WithAnInvalidUrl_FailsWithoutRetry(string url)
    {
        using var harness = new TransportHarness(new QueueConnector());

        harness.Transport.Start(url);

        Assert.True(harness.Transport.TryDequeue(out var transportEvent));
        Assert.Equal(new TransportDisconnected(DisconnectReason.InvalidUrl, false, null), transportEvent);
        Assert.Equal(TransportStatus.Failed, harness.Transport.Status);
        Assert.Empty(harness.Clock.CreatedTimers);
        Assert.False(harness.Transport.TryDequeue(out _));
    }

    [Theory]
    [InlineData("ws://example.org", "ws://example.org/ws")]
    [InlineData("wss://example.org/", "wss://example.org/ws")]
    [InlineData("http://example.org:2053", "ws://example.org:2053/ws")]
    [InlineData("https://example.org/echosync/", "wss://example.org/echosync/ws")]
    [InlineData("HTTPS://Example.org", "wss://example.org/ws")]
    [InlineData("wss://example.org/ws", "wss://example.org/ws")]
    [InlineData("wss://example.org/ws/", "wss://example.org/ws")]
    [InlineData("ws://192.0.2.10:2053/news", "ws://192.0.2.10:2053/news/ws")]
    [InlineData("https://example.org:443", "wss://example.org/ws")]
    [InlineData(" wss://example.org ", "wss://example.org/ws")]
    public void ServerUrl_IsNormalizedToTheWsEndpoint(string configured, string expected)
    {
        Assert.True(ServerUrl.TryNormalize(configured, out var uri));
        Assert.Equal(expected, uri.AbsoluteUri);
    }
}
