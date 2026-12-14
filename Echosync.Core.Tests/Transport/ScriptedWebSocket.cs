using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Transport;

// In-memory socket for races a real socket cannot produce on demand: Abort does not
// complete a pending receive, as if the frame was already in flight.
internal sealed class ScriptedWebSocket : WebSocket
{
    private readonly ProtocolCodec codec = new();
    private readonly Channel<(byte[] Data, int? CloseStatus)> incoming = Channel.CreateUnbounded<(byte[], int?)>();
    private readonly Channel<ProtocolMessage> sent = Channel.CreateUnbounded<ProtocolMessage>();
    private WebSocketState state = WebSocketState.Open;
    private WebSocketCloseStatus? closeStatus;

    private volatile bool aborted;

    public bool Aborted => aborted;

    public override WebSocketCloseStatus? CloseStatus => closeStatus;

    public override string? CloseStatusDescription => null;

    public override WebSocketState State => state;

    public override string? SubProtocol => null;

    public void Deliver(ProtocolMessage message) => incoming.Writer.TryWrite((Encoding.UTF8.GetBytes(codec.Encode(message)), null));

    public void DeliverClose(int status) => incoming.Writer.TryWrite(([], status));

    public async Task<ProtocolMessage> NextSentAsync() => await sent.Reader.ReadAsync().AsTask().WaitAsync(Polling.Timeout);

    public override async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken)
    {
        var (data, close) = await incoming.Reader.ReadAsync(CancellationToken.None);
        if (close is { } status)
        {
            closeStatus = (WebSocketCloseStatus)status;
            if (state == WebSocketState.Open)
                state = WebSocketState.CloseReceived;
            return new WebSocketReceiveResult(0, WebSocketMessageType.Close, true, closeStatus, null);
        }
        data.CopyTo(buffer.Array!, buffer.Offset);
        return new WebSocketReceiveResult(data.Length, WebSocketMessageType.Text, true);
    }

    public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken)
    {
        if (aborted)
            throw new WebSocketException(WebSocketError.InvalidState);
        Assert.True(codec.TryDecode(buffer.AsSpan(), out var message, out _));
        sent.Writer.TryWrite(message);
        return Task.CompletedTask;
    }

    public override void Abort()
    {
        aborted = true;
        state = WebSocketState.Aborted;
    }

    public override Task CloseAsync(WebSocketCloseStatus status, string? description, CancellationToken cancellationToken) =>
        CloseOutputAsync(status, description, cancellationToken);

    public override Task CloseOutputAsync(WebSocketCloseStatus status, string? description, CancellationToken cancellationToken)
    {
        state = WebSocketState.Closed;
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
    }
}

internal sealed class QueueConnector(params WebSocket[] sockets) : IWebSocketConnector
{
    private readonly Queue<WebSocket> pending = new(sockets);

    public Task<WebSocket> ConnectAsync(Uri uri, CancellationToken cancellationToken)
    {
        lock (pending)
            return Task.FromResult(pending.Dequeue());
    }
}
