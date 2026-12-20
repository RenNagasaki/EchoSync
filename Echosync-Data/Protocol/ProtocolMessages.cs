using System.Text.Json.Serialization;

namespace Echosync.Data.Protocol;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HelloMessage), "hello")]
[JsonDerivedType(typeof(WelcomeMessage), "welcome")]
[JsonDerivedType(typeof(JoinMessage), "join")]
[JsonDerivedType(typeof(JoinedMessage), "joined")]
[JsonDerivedType(typeof(LeaveMessage), "leave")]
[JsonDerivedType(typeof(LocationMessage), "location")]
[JsonDerivedType(typeof(DialogueEnterMessage), "dialogueEnter")]
[JsonDerivedType(typeof(LineMessage), "line")]
[JsonDerivedType(typeof(ReadyMessage), "ready")]
[JsonDerivedType(typeof(ContinueWithoutWaitingMessage), "continueWithoutWaiting")]
[JsonDerivedType(typeof(DialogueExitMessage), "dialogueExit")]
[JsonDerivedType(typeof(SkipPromptMessage), "skipPrompt")]
[JsonDerivedType(typeof(CutsceneMessage), "cutscene")]
[JsonDerivedType(typeof(PingMessage), "ping")]
[JsonDerivedType(typeof(MembersMessage), "members")]
[JsonDerivedType(typeof(GroupStateMessage), "groupState")]
[JsonDerivedType(typeof(ReleaseMessage), "release")]
[JsonDerivedType(typeof(PongMessage), "pong")]
[JsonDerivedType(typeof(ErrorMessage), "error")]
public abstract record ProtocolMessage;

public sealed record ChannelSettings(CutsceneSkipMode CutsceneSkip);

public sealed record MemberInfo(string MemberId, string DisplayName, bool Connected);

public sealed record GroupMemberInfo(string MemberId, string DisplayName, bool Ready, bool Connected);

// LineIndex is null while the member has no reported line; it is that member's own counter.
public sealed record OtherParticipantInfo(string MemberId, string DisplayName, bool Connected, bool Released, int? LineIndex = null);

public sealed record HelloMessage(int Protocol, string ClientVersion) : ProtocolMessage;

public sealed record WelcomeMessage(int Protocol, string ServerVersion) : ProtocolMessage;

public sealed record JoinMessage(
    string Channel,
    string Password,
    string DisplayName,
    ChannelSettings? Settings = null,
    string? ResumeToken = null) : ProtocolMessage;

public sealed record JoinedMessage(
    string Channel,
    string MemberId,
    string ResumeToken,
    bool Resumed,
    ChannelSettings Settings) : ProtocolMessage;

public sealed record LeaveMessage : ProtocolMessage;

public sealed record LocationMessage(
    uint WorldId,
    uint TerritoryId,
    uint InstanceId,
    float X,
    float Y,
    float Z) : ProtocolMessage;

public sealed record DialogueEnterMessage(string NpcKey, string EventKey, string Language) : ProtocolMessage;

public sealed record LineMessage(int LineIndex, LineKind Kind, string TextHash, string? LineKey = null) : ProtocolMessage;

public sealed record ReadyMessage(int LineIndex, LineKind Kind) : ProtocolMessage;

public sealed record ContinueWithoutWaitingMessage(int LineIndex, LineKind Kind) : ProtocolMessage;

public sealed record DialogueExitMessage : ProtocolMessage;

public sealed record SkipPromptMessage(bool Open) : ProtocolMessage;

public sealed record CutsceneMessage(bool Active) : ProtocolMessage;

public sealed record PingMessage : ProtocolMessage;

public sealed record MembersMessage(IReadOnlyList<MemberInfo> Members) : ProtocolMessage;

public sealed record GroupStateMessage(
    int LineIndex,
    LineKind Kind,
    IReadOnlyList<GroupMemberInfo> Members,
    int NearbyCount,
    long? HoldUntil = null,
    IReadOnlyList<OtherParticipantInfo>? Others = null) : ProtocolMessage;

public sealed record ReleaseMessage(int LineIndex, LineKind Kind) : ProtocolMessage;

public sealed record PongMessage : ProtocolMessage;

// Kind names the rejected ready or continue for notReady, so a client with a line and a skip hold re-syncs the right one.
public sealed record ErrorMessage(ErrorCode Code, string Message, LineKind? Kind = null) : ProtocolMessage;
