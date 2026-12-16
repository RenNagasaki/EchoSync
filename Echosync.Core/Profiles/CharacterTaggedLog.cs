using Echosync.Core.Presentation;

namespace Echosync.Core.Profiles;

// Two game instances can share one Dalamud log; the display name tells their lines apart.
public sealed class CharacterTaggedLog(ICoreLog inner, IConnectionSettingsStore settings) : ICoreLog
{
    public void Debug(string method, string message) => inner.Debug(method, Tag(message));

    public void Info(string method, string message) => inner.Info(method, Tag(message));

    public void Error(string method, string message) => inner.Error(method, Tag(message));

    private string Tag(string message)
    {
        var name = settings.Stored.DisplayName;
        return string.IsNullOrWhiteSpace(name) ? message : $"[{name}] {message}";
    }
}
