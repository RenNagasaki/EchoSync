using Echosync.Data.Protocol;

namespace Echosync.Server.Sync;

public sealed record OutboundMessage(string MemberId, ProtocolMessage Message);

public sealed record JoinResult(
    string? MemberId,
    bool Resumed,
    ISyncClient? ReplacedClient,
    ErrorMessage? Failure,
    IReadOnlyList<OutboundMessage> Outputs)
{
    public bool Succeeded => Failure is null;

    public static JoinResult Failed(ErrorCode code, string message) =>
        new(null, false, null, new ErrorMessage(code, message), []);
}

public sealed record ChannelSummary(string Name, ChannelSettings Settings, int MemberCount, int ConnectedCount);
