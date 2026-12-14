using System.Security.Cryptography;
using System.Text;
using Echosync.Data.Protocol;

namespace Echosync.Core.Identity;

public sealed class LineIdentity : ILineIdentity
{
    private const string NamePlaceholder = "<pc>";
    private const char SoftHyphen = '\u00AD';

    public string Normalize(string text, LocalCharacterName name)
    {
        var normalized = CollapseWhitespace(text);
        normalized = ReplaceName(normalized, CollapseWhitespace(name.Full));
        normalized = ReplaceName(normalized, name.Last);
        return ReplaceName(normalized, name.First);
    }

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

    private static string CollapseWhitespace(string text)
    {
        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var c in text)
        {
            if (c is '\r' or '\n' or SoftHyphen)
                continue;
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }
            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }
            builder.Append(c);
        }
        return builder.ToString();
    }

    private static string ReplaceName(string text, string name)
    {
        if (name.Length == 0)
            return text;

        var builder = new StringBuilder(text.Length);
        var copied = 0;
        var searchFrom = 0;
        while (searchFrom <= text.Length - name.Length)
        {
            var index = text.IndexOf(name, searchFrom, StringComparison.Ordinal);
            if (index < 0)
                break;

            var end = index + name.Length;
            if (IsBoundary(text, index - 1) && IsBoundary(text, end))
            {
                builder.Append(text, copied, index - copied).Append(NamePlaceholder);
                copied = end;
                searchFrom = end;
            }
            else
            {
                searchFrom = index + 1;
            }
        }

        return builder.Append(text, copied, text.Length - copied).ToString();
    }

    private static bool IsBoundary(string text, int index) =>
        index < 0 || index >= text.Length || !char.IsAsciiLetterOrDigit(text[index]);

    private static string Hash(string value)
    {
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(digest, 0, 8);
    }
}
