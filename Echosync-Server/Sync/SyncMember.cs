using Echosync.Data.Protocol;

namespace Echosync.Server.Sync;

internal readonly record struct LinePosition(int LineIndex, LineKind Kind, string TextHash, string? LineKey);

internal sealed class SyncMember(SyncChannel channel, string id, string resumeToken, string displayName)
{
    public SyncChannel Channel { get; } = channel;
    public string Id { get; } = id;
    public string ResumeToken { get; } = resumeToken;
    public string DisplayName { get; set; } = displayName;
    public ISyncClient? Client { get; set; }
    public bool Connected => Client is not null;

    public LocationMessage? Location { get; set; }
    public DateTimeOffset LocationAt { get; set; }

    public DialogueEnterMessage? Dialogue { get; set; }
    public LinePosition? Position { get; set; }
    public bool Ready { get; set; }
    public bool Released { get; set; }
    public bool SkipReleased { get; set; }

    public DateTimeOffset? HoldUntil { get; set; }
    public int HoldNearbyCount { get; set; }

    public void ClearDialogueProgress()
    {
        Position = null;
        Ready = false;
        Released = false;
        SkipReleased = false;
    }
}
