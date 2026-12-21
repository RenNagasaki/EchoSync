using EchoData.Dialogue;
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
    public PlayerName Player => PlayerName.FromFull(Full);
}
