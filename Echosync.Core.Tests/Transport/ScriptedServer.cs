using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Echosync.Data.Protocol;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Echosync.Core.Tests.Transport;

// Minimal Kestrel WebSocket endpoint whose behaviour each test scripts per connection.
internal sealed class ScriptedServer : IAsyncDisposable
{
    private readonly WebApplication app;
    private readonly Channel<ServerConnection> connections = Channel.CreateUnbounded<ServerConnection>();
    private int connectionCount;
    private volatile int rejectStatusCode;

    private ScriptedServer(WebApplication app)
    {
        this.app = app;
    }

    public string Url { get; private set; } = string.Empty;

    public int ConnectionCount => Volatile.Read(ref connectionCount);

    public int RejectStatusCode
    {
        get => rejectStatusCode;
        set => rejectStatusCode = value;
    }

    public TaskCompletionSource? AcceptGate { get; set; }

    public bool AnswerClientClose { get; set; } = true;

    public static async Task<ScriptedServer> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var server = new ScriptedServer(app);
        app.UseWebSockets();
        app.Map("/ws", (RequestDelegate)server.HandleAsync);
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        server.Url = $"ws://127.0.0.1:{new Uri(address).Port}";
        return server;
    }

    public async Task<ServerConnection> NextConnectionAsync() =>
        await connections.Reader.ReadAsync().AsTask().WaitAsync(Polling.Timeout);

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync();
        await app.DisposeAsync();
    }

    private async Task HandleAsync(HttpContext context)
    {
        Interlocked.Increment(ref connectionCount);
        var reject = RejectStatusCode;
        if (reject != 0 || !context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = reject != 0 ? reject : StatusCodes.Status400BadRequest;
            return;
        }

        if (AcceptGate is { } acceptGate)
            await acceptGate.Task;
        var socket = await context.WebSockets.AcceptWebSocketAsync();
        var connection = new ServerConnection(socket, context, AnswerClientClose);
        connections.Writer.TryWrite(connection);
        await connection.Completion;
    }
}

internal sealed class ServerConnection
{
    private readonly WebSocket socket;
    private readonly HttpContext context;
    private readonly bool answerClientClose;
    private readonly ProtocolCodec codec = new();
    private readonly Channel<ProtocolMessage> received = Channel.CreateUnbounded<ProtocolMessage>();
    private readonly TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<int?> clientClose = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object sync = new();
    private readonly List<ProtocolMessage> history = [];

    public ServerConnection(WebSocket socket, HttpContext context, bool answerClientClose)
    {
        this.socket = socket;
        this.context = context;
        this.answerClientClose = answerClientClose;
        _ = ReadLoopAsync();
    }

    public Task Completion => completion.Task;

    // Close status the client sent; null when the connection ended without a close frame.
    public Task<int?> ClientClose => clientClose.Task;

    public IReadOnlyList<ProtocolMessage> History
    {
        get
        {
            lock (sync)
                return history.ToList();
        }
    }

    public async Task<ProtocolMessage> NextAsync() => await received.Reader.ReadAsync().AsTask().WaitAsync(Polling.Timeout);

    public async Task<T> NextAsync<T>() where T : ProtocolMessage => Assert.IsType<T>(await NextAsync());

    public Task SendAsync(ProtocolMessage message) => SendRawAsync(codec.Encode(message));

    public async Task SendRawAsync(string text) =>
        await socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None)
            .WaitAsync(Polling.Timeout);

    public Task WelcomeAsync() => SendAsync(new WelcomeMessage(ProtocolConstants.ProtocolVersion, "test-server"));

    public async Task CloseAsync(int code) =>
        await socket.CloseOutputAsync((WebSocketCloseStatus)code, "scripted", CancellationToken.None).WaitAsync(Polling.Timeout);

    public void Abort()
    {
        context.Abort();
        clientClose.TrySetResult(null);
        completion.TrySetResult();
    }

    private async Task ReadLoopAsync()
    {
        var buffer = new byte[128 * 1024];
        try
        {
            while (true)
            {
                var count = 0;
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, count, buffer.Length - count), CancellationToken.None);
                    count += result.Count;
                }
                while (!result.EndOfMessage && result.MessageType != WebSocketMessageType.Close);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    clientClose.TrySetResult((int?)socket.CloseStatus);
                    if (!answerClientClose)
                    {
                        await Task.Delay(Timeout.Infinite, context.RequestAborted);
                        return;
                    }
                    if (socket.State == WebSocketState.CloseReceived)
                        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                    return;
                }

                Assert.True(codec.TryDecode(buffer.AsSpan(0, count), out var message, out _));
                lock (sync)
                    history.Add(message);
                received.Writer.TryWrite(message);
            }
        }
        catch (Exception)
        {
        }
        finally
        {
            clientClose.TrySetResult(null);
            completion.TrySetResult();
        }
    }
}
