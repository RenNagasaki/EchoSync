using System.Collections.Generic;
using System.Threading.Tasks;
using EchoData.Dialogue;
using Echosync.Core.Identity.Cutscene;

namespace Echosync.Game;

public sealed class CutsceneTextIndexAdapter : ICutsceneTextIndex
{
    private readonly ICutsceneTextLookup _lookup;

    public CutsceneTextIndexAdapter(ICutsceneTextLookup lookup)
    {
        _lookup = lookup;
    }

    public int EntryCount => _lookup.EntryCount;

    public IReadOnlyList<string> FindExact(string normalizedText) => _lookup.FindRowKeysNormalized(normalizedText);

    public IReadOnlyList<string> FindPage(string normalizedPage) => _lookup.FindRowKeysForPageNormalized(normalizedPage);

    public static async Task<ICutsceneTextIndex> Adapt(Task<ICutsceneTextLookup> ready) =>
        new CutsceneTextIndexAdapter(await ready.ConfigureAwait(false));
}
