using Echosync.Data.Protocol;

namespace Echosync.Server.Sync;

internal sealed class OutputBuffer
{
    private readonly List<(ISyncClient Client, OutboundMessage Output)> entries = [];

    public void Send(SyncMember member, ProtocolMessage message)
    {
        if (member.Client is { } client)
            entries.Add((client, new OutboundMessage(member.Id, message)));
    }

    public bool HasMessageFor(SyncMember member, Type messageType) =>
        entries.Exists(e => e.Output.MemberId == member.Id && e.Output.Message.GetType() == messageType);

    public IReadOnlyList<OutboundMessage> Flush()
    {
        foreach (var (client, output) in entries)
            client.Enqueue(output.Message);
        return entries.ConvertAll(e => e.Output);
    }
}
