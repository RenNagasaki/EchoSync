using Echosync.Core.Sync;

namespace Echosync.Core.Presentation;

public sealed record MemberRow(string MemberId, UiText Name, UiText? Marker, bool Connected, UiText ConnectionState);

public sealed record MemberListModel(IReadOnlyList<MemberRow> Rows, UiText? More);

public static class MemberListView
{
    public const int MaxRows = 24;
    public const string YouKey = "(you)";
    public const string ConnectedKey = "Connected";
    public const string DisconnectedKey = "Disconnected";

    public static IReadOnlyList<string> AllKeys { get; } =
        [MemberPresentation.AnonymousKey, MemberPresentation.MoreKey, YouKey, ConnectedKey, DisconnectedKey];

    public static MemberListModel Build(SyncClientState state)
    {
        var ordered = MemberPresentation
            .Order(state.Members, m => m.MemberId, m => m.DisplayName, state.MemberId)
            .ToList();

        var rows = ordered
            .Take(MaxRows)
            .Select(m => new MemberRow(
                m.MemberId,
                MemberPresentation.Name(m.DisplayName),
                string.Equals(m.MemberId, state.MemberId, StringComparison.Ordinal) ? UiText.Key(YouKey) : null,
                m.Connected,
                UiText.Key(m.Connected ? ConnectedKey : DisconnectedKey)))
            .ToList();

        var hidden = ordered.Count - rows.Count;
        return new MemberListModel(rows, hidden > 0 ? MemberPresentation.More(hidden) : null);
    }
}
