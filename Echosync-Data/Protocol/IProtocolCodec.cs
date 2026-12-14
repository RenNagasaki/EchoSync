using System.Diagnostics.CodeAnalysis;

namespace Echosync.Data.Protocol;

public interface IProtocolCodec
{
    string Encode(ProtocolMessage message);

    bool TryDecode(string json, [NotNullWhen(true)] out ProtocolMessage? message, out ErrorCode errorCode);

    bool TryDecode(ReadOnlySpan<byte> utf8Json, [NotNullWhen(true)] out ProtocolMessage? message, out ErrorCode errorCode);

    bool TryDecode(ReadOnlySpan<byte> utf8Json, int maxBytes, [NotNullWhen(true)] out ProtocolMessage? message, out ErrorCode errorCode);
}
