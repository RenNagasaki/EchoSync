using Echosync.Core.Identity.Cutscene;

namespace Echosync.Core.Tests.Identity.Cutscene;

internal sealed class FakeCutsceneTextIndex : ICutsceneTextIndex
{
    private readonly Dictionary<string, string[]> exact = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string[]> pages = new(StringComparer.Ordinal);

    public int EntryCount { get; init; }

    public FakeCutsceneTextIndex Exact(string text, params string[] keys)
    {
        exact[text] = keys;
        return this;
    }

    public FakeCutsceneTextIndex Page(string text, params string[] keys)
    {
        pages[text] = keys;
        return this;
    }

    public IReadOnlyList<string> FindExact(string normalizedText) =>
        exact.TryGetValue(normalizedText, out var keys) ? keys : [];

    public IReadOnlyList<string> FindPage(string normalizedPage) =>
        pages.TryGetValue(normalizedPage, out var keys) ? keys : [];
}

internal sealed class SwitchableIndexSource(ICutsceneTextIndex? current) : ICutsceneTextIndexSource
{
    public ICutsceneTextIndex? Current { get; set; } = current;
}
