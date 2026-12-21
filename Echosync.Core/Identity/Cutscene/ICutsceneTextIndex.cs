namespace Echosync.Core.Identity.Cutscene;

public interface ICutsceneTextIndex
{
    int EntryCount { get; }

    IReadOnlyList<string> FindExact(string normalizedText);

    IReadOnlyList<string> FindPage(string normalizedPage);
}
