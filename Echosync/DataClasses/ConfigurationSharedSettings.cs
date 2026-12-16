using Echosync.Core.Presentation;
using Echosync.Core.Profiles;

namespace Echosync.DataClasses;

// The connection fields of Configuration are no longer edited: they only seed new character profiles.
public sealed class ConfigurationSharedSettings : ISharedSettings
{
    private readonly Configuration _configuration;

    public ConfigurationSharedSettings(Configuration configuration)
    {
        _configuration = configuration;
    }

    public bool Enabled => _configuration.Enabled;

    public ConnectionProfile Template => new(
        new ConnectionSettings(
            _configuration.SyncServer,
            _configuration.SyncChannel,
            _configuration.SyncPassword,
            _configuration.DisplayName,
            _configuration.CutsceneSkip),
        _configuration.ConnectAtStart);
}
