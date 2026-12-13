using System.Net.WebSockets;
using System.Text;
using Echosync.Data.Protocol;
using Echosync.Server.Hosting;
using Echosync.Server.Sync;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Echosync.Server.Tests.Hosting;

internal sealed class TestServer : IAsyncDisposable
{
    private readonly WebApplication app;
    private readonly int port;
    private bool stopped;

    private TestServer(WebApplication app, int port)
    {
        this.app = app;
        this.port = port;
    }

    public IServiceProvider Services => app.Services;

    public ISyncEngine Engine => app.Services.GetRequiredService<ISyncEngine>();

    public static async Task<TestServer> StartAsync(IReadOnlyDictionary<string, string?>? settings = null)
    {
        var configuration = new Dictionary<string, string?>
        {
            ["Echosync:Port"] = "0",
            ["Echosync:ListenAddress"] = "127.0.0.1",
            ["Echosync:LogDirectory"] = "",
            ["Logging:LogLevel:Default"] = "Warning",
        };
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
            configuration[key] = value;

        var app = EchosyncServerHost.Build([], builder =>
        {
            builder.Configuration.AddInMemoryCollection(configuration);
            builder.Services.AddSingleton<IPasswordHasher>(new Pbkdf2PasswordHasher(iterations: 1));
            builder.Services.AddSingleton<IConsoleInput>(new TextReaderConsoleInput(TextReader.Null));
        });
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new TestServer(app, new Uri(address).Port);
    }

    public async Task<TestClient> ConnectAsync(string path = ProtocolConstants.WebSocketPath, string? forwardedFor = null)
    {
        var socket = new ClientWebSocket();
        if (forwardedFor is not null)
            socket.Options.SetRequestHeader("X-Forwarded-For", forwardedFor);
        await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}{path}"), TestClient.Timeout());
        return new TestClient(socket);
    }

    public async Task StopAsync()
    {
        if (stopped)
            return;
        stopped = true;
        await app.StopAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        await app.DisposeAsync();
    }
}

internal sealed record ClosedResult(int? Status, string? Description, IReadOnlyList<ProtocolMessage> MessagesBefore);

internal sealed class TestClient(ClientWebSocket socket) : IDisposable
{
    private static readonly TimeSpan ReceiveTimeout = TimeSpan.FromSeconds(15);
    private readonly ProtocolCodec codec = new();
    private readonly byte[] buffer = new byte[64 * 1024];

    public static CancellationToken Timeout() => new CancellationTokenSource(ReceiveTimeout).Token;

    public Task SendAsync(ProtocolMessage message) => SendRawAsync(codec.Encode(message));

    public async Task SendRawAsync(string text) =>
        await socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, Timeout());

    public async Task<ProtocolMessage> ReceiveAsync()
    {
        var frame = await ReceiveFrameAsync();
        if (frame is null)
            throw new InvalidOperationException($"Connection closed with {(int?)socket.CloseStatus} '{socket.CloseStatusDescription}'.");
        return frame;
    }

    public async Task<T> ReceiveAsync<T>() where T : ProtocolMessage => Assert.IsType<T>(await ReceiveAsync());

    public async Task<(T Message, List<ProtocolMessage> Skipped)> ReceiveUntilAsync<T>(Func<T, bool>? predicate = null)
        where T : ProtocolMessage
    {
        var skipped = new List<ProtocolMessage>();
        while (true)
        {
            var message = await ReceiveAsync();
            if (message is T match && (predicate is null || predicate(match)))
                return (match, skipped);
            skipped.Add(message);
        }
    }

    public async Task<ClosedResult> ReceiveCloseAsync()
    {
        var before = new List<ProtocolMessage>();
        while (await ReceiveFrameAsync() is { } message)
            before.Add(message);
        return new ClosedResult((int?)socket.CloseStatus, socket.CloseStatusDescription, before);
    }

    public async Task HelloAsync()
    {
        await SendAsync(new HelloMessage(ProtocolConstants.ProtocolVersion, "1.0.0.0"));
        var welcome = await ReceiveAsync<WelcomeMessage>();
        Assert.Equal(new WelcomeMessage(2, "2.0.0"), welcome);
    }

    public async Task<JoinedMessage> JoinAsync(string channel, string password = "pw", string displayName = "",
        ChannelSettings? settings = null, string? resumeToken = null)
    {
        await SendAsync(new JoinMessage(channel, password, displayName, settings, resumeToken));
        return await ReceiveAsync<JoinedMessage>();
    }

    public async Task<JoinedMessage> HelloAndJoinAsync(string channel, string password = "pw", string displayName = "",
        ChannelSettings? settings = null, string? resumeToken = null)
    {
        await HelloAsync();
        return await JoinAsync(channel, password, displayName, settings, resumeToken);
    }

    public void Dispose() => socket.Dispose();

    private async Task<ProtocolMessage?> ReceiveFrameAsync()
    {
        var count = 0;
        var cancellation = Timeout();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer.AsMemory(count), cancellation);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                if (socket.State == WebSocketState.CloseReceived)
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, cancellation);
                return null;
            }
            count += result.Count;
            if (result.EndOfMessage)
                break;
        }

        Assert.True(codec.TryDecode(buffer.AsSpan(0, count), out var message, out _),
            $"Undecodable server message: {Encoding.UTF8.GetString(buffer, 0, count)}");
        return message;
    }
}
