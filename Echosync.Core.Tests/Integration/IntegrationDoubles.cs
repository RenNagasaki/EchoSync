using System.Net.WebSockets;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Integration;

internal sealed class AbortableConnector : IWebSocketConnector
{
    private readonly ClientWebSocketConnector inner = new();
    private WebSocket? last;

    public async Task<WebSocket> ConnectAsync(Uri uri, CancellationToken cancellationToken)
    {
        var socket = await inner.ConnectAsync(uri, cancellationToken);
        Volatile.Write(ref last, socket);
        return socket;
    }

    public void Abort() => Volatile.Read(ref last)?.Abort();
}

// Records the messages the sync client sends and dequeues, on the consumer's thread.
internal sealed class RecordingTransport(ISyncTransport inner) : ISyncTransport
{
    private readonly List<ProtocolMessage> received = [];
    private readonly List<ProtocolMessage> sent = [];

    public IReadOnlyList<ProtocolMessage> Received => received;

    public IReadOnlyList<ProtocolMessage> Sent => sent;

    public TransportStatus Status => inner.Status;

    public void Start(string serverUrl) => inner.Start(serverUrl);

    public void Stop() => inner.Stop();

    public bool Send(ProtocolMessage message)
    {
        sent.Add(message);
        return inner.Send(message);
    }

    public bool TryDequeue(out TransportEvent transportEvent)
    {
        if (!inner.TryDequeue(out transportEvent))
            return false;
        if (transportEvent is TransportMessage { Message: var message })
            received.Add(message);
        return true;
    }

    public void Dispose() => inner.Dispose();
}

internal sealed class SilentLog : ICoreLog
{
    public void Debug(string method, string message)
    {
    }

    public void Info(string method, string message)
    {
    }

    public void Warning(string method, string message)
    {
    }

    public void Error(string method, string message)
    {
    }
}
