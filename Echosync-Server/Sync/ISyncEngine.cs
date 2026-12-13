using Echosync.Data.Protocol;

namespace Echosync.Server.Sync;

public interface ISyncEngine
{
    JoinResult Join(ISyncClient client, JoinMessage message);

    IReadOnlyList<OutboundMessage> Handle(ISyncClient client, ProtocolMessage message);

    IReadOnlyList<OutboundMessage> Disconnect(ISyncClient client);

    IReadOnlyList<OutboundMessage> Tick();

    IReadOnlyList<ChannelSummary> GetChannels();
}
