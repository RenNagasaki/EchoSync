using Echosync.Core.Presentation;
using Echosync.Core.Sync;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Presentation;

public class ConnectionSettingsEditorTests
{
    private static readonly ConnectionSettings Stored =
        new("wss://sync.example.org", "my-group_1", "pass-word-1", "Alice", CutsceneSkipMode.Free);

    private readonly RecordingSyncClient client = new();
    private readonly InMemorySettingsStore store = new(Stored);

    private ConnectionSettingsEditor NewEditor(SyncConnectionStatus status = SyncConnectionStatus.Disconnected)
    {
        client.State = SyncClientState.Initial with { Status = status };
        return new ConnectionSettingsEditor(store, client);
    }

    private static ChannelOptions OptionsOf(ConnectionSettings s) => new(s.ServerUrl, s.Channel, s.Password, s.DisplayName, s.CutsceneSkip);

    [Fact]
    public void InputCompletion_ChangesDraftOnly()
    {
        var editor = NewEditor(SyncConnectionStatus.Joined);

        editor.SetServerUrl("wss://other.example.org");
        editor.SetChannel("other");
        editor.SetPassword("secret-2");
        editor.SetDisplayName("Bob");
        editor.SetCutsceneSkip(CutsceneSkipMode.Synced);

        Assert.Empty(client.Calls);
        Assert.Equal(Stored, store.Stored);
        Assert.Equal(0, store.SaveCount);
        Assert.Equal(new ConnectionSettings("wss://other.example.org", "other", "secret-2", "Bob", CutsceneSkipMode.Synced), editor.Draft);
    }

    [Fact]
    public void Connect_WritesDraftAndConnectsOnce()
    {
        var editor = NewEditor();
        editor.SetChannel("new-chan");

        editor.Connect();

        var expected = Stored with { Channel = "new-chan" };
        Assert.Equal(expected, store.Stored);
        Assert.Equal(["Connect"], client.Calls);
        Assert.Equal([OptionsOf(expected)], client.Connects);
    }

    [Fact]
    public void Joined_ChannelOnlyChange_OneConnectNoDisconnect()
    {
        var editor = NewEditor(SyncConnectionStatus.Joined);
        editor.SetChannel("new-chan");

        Assert.True(editor.ApplyOffered);
        editor.Apply();

        Assert.Equal(["Connect"], client.Calls);
        Assert.Equal([OptionsOf(Stored with { Channel = "new-chan" })], client.Connects);
        Assert.Equal(Stored with { Channel = "new-chan" }, store.Stored);
    }

    [Fact]
    public void Joined_ChannelAndDisplayNameChange_OneConnectNoDisconnect()
    {
        var editor = NewEditor(SyncConnectionStatus.Joined);
        editor.SetChannel("new-chan");
        editor.SetDisplayName("Bob");

        editor.Apply();

        Assert.Equal(["Connect"], client.Calls);
        Assert.Equal([OptionsOf(Stored with { Channel = "new-chan", DisplayName = "Bob" })], client.Connects);
    }

    [Fact]
    public void Joined_DisplayNameChange_DisconnectThenConnect()
    {
        var editor = NewEditor(SyncConnectionStatus.Joined);
        editor.SetDisplayName("Bob");

        editor.Apply();

        Assert.Equal(["Disconnect", "Connect"], client.Calls);
        Assert.Equal([OptionsOf(Stored with { DisplayName = "Bob" })], client.Connects);
    }

    [Fact]
    public void Joined_PasswordChange_DisconnectThenConnect()
    {
        var editor = NewEditor(SyncConnectionStatus.WaitingToReconnect);
        editor.SetPassword("other-pass");

        editor.Apply();

        Assert.Equal(["Disconnect", "Connect"], client.Calls);
        Assert.Equal([OptionsOf(Stored with { Password = "other-pass" })], client.Connects);
    }

    [Fact]
    public void Joined_ServerChange_OneConnect()
    {
        var editor = NewEditor(SyncConnectionStatus.Joined);
        editor.SetServerUrl("wss://other.example.org");
        editor.SetDisplayName("Bob");

        editor.Apply();

        Assert.Equal(["Connect"], client.Calls);
        Assert.Equal([OptionsOf(Stored with { ServerUrl = "wss://other.example.org", DisplayName = "Bob" })], client.Connects);
    }

    [Fact]
    public void Joined_SkipOnlyChange_SavesWithoutClientCall_AndSaysWhenItApplies()
    {
        var editor = NewEditor(SyncConnectionStatus.Joined);
        editor.SetCutsceneSkip(CutsceneSkipMode.Synced);

        editor.Apply();

        Assert.Empty(client.Calls);
        Assert.Equal(Stored with { CutsceneSkip = CutsceneSkipMode.Synced }, store.Stored);
        Assert.Equal(UiText.Key("Saved. The cutscene skip mode applies when a channel is created."), editor.Notice);
        Assert.False(editor.ApplyOffered);
    }

