using Echosync.Data.Protocol;

namespace Echosync.Server.Sync;

public interface ISyncClient
{
    // Called while the channel lock is held, so it must only queue the message and never block.
    void Enqueue(ProtocolMessage message);
}
