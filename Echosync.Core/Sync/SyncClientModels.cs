using Echosync.Core.Identity;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Sync;

public sealed record ChannelOptions(
    string ServerUrl,
    string Channel,
    string Password,
    string DisplayName,
    CutsceneSkipMode CutsceneSkip);

public sealed record LocationSnapshot(uint WorldId, uint TerritoryId, uint InstanceId, float X, float Y, float Z);

public sealed record DialogueInfo(string NpcKey, string EventKey, string Language, LocalCharacterName Character);

// Talk: one text; choice: the option texts.
public sealed record LineInput(LineKind Kind, IReadOnlyList<string> Texts, IReadOnlyList<LineCandidate> Candidates);

public sealed record LinePosition(int LineIndex, LineKind Kind);

public enum AdvanceDecision
{
    Proceed,
    Hold,
}

public enum SyncConnectionStatus
{
    Disconnected,
    Connecting,
    Joining,
    Joined,
    WaitingToReconnect,
    Failed,
}

public sealed record SyncError(ErrorCode? Code, DisconnectReason? Reason, string Message);

public sealed record GroupSummary(
    int ReadyCount,
    int Total,
    DateTimeOffset? HoldUntil,
    IReadOnlyList<GroupMemberInfo> Members,
    int NearbyCount,
    IReadOnlyList<OtherParticipantInfo> Others);

public sealed record SyncClientState(
    SyncConnectionStatus Status,
    SyncError? LastError,
    string? Channel,
    string? MemberId,
    ChannelSettings? Settings,
    IReadOnlyList<MemberInfo> Members,
    GroupSummary? OwnGroup,
    bool Holding,
    LinePosition? CurrentPosition,
    bool SkipPromptOpen = false,
    LinePosition? SkipHold = null,
    GroupSummary? SkipGroup = null)
{
    public static SyncClientState Initial { get; } =
        new(SyncConnectionStatus.Disconnected, null, null, null, null, [], null, false, null);
}
