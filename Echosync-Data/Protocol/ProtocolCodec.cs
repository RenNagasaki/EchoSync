using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;

namespace Echosync.Data.Protocol;

public sealed class ProtocolCodec : IProtocolCodec
{
    public string Encode(ProtocolMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return JsonSerializer.Serialize(message, ProtocolJsonContext.Default.ProtocolMessage);
    }

    public bool TryDecode(string json, [NotNullWhen(true)] out ProtocolMessage? message, out ErrorCode errorCode)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (Encoding.UTF8.GetMaxByteCount(json.Length) > ProtocolLimits.MaxMessageBytes
            && Encoding.UTF8.GetByteCount(json) > ProtocolLimits.MaxMessageBytes)
            return Fail(out message, out errorCode);

        return TryDecode(Encoding.UTF8.GetBytes(json), out message, out errorCode);
    }

    public bool TryDecode(ReadOnlySpan<byte> utf8Json, [NotNullWhen(true)] out ProtocolMessage? message, out ErrorCode errorCode)
        => TryDecode(utf8Json, ProtocolLimits.MaxMessageBytes, out message, out errorCode);

    public bool TryDecode(ReadOnlySpan<byte> utf8Json, int maxBytes, [NotNullWhen(true)] out ProtocolMessage? message, out ErrorCode errorCode)
    {
        if (utf8Json.Length > maxBytes)
            return Fail(out message, out errorCode);

        ProtocolMessage? decoded;
        try
        {
            decoded = JsonSerializer.Deserialize(utf8Json, ProtocolJsonContext.Default.ProtocolMessage);
        }
        // An unknown or missing "type" falls back to the abstract base type, which throws NotSupportedException.
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return Fail(out message, out errorCode);
        }

        if (decoded is null || !HasValidKeys(decoded))
            return Fail(out message, out errorCode);

        message = decoded;
        errorCode = default;
        return true;
    }

    private static bool HasValidKeys(ProtocolMessage message) => message switch
    {
        DialogueEnterMessage enter => ProtocolLimits.IsValidKey(enter.NpcKey)
                                      && ProtocolLimits.IsValidKey(enter.EventKey)
                                      && ProtocolLimits.IsValidKey(enter.Language),
        LineMessage line => line.Kind != LineKind.Skip
                            && ProtocolLimits.IsValidKey(line.TextHash)
                            && ProtocolLimits.IsValidOptionalKey(line.LineKey),
        _ => true,
    };

    private static bool Fail(out ProtocolMessage? message, out ErrorCode errorCode)
    {
        message = null;
        errorCode = ErrorCode.BadMessage;
        return false;
    }
}
