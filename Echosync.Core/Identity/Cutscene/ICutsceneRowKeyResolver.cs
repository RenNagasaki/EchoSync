namespace Echosync.Core.Identity.Cutscene;

public interface ICutsceneRowKeyResolver
{
    string? Resolve(string normalizedText);

    void ObserveNpcRowKey(string rowKey);

    void ObserveChoice();

    void Reset();
}
