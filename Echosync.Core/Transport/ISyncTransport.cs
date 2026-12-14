using Echosync.Data.Protocol;

namespace Echosync.Core.Transport;

public interface ISyncTransport : IDisposable
{
    // For display only; consumers derive their connection state from dequeued events.
    TransportStatus Status { get; }

    void Start(string serverUrl);

    void Stop();

    bool Send(ProtocolMessage message);

    bool TryDequeue(out TransportEvent transportEvent);
}
