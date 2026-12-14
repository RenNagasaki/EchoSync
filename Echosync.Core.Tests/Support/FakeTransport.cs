using System.Collections.Concurrent;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Support;

public sealed class FakeTransport : ISyncTransport
{
    private readonly ConcurrentQueue<TransportEvent> inbox = new();

    public List<ProtocolMessage> Sent { get; } = [];

    public List<string> StartedUrls { get; } = [];

    public int StopCount { get; private set; }

    public bool Disposed { get; private set; }

    public TransportStatus Status { get; set; } = TransportStatus.Stopped;

    // Send succeeds only while connected, like the real transport.
    public bool AcceptsSends { get; set; }

    public void Start(string serverUrl)
    {
        StartedUrls.Add(serverUrl);
        Status = TransportStatus.Connecting;
    }

    public void Stop()
    {
        StopCount++;
        Status = TransportStatus.Stopped;
        AcceptsSends = false;
    }

    public bool Send(ProtocolMessage message)
    {
        if (!AcceptsSends)
            return false;
        Sent.Add(message);
        return true;
    }

    public bool TryDequeue(out TransportEvent transportEvent) => inbox.TryDequeue(out transportEvent!);

    public void Enqueue(TransportEvent transportEvent) => inbox.Enqueue(transportEvent);

    public void Connected(string serverVersion = "2.0.0")
    {
        Status = TransportStatus.Connected;
        AcceptsSends = true;
        inbox.Enqueue(new TransportConnected(serverVersion));
    }

    public void Receive(ProtocolMessage message) => inbox.Enqueue(new TransportMessage(message));

    public void Disconnected(DisconnectReason reason, bool willReconnect, TimeSpan? retryIn = null)
    {
        Status = willReconnect ? TransportStatus.WaitingToReconnect : TransportStatus.Stopped;
        AcceptsSends = false;
        inbox.Enqueue(new TransportDisconnected(reason, willReconnect, retryIn));
    }

    public void Dispose() => Disposed = true;
}
