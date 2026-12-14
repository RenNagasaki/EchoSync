using Echosync.Core.Sync;
using Echosync.Data.Protocol;

namespace Echosync.Core.Presentation;

public enum OverlayKind
{
    Talk,
    SkipPrompt,
}

public enum OverlayMemberState
{
    Ready,
    Waiting,
    Disconnected,
}

public sealed record OverlayRow(string MemberId, UiText Name, OverlayMemberState State, bool IsSelf);

public sealed record SyncOverlayModel(
    bool Visible,
    OverlayKind Kind,
    IReadOnlyList<OverlayRow> Rows,
    UiText? More,
    UiText? ReadyCount,
    IReadOnlyList<UiText> Behind,
    IReadOnlyList<UiText> Ahead,
    IReadOnlyList<UiText> Elsewhere,
    IReadOnlyList<UiText> OthersLines,
    UiText? StartHold,
    bool ContinueEnabled)
{
    public static SyncOverlayModel Hidden { get; } = new(false, OverlayKind.Talk, [], null, null, [], [], [], [], null, false);

    public bool Equals(SyncOverlayModel? other) =>
        other is not null
        && Visible == other.Visible
        && Kind == other.Kind
        && Rows.SequenceEqual(other.Rows)
        && Equals(More, other.More)
        && Equals(ReadyCount, other.ReadyCount)
        && Behind.SequenceEqual(other.Behind)
        && Ahead.SequenceEqual(other.Ahead)
        && Elsewhere.SequenceEqual(other.Elsewhere)
        && OthersLines.SequenceEqual(other.OthersLines)
        && Equals(StartHold, other.StartHold)
        && ContinueEnabled == other.ContinueEnabled;

    public override int GetHashCode() => HashCode.Combine(Visible, Kind, Rows.Count, ReadyCount, StartHold, ContinueEnabled);
}

public interface ISyncOverlayView
{
    SyncOverlayModel Build(SyncClientState state);
}

public sealed class SyncOverlayView : ISyncOverlayView
{
    public const int MaxRows = 8;
    public const int MaxHoldSeconds = 5;
    public const string ReadyCountKey = "{0}/{1} ready";
    public const string BehindKey = "Behind: {0}";
    public const string AheadKey = "Ahead: {0}";
    public const string ElsewhereKey = "Elsewhere in this dialogue: {0}";
    public const string StartHoldKey = "Waiting for {0} nearby players: {1} s";
    public const string ContinueKey = "Continue without waiting";

    private readonly TimeProvider time;

    public SyncOverlayView(TimeProvider time)
    {
        this.time = time;
    }

    public static IReadOnlyList<string> AllKeys { get; } =
    [
        MemberPresentation.AnonymousKey, MemberPresentation.MoreKey, ReadyCountKey, BehindKey, AheadKey, ElsewhereKey,
        StartHoldKey, ContinueKey,
    ];

    public SyncOverlayModel Build(SyncClientState state)
    {
        if (state.Status != SyncConnectionStatus.Joined || state.CurrentPosition is not { } position || state.OwnGroup is not { } group)
            return SyncOverlayModel.Hidden;

        var ordered = MemberPresentation
            .Order(group.Members, m => m.MemberId, m => m.DisplayName, state.MemberId)
            .ToList();
        var rows = ordered
            .Take(MaxRows)
            .Select(m => new OverlayRow(
                m.MemberId,
                MemberPresentation.Name(m.DisplayName),
                StateOf(m),
                string.Equals(m.MemberId, state.MemberId, StringComparison.Ordinal)))
            .ToList();
        var hidden = ordered.Count - rows.Count;

        var others = MemberPresentation.Order(group.Others, o => o.MemberId, o => o.DisplayName, null).ToList();
        var behind = Names(others.Where(o => o.LineIndex is not { } line || line < position.LineIndex));
        var ahead = Names(others.Where(o => o.LineIndex is { } line && (line > position.LineIndex || (line == position.LineIndex && o.Released))));
        var elsewhere = Names(others.Where(o => o.LineIndex == position.LineIndex && !o.Released));

        var othersLines = new List<UiText>();
        AddLine(othersLines, BehindKey, behind);
        AddLine(othersLines, AheadKey, ahead);
        AddLine(othersLines, ElsewhereKey, elsewhere);

        return new SyncOverlayModel(
            true,
            position.Kind == LineKind.Skip ? OverlayKind.SkipPrompt : OverlayKind.Talk,
            rows,
            hidden > 0 ? MemberPresentation.More(hidden) : null,
            UiText.Key(ReadyCountKey, UiText.Number(group.ReadyCount), UiText.Number(group.Total)),
            behind,
            ahead,
            elsewhere,
            othersLines,
            StartHoldText(group),
            state.Holding && (group.HoldUntil is not null || group.Members.Any(m => !m.Ready)));
    }

    private UiText? StartHoldText(GroupSummary group)
    {
        if (group.HoldUntil is not { } until)
            return null;

        var remaining = until - time.GetUtcNow();
        if (remaining <= TimeSpan.Zero)
            return null;

        var seconds = (int)Math.Min(MaxHoldSeconds, Math.Ceiling(remaining.TotalSeconds));
        return UiText.Key(StartHoldKey, UiText.Number(group.NearbyCount), UiText.Number(seconds));
    }

    private static OverlayMemberState StateOf(GroupMemberInfo member) =>
        !member.Connected ? OverlayMemberState.Disconnected
        : member.Ready ? OverlayMemberState.Ready
        : OverlayMemberState.Waiting;

    private static List<UiText> Names(IEnumerable<OtherParticipantInfo> others) =>
        others.Select(o => MemberPresentation.Name(o.DisplayName)).ToList();

    private static void AddLine(List<UiText> lines, string key, IReadOnlyList<UiText> names)
    {
        if (names.Count > 0)
            lines.Add(UiText.Key(key, UiText.List(names)));
    }
}