    [Fact]
    public void Joined_NoChange_ApplyNotOffered_AndDoesNothing()
    {
        var editor = NewEditor(SyncConnectionStatus.Joined);

        Assert.False(editor.ApplyOffered);
        Assert.False(editor.ConnectOffered);
        Assert.True(editor.DisconnectOffered);
        editor.Apply();

        Assert.Empty(client.Calls);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Failed_ConnectOfferedApplyNot()
    {
        var editor = NewEditor(SyncConnectionStatus.Failed);
        editor.SetChannel("new-chan");

        Assert.True(editor.ConnectOffered);
        Assert.False(editor.ApplyOffered);
        Assert.False(editor.DisconnectOffered);
        editor.Apply();

        Assert.Empty(client.Calls);
    }

    [Theory]
    [InlineData(SyncConnectionStatus.Connecting)]
    [InlineData(SyncConnectionStatus.Joining)]
    [InlineData(SyncConnectionStatus.Joined)]
    [InlineData(SyncConnectionStatus.WaitingToReconnect)]
    public void Active_ConnectNotOffered_AndDoesNothing(SyncConnectionStatus status)
    {
        var editor = NewEditor(status);

        Assert.True(editor.IsActive);
        Assert.False(editor.ConnectOffered);
        editor.Connect();

        Assert.Empty(client.Calls);
    }

    [Fact]
    public void Disabled_ConnectApplyAndConnectStoredCallNothing()
    {
        store.Enabled = false;
        var idle = NewEditor();
        idle.SetChannel("new-chan");
        idle.Connect();
        idle.ConnectStored();

        var active = NewEditor(SyncConnectionStatus.Joined);
        active.SetChannel("new-chan");
        active.Apply();

        Assert.Empty(client.Calls);
        Assert.Equal(Stored, store.Stored);
        Assert.False(idle.ConnectOffered);
        Assert.False(active.ApplyOffered);
    }

    [Fact]
    public void ConnectStored_ConnectsWithStoredValuesNotTheDraft()
    {
        var editor = NewEditor();
        editor.SetChannel("draft-only");

        editor.ConnectStored();

        Assert.Equal([OptionsOf(Stored)], client.Connects);
        Assert.Equal(Stored, store.Stored);
    }

    [Fact]
    public void Revert_RestoresStoredValues()
    {
        var editor = NewEditor(SyncConnectionStatus.Joined);
        editor.SetChannel("new-chan");
        editor.SetPassword("x");

        editor.Revert();

        Assert.Equal(Stored, editor.Draft);
        Assert.False(editor.RevertOffered);
        Assert.Empty(client.Calls);
    }

    [Fact]
    public void InvalidChannel_NoClientCall_ConfigUnchanged_ValidationKey()
    {
        var editor = NewEditor();
        editor.SetChannel("bad channel!");

        editor.Connect();

        Assert.Empty(client.Calls);
        Assert.Equal(Stored, store.Stored);
        Assert.Equal(UiText.Key("The channel name must be 1-32 characters of A-Z, a-z, 0-9, _ or -."), editor.Notice);
    }

    [Fact]
    public void InvalidChannelOnApply_NoClientCall_ConfigUnchanged()
    {
        var editor = NewEditor(SyncConnectionStatus.Joined);
        editor.SetChannel("");

        editor.Apply();

        Assert.Empty(client.Calls);
        Assert.Equal(Stored, store.Stored);
        Assert.Equal(UiText.Key("The channel name must be 1-32 characters of A-Z, a-z, 0-9, _ or -."), editor.Notice);
    }

    [Fact]
    public void InvalidPassword_NoClientCall_PasswordKey()
    {
        var editor = NewEditor();
        editor.SetPassword("");

        editor.Connect();

        Assert.Empty(client.Calls);
        Assert.Equal(Stored, store.Stored);
        Assert.Equal(UiText.Key("The password must be 1-64 characters."), editor.Notice);
    }

    [Fact]
    public void ValidConnectAfterInvalid_ClearsNotice()
    {
        var editor = NewEditor();
        editor.SetChannel("bad channel!");
        editor.Connect();
        editor.SetChannel("good");

        editor.Connect();

        Assert.Null(editor.Notice);
        Assert.Equal(["Connect"], client.Calls);
    }

    [Fact]
    public void DisplayName_LimitedTo24Characters()
    {
        var editor = NewEditor();

        editor.SetDisplayName("ABCDEFGHIJKLMNOPQRSTUVWXYZ");

        Assert.Equal("ABCDEFGHIJKLMNOPQRSTUVWX", editor.Draft.DisplayName);
    }

    [Fact]
    public void DisplayName_CountsSurrogatePairsAsOneCharacter()
    {
        var editor = NewEditor();
        var emoji = char.ConvertFromUtf32(0x1F600);

        editor.SetDisplayName(string.Concat(Enumerable.Repeat(emoji, 30)));

        Assert.Equal(string.Concat(Enumerable.Repeat(emoji, 24)), editor.Draft.DisplayName);
    }

    [Fact]
    public void Disconnect_CallsClientDisconnect()
    {
        var editor = NewEditor(SyncConnectionStatus.Joined);

        editor.Disconnect();

        Assert.Equal(["Disconnect"], client.Calls);
    }

    [Fact]
    public void StoredReplaced_ResetsTheDraftAndNoticeToTheNewCharactersSettings()
    {
        var editor = NewEditor();
        var replacedCount = 0;
        editor.DraftReplaced += () => replacedCount++;
        editor.SetChannel("bad channel name!");
        editor.Connect();
        Assert.NotNull(editor.Notice);
        var otherCharacter = new ConnectionSettings("ws://other.example.org:2053", "alts", "pw-2", "Bob", CutsceneSkipMode.Synced);

        store.Replace(otherCharacter);

        Assert.Equal(otherCharacter, editor.Draft);
        Assert.Null(editor.Notice);
        Assert.False(editor.RevertOffered);
        Assert.Equal(1, replacedCount);
    }
}
