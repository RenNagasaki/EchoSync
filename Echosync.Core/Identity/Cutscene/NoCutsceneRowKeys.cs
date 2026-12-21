namespace Echosync.Core.Identity.Cutscene;

public sealed class NoCutsceneRowKeys : ICutsceneRowKeyResolver
{
    public static NoCutsceneRowKeys Instance { get; } = new();

    private NoCutsceneRowKeys()
    {
    }

    public string? Resolve(string normalizedText) => null;

    public void ObserveNpcRowKey(string rowKey)
    {
    }

    public void ObserveChoice()
    {
    }

    public void Reset()
    {
    }
}
