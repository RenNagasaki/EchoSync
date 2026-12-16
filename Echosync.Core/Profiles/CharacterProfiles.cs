using Echosync.Core.Presentation;

namespace Echosync.Core.Profiles;

public interface ICharacterProfiles : IConnectionSettingsStore
{
    bool HasActiveCharacter { get; }

    bool ConnectAtStart { get; }

    void SetConnectAtStart(bool value);

    void Activate(ulong contentId);

    void Deactivate();
}

// The connection settings of the logged-in character; without one nothing is stored and nothing can connect.
public sealed class CharacterProfiles : ICharacterProfiles
{
    private readonly ISharedSettings shared;
    private readonly IProfileFileStore files;
    private ulong? activeId;
    private ConnectionProfile? active;

    public CharacterProfiles(ISharedSettings shared, IProfileFileStore files)
    {
        this.shared = shared;
        this.files = files;
    }

    public event Action? StoredReplaced;

    public bool HasActiveCharacter => active is not null;

    public bool Enabled => shared.Enabled && HasActiveCharacter;

    public ConnectionSettings Stored => (active ?? NewProfile()).Settings;

    public bool ConnectAtStart => active?.ConnectAtStart ?? false;

    public void Activate(ulong contentId)
    {
        if (activeId == contentId)
            return;

        var profile = files.Read(contentId);
        if (profile is null)
        {
            profile = NewProfile();
            files.Write(contentId, profile);
        }

        activeId = contentId;
        active = profile;
        StoredReplaced?.Invoke();
    }

    public void Deactivate()
    {
        if (activeId is null)
            return;

        activeId = null;
        active = null;
        StoredReplaced?.Invoke();
    }

    public void Save(ConnectionSettings settings)
    {
        if (active is { } profile)
            Store(profile with { Settings = settings });
    }

    public void SetConnectAtStart(bool value)
    {
        if (active is { } profile)
            Store(profile with { ConnectAtStart = value });
    }

    private void Store(ConnectionProfile profile)
    {
        active = profile;
        files.Write(activeId!.Value, profile);
    }

    private ConnectionProfile NewProfile()
    {
        var template = shared.Template;
        return template with { Settings = template.Settings with { DisplayName = string.Empty } };
    }
}
