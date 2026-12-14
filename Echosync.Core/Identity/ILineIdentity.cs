using Echosync.Data.Protocol;

namespace Echosync.Core.Identity;

public interface ILineIdentity
{
    string Normalize(string text, LocalCharacterName name);

    string TextHash(LineKind kind, IReadOnlyList<string> normalizedTexts);

    string? ResolveRowKey(IReadOnlyList<string> displayedTexts, IReadOnlyList<LineCandidate> candidates, LocalCharacterName name);

    string LineKey(string rowKey, int occurrence);
}

// RowKey format: "<sheet name as passed to IDataManager>/<row id>".
public sealed record LineCandidate(string RowKey, string Text);

public sealed record LocalCharacterName(string Full)
{
    public string First => Split().First;

    public string Last => Split().Last;

    private (string First, string Last) Split()
    {
        var trimmed = Full.Trim();
        var space = trimmed.IndexOf(' ');
        return space < 0 ? (trimmed, string.Empty) : (trimmed[..space], trimmed[(space + 1)..].Trim());
    }
}
