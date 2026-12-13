using System.Text.Json.Serialization;

namespace Echosync.Data.Protocol;

[JsonConverter(typeof(StrictEnumConverter<ErrorCode>))]
public enum ErrorCode
{
    [JsonStringEnumMemberName("protocolMismatch")] ProtocolMismatch,
    [JsonStringEnumMemberName("authFailed")] AuthFailed,
    [JsonStringEnumMemberName("invalidChannel")] InvalidChannel,
    [JsonStringEnumMemberName("rateLimited")] RateLimited,
    [JsonStringEnumMemberName("notReady")] NotReady,
    [JsonStringEnumMemberName("notJoined")] NotJoined,
    [JsonStringEnumMemberName("badMessage")] BadMessage,
}

[JsonConverter(typeof(StrictEnumConverter<LineKind>))]
public enum LineKind
{
    [JsonStringEnumMemberName("line")] Line,
    [JsonStringEnumMemberName("choice")] Choice,
    [JsonStringEnumMemberName("skip")] Skip,
}

[JsonConverter(typeof(StrictEnumConverter<CutsceneSkipMode>))]
public enum CutsceneSkipMode
{
    [JsonStringEnumMemberName("free")] Free,
    [JsonStringEnumMemberName("synced")] Synced,
}

// Rejects numeric enum values, so only the documented names are valid on the wire.
public sealed class StrictEnumConverter<TEnum>() : JsonStringEnumConverter<TEnum>(null, allowIntegerValues: false)
    where TEnum : struct, Enum;
