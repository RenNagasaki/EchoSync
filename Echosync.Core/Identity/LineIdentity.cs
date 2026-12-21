using System.Security.Cryptography;
using System.Text;
using EchoData.Dialogue;
using Echosync.Data.Protocol;

namespace Echosync.Core.Identity;

public sealed class LineIdentity : ILineIdentity
{
    public string Normalize(string text, LocalCharacterName name) => DialogueText.Normalize(text, name.Player);

    public string TextHash(LineKind kind, IReadOnlyList<string> normalizedTexts) =>
        kind == LineKind.Skip ? string.Empty : Hash("text:" + string.Join('\n', normalizedTexts));

    public string? ResolveRowKey(IReadOnlyList<string> displayedTexts, IReadOnlyList<LineCandidate> candidates, LocalCharacterName name)
    {
        if (displayedTexts.Count == 0 || candidates.Count == 0)
            return null;

        var normalizedCandidates = candidates
            .Select(candidate => (candidate.RowKey, Text: Normalize(candidate.Text, name)))
            .ToList();

        var keys = new List<string>(displayedTexts.Count);
        foreach (var displayed in displayedTexts)
        {
            var key = ResolveSingle(Normalize(displayed, name), normalizedCandidates);
            if (key is null)
                return null;
            keys.Add(key);
        }

        return string.Join('\n', keys);
    }

    public string LineKey(string rowKey, int occurrence) => Hash($"key:{rowKey}#{occurrence}");

    private static string? ResolveSingle(string displayed, List<(string RowKey, string Text)> candidates)
    {
        if (displayed.Length == 0)
            return null;

        return UniqueRowKey(candidates.Where(c => string.Equals(c.Text, displayed, StringComparison.Ordinal)))
               ?? UniqueRowKey(candidates.Where(c => c.Text.Contains(displayed, StringComparison.Ordinal)));
    }

    private static string? UniqueRowKey(IEnumerable<(string RowKey, string Text)> matches)
    {
        var rowKeys = matches.Select(m => m.RowKey).Distinct(StringComparer.Ordinal).Take(2).ToList();
        return rowKeys.Count == 1 ? rowKeys[0] : null;
    }

    private static string Hash(string value)
    {
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(digest, 0, 8);
    }
}
