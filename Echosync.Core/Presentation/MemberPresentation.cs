namespace Echosync.Core.Presentation;

public static class MemberPresentation
{
    public const string AnonymousKey = "Anonymous";
    public const string MoreKey = "+{0} more";

    public static UiText Name(string? displayName) =>
        string.IsNullOrWhiteSpace(displayName) ? UiText.Key(AnonymousKey) : UiText.Plain(displayName);

    public static UiText More(int hidden) => UiText.Key(MoreKey, UiText.Number(hidden));

    public static IEnumerable<T> Order<T>(IEnumerable<T> items, Func<T, string> memberId, Func<T, string> displayName, string? ownMemberId) =>
        items
            .OrderBy(item => ownMemberId is not null && string.Equals(memberId(item), ownMemberId, StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(displayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(memberId, StringComparer.Ordinal);
}
