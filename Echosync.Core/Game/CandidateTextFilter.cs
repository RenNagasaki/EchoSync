namespace Echosync.Core.Game;

// Decides which evaluated sheet texts can be a Talk line at all.
public static class CandidateTextFilter
{
    // Developer placeholder of rows that are empty in English but filled in DE/FR/JA.
    public const string EmptyLabelPlaceholder = "\u7a7a\u30e9\u30d9\u30eb";

    public static bool IsSpeakable(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length > 0 && trimmed != EmptyLabelPlaceholder;
    }
}
