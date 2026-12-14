using Echosync.Core.Presentation;

namespace Echosync.DataClasses;

public sealed class ConfigurationSettingsStore : IConnectionSettingsStore
{
    private readonly Configuration _configuration;

    public ConfigurationSettingsStore(Configuration configuration)
    {
        _configuration = configuration;
    }

    public bool Enabled => _configuration.Enabled;

    public ConnectionSettings Stored => new(
        _configuration.SyncServer,
        _configuration.SyncChannel,
        _configuration.SyncPassword,
        _configuration.DisplayName,
        _configuration.CutsceneSkip);

    public void Save(ConnectionSettings settings)
    {
        _configuration.SyncServer = settings.ServerUrl;
        _configuration.SyncChannel = settings.Channel;
        _configuration.SyncPassword = settings.Password;
        _configuration.DisplayName = settings.DisplayName;
        _configuration.CutsceneSkip = settings.CutsceneSkip;
        _configuration.Save();
    }
}
