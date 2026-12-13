using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Echosync.Data.Protocol;
using Echosync.Server.Sync;

namespace Echosync.Server.Hosting;

public interface ISyncConnection : ISyncClient
{
    // flushPending: send the queued messages before the close frame instead of dropping them.
    void Close(int code, string reason, bool flushPending);
}

internal interface IConnectionListener
{
    void OnMessage(ReadOnlySpan<byte> utf8Json);

    void OnInvalidMessage();

    void OnClosed();
}

internal sealed record CloseRequest(int Code, string Reason, bool FlushPending);

internal sealed class WebSocketConnection : ISyncConnection
{
    private readonly WebSocket socket;
    private readonly IProtocolCodec codec;
    private readonly TimeProvider timeProvider;
    private readonly EchosyncServerOptions options;
    private readonly Channel<ProtocolMessage> queue;
    private readonly TaskCompletionSource closeRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock closeGate = new();
    private CloseRequest? closeRequest;
    private ITimer? abortTimer;
    private bool finished;

    public WebSocketConnection(WebSocket socket, IProtocolCodec codec, TimeProvider timeProvider, EchosyncServerOptions options)
    {
        this.socket = socket;
        this.codec = codec;
        this.timeProvider = timeProvider;
        this.options = options;
        queue = Channel.CreateBounded<ProtocolMessage>(new BoundedChannelOptions(options.SendQueueCapacity)
        {
            SingleReader = true,
            FullMode = BoundedChannelFullMode.Wait,
        });
    }

    public CloseRequest? CloseRequest => Volatile.Read(ref closeRequest);

    public bool IsClosing => CloseRequest is not null;

    public void Enqueue(ProtocolMessage message)
    {
        if (IsClosing)
            return;
        if (!queue.Writer.TryWrite(message))
            Close(ProtocolCloseCodes.SendQueueOverflow, "Send queue overflow", flushPending: false);
    }

    public void Close(int code, string reason, bool flushPending)
    {
        lock (closeGate)
        {
            if (closeRequest is not null || finished)
                return;
            Volatile.Write(ref closeRequest, new CloseRequest(code, reason, flushPending));
            abortTimer = timeProvider.CreateTimer(_ => socket.Abort(), null, options.CloseTimeout, Timeout.InfiniteTimeSpan);
        }
        queue.Writer.TryComplete();
        closeRequested.TrySetResult();
    }

    public async Task RunAsync(IConnectionListener listener, CancellationToken shutdown)
    {
        using var idleTimer = timeProvider.CreateTimer(
            _ => Close(ProtocolCloseCodes.Idle, "Idle timeout", flushPending: false),
            null, options.IdleTimeout, Timeout.InfiniteTimeSpan);
        await using var shutdownRegistration = shutdown.Register(
            () => Close(ProtocolCloseCodes.ServerShutdown, "Server shutting down", flushPending: false));
        try
        {
            var sendTask = SendLoopAsync();
            var receiveTask = ReceiveLoopAsync(listener, idleTimer);
            await Task.WhenAny(receiveTask, closeRequested.Task);
            Close(ProtocolCloseCodes.Normal, string.Empty, flushPending: true);
            idleTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            listener.OnClosed();
            await sendTask;
            await receiveTask;
        }
        finally
        {
            lock (closeGate)
            {
                finished = true;
                abortTimer?.Dispose();
            }
        }
    }

    private async Task SendLoopAsync()
    {
        try
        {
            await foreach (var message in queue.Reader.ReadAllAsync())
            {
                if (CloseRequest is { FlushPending: false })
                    break;
                var payload = Encoding.UTF8.GetBytes(codec.Encode(message));
                await socket.SendAsync(payload, WebSocketMessageType.Text, true, CancellationToken.None);
            }

            if (CloseRequest is { } close && socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await socket.CloseOutputAsync((WebSocketCloseStatus)close.Code, close.Reason, CancellationToken.None);
        }
        catch (Exception e) when (IsConnectionLoss(e))
        {
        }
    }

    private async Task ReceiveLoopAsync(IConnectionListener listener, ITimer idleTimer)
    {
        var buffer = new byte[ProtocolLimits.MaxMessageBytes];
        var overflow = new byte[1024];
        try
        {
            while (true)
            {
                var count = 0;
                var oversize = false;
                ValueWebSocketReceiveResult result;
                do
                {
                    var discarding = oversize || count == buffer.Length;
                    result = await socket.ReceiveAsync(
                        discarding ? overflow.AsMemory() : buffer.AsMemory(count), CancellationToken.None);
                    if (result.MessageType == WebSocketMessageType.Close)
                        return;
                    if (discarding)
                        oversize |= result.Count > 0;
                    else
                        count += result.Count;
                } while (!result.EndOfMessage);

                if (IsClosing)
                    continue;
                idleTimer.Change(options.IdleTimeout, Timeout.InfiniteTimeSpan);
                if (oversize || result.MessageType != WebSocketMessageType.Text)
                    listener.OnInvalidMessage();
                else
                    listener.OnMessage(buffer.AsSpan(0, count));
            }
        }
        catch (Exception e) when (IsConnectionLoss(e))
        {
        }
    }

    private static bool IsConnectionLoss(Exception e) =>
        e is WebSocketException or OperationCanceledException or ObjectDisposedException or IOException;
}
