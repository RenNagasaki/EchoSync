using Echosync.Data.Protocol;

namespace Echosync.Core.Presentation;

public sealed record ConnectionSettings(
    string ServerUrl,
    string Channel,
    string Password,
    string DisplayName,
    CutsceneSkipMode CutsceneSkip);

public interface IConnectionSettingsStore
{
    bool Enabled { get; }

    ConnectionSettings Stored { get; }

    void Save(ConnectionSettings settings);
}
