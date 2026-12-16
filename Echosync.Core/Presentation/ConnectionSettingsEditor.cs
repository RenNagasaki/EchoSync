using System.Text;
using Echosync.Core.Sync;
using Echosync.Data.Protocol;

namespace Echosync.Core.Presentation;

public interface IConnectionSettingsEditor
{
    // Raised after the draft was reset to newly loaded stored settings.
    event Action? DraftReplaced;

    ConnectionSettings Draft { get; }

    bool IsActive { get; }

    bool ConnectOffered { get; }

    bool ApplyOffered { get; }

    bool DisconnectOffered { get; }

    bool RevertOffered { get; }

    UiText? Notice { get; }

    void SetServerUrl(string value);

    void SetChannel(string value);

    void SetPassword(string value);

    void SetDisplayName(string value);

    void SetCutsceneSkip(CutsceneSkipMode value);

    void Connect();

    void Apply();

    void ConnectStored();

    void Disconnect();

    void Revert();
}

public sealed class ConnectionSettingsEditor : IConnectionSettingsEditor
{
    public const int MaxDisplayNameLength = ProtocolLimits.MaxDisplayNameLength;
    public const string InvalidPasswordKey = "The password must be 1-64 characters.";
    public const string SkipSavedKey = "Saved. The cutscene skip mode applies when a channel is created.";

    private readonly IConnectionSettingsStore store;
    private readonly ISyncClient client;

    public ConnectionSettingsEditor(IConnectionSettingsStore store, ISyncClient client)
    {
        this.store = store;
        this.client = client;
        Draft = store.Stored;
        store.StoredReplaced += OnStoredReplaced;
    }

    public event Action? DraftReplaced;

    public static IReadOnlyList<string> AllKeys { get; } = [ConnectionStatusView.InvalidChannelKey, InvalidPasswordKey, SkipSavedKey];

    public ConnectionSettings Draft { get; private set; }

    public bool IsActive => client.State.Status is SyncConnectionStatus.Connecting or SyncConnectionStatus.Joining
        or SyncConnectionStatus.Joined or SyncConnectionStatus.WaitingToReconnect;

    public bool ConnectOffered => store.Enabled && !IsActive;

    public bool ApplyOffered => store.Enabled && IsActive && Draft != store.Stored;

    public bool DisconnectOffered => IsActive;

    public bool RevertOffered => Draft != store.Stored;

    public UiText? Notice { get; private set; }

    public void SetServerUrl(string value) => Draft = Draft with { ServerUrl = value };

    public void SetChannel(string value) => Draft = Draft with { Channel = value };

    public void SetPassword(string value) => Draft = Draft with { Password = value };

    public void SetDisplayName(string value) => Draft = Draft with { DisplayName = Truncate(value, MaxDisplayNameLength) };

    public void SetCutsceneSkip(CutsceneSkipMode value) => Draft = Draft with { CutsceneSkip = value };

    public void Connect()
    {
        if (!ConnectOffered || !Validate(Draft))
            return;

        store.Save(Draft);
        client.Connect(ToOptions(Draft));
    }

    public void Apply()
    {
        if (!ApplyOffered || !Validate(Draft))
            return;

        var stored = store.Stored;
        var draft = Draft;
        store.Save(draft);

        if (!SameText(stored.ServerUrl, draft.ServerUrl) || !SameText(stored.Channel, draft.Channel))
        {
            client.Connect(ToOptions(draft));
        }
        else if (!SameText(stored.DisplayName, draft.DisplayName) || !SameText(stored.Password, draft.Password))
        {
            client.Disconnect();
            client.Connect(ToOptions(draft));
        }
        else
        {
            Notice = UiText.Key(SkipSavedKey);
        }
    }

    public void ConnectStored()
    {
        var stored = store.Stored;
        if (!store.Enabled || !Validate(stored))
            return;

        client.Connect(ToOptions(stored));
    }

    public void Disconnect()
    {
        Notice = null;
        client.Disconnect();
    }

    public void Revert()
    {
        Notice = null;
        Draft = store.Stored;
    }

    private void OnStoredReplaced()
    {
        Revert();
        DraftReplaced?.Invoke();
    }

    private bool Validate(ConnectionSettings settings)
    {
        Notice = !ProtocolLimits.IsValidChannel(settings.Channel) ? UiText.Key(ConnectionStatusView.InvalidChannelKey)
            : !ProtocolLimits.IsValidPassword(settings.Password) ? UiText.Key(InvalidPasswordKey)
            : null;
        return Notice is null;
    }

    private static bool SameText(string a, string b) => string.Equals(a, b, StringComparison.Ordinal);

    private static ChannelOptions ToOptions(ConnectionSettings settings) =>
        new(settings.ServerUrl, settings.Channel, settings.Password, settings.DisplayName, settings.CutsceneSkip);

    private static string Truncate(string value, int maxCharacters)
    {
        var result = new StringBuilder(value.Length);
        var count = 0;
        foreach (var rune in value.EnumerateRunes())
        {
            if (count == maxCharacters)
                break;
            result.Append(rune.ToString());
            count++;
        }
        return result.ToString();
    }
}
