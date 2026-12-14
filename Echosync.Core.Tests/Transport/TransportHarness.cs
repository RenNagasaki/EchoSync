using Echosync.Core.Tests.Support;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Transport;

internal sealed class TransportHarness : IDisposable
{
    public const string ClientVersion = "1.2.3";

    public TransportHarness(IWebSocketConnector? connector = null, double jitter = 0.5)
    {
        Transport = new WebSocketSyncTransport(
            new ProtocolCodec(), Clock, new FixedJitter(jitter), connector ?? new ClientWebSocketConnector(), Log, ClientVersion);
    }

    public TestClock Clock { get; } = new();

    public RecordingLog Log { get; } = new();

    public WebSocketSyncTransport Transport { get; }

    public IReadOnlyList<TimeSpan> TimerDueTimes => Clock.CreatedTimers.Select(t => t.DueTime).ToList();

    public static HelloMessage ExpectedHello => new(ProtocolConstants.ProtocolVersion, ClientVersion);

    public async Task<ServerConnection> ConnectAsync(ScriptedServer server)
    {
        Transport.Start(server.Url);
        var connection = await server.NextConnectionAsync();
        Assert.Equal(ExpectedHello, await connection.NextAsync());
        await connection.WelcomeAsync();
        Assert.Equal(new TransportConnected("test-server"), await Transport.NextEventAsync());
        return connection;
    }

    public async Task<T> NextMessageAsync<T>(Func<T, bool>? predicate = null) where T : ProtocolMessage
    {
        while (true)
        {
            var transportEvent = await Transport.NextEventAsync();
            if (transportEvent is TransportMessage { Message: T match } && (predicate is null || predicate(match)))
                return match;
        }
    }

    public void Dispose() => Transport.Dispose();
}
