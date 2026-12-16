using Echosync.Core.Presentation;
using Echosync.Core.Profiles;
using Echosync.Core.Tests.Integration;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Profiles;

public sealed class CharacterProfilesTests : IDisposable
{
    private const ulong Alice = 4001;
    private const ulong Bob = 4002;

    private static readonly ConnectionProfile Shared = new(
        new ConnectionSettings("wss://sync.example.org", "group-1", "secret-1", "Old Name", CutsceneSkipMode.Synced),
        ConnectAtStart: true);

    private static readonly ConnectionProfile NewCharacter = Shared with { Settings = Shared.Settings with { DisplayName = "" } };

    private readonly string directory = Path.Combine(Path.GetTempPath(), "echosync-profiles-" + Guid.NewGuid().ToString("N"));
    private readonly FakeSharedSettings shared = new(Shared);

    public void Dispose()
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public void Activate_NewCharacter_StartsFromTheSharedSettingsWithAnEmptyNameAndWritesItsFile()
    {
        var profiles = NewProfiles();

        profiles.Activate(Alice);

        Assert.Equal(NewCharacter.Settings, profiles.Stored);
        Assert.True(profiles.ConnectAtStart);
        Assert.Equal(NewCharacter, NewFiles().Read(Alice));
    }

    [Fact]
    public void Activate_CharacterWithAFile_LoadsThatProfile()
    {
        var saved = new ConnectionProfile(
            new ConnectionSettings("ws://other.example.org:2053", "alts", "pw-2", "Alice", CutsceneSkipMode.Free), false);
        NewFiles().Write(Alice, saved);

        var profiles = NewProfiles();
        profiles.Activate(Alice);

        Assert.Equal(saved.Settings, profiles.Stored);
        Assert.False(profiles.ConnectAtStart);
    }

    [Fact]
    public void Save_ChangesOnlyTheActiveCharacter()
    {
        var profiles = NewProfiles();
        profiles.Activate(Alice);
        var aliceSettings = Shared.Settings with { Channel = "alice-group", DisplayName = "Alice" };
        profiles.Save(aliceSettings);

        profiles.Activate(Bob);

        Assert.Equal(NewCharacter.Settings, profiles.Stored);
        Assert.Equal(aliceSettings, NewFiles().Read(Alice)!.Settings);
    }

    [Fact]
    public void TwoInstancesOnOneDirectory_WithDifferentCharacters_KeepEachOthersChanges()
    {
        var first = NewProfiles();
        var second = NewProfiles();
        first.Activate(Alice);
        second.Activate(Bob);

        first.Save(Shared.Settings with { DisplayName = "Alice 1" });
        second.Save(Shared.Settings with { DisplayName = "Bob 1" });
        first.Save(Shared.Settings with { DisplayName = "Alice 2" });
        second.SetConnectAtStart(false);

        var files = NewFiles();
        Assert.Equal("Alice 2", files.Read(Alice)!.Settings.DisplayName);
        Assert.True(files.Read(Alice)!.ConnectAtStart);
        Assert.Equal("Bob 1", files.Read(Bob)!.Settings.DisplayName);
        Assert.False(files.Read(Bob)!.ConnectAtStart);
    }

    [Fact]
    public void WithoutAnActiveCharacter_NothingIsStoredAndNothingCanConnect()
    {
        var profiles = NewProfiles();

        profiles.Save(Shared.Settings with { DisplayName = "Nobody" });
        profiles.SetConnectAtStart(true);

        Assert.False(profiles.Enabled);
        Assert.False(profiles.ConnectAtStart);
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public void Deactivate_AfterLogout_DisablesConnectingAndStoringAgain()
    {
        var profiles = NewProfiles();
        profiles.Activate(Alice);

        profiles.Deactivate();
        profiles.Save(Shared.Settings with { DisplayName = "After logout" });

        Assert.False(profiles.Enabled);
        Assert.Equal(NewCharacter, NewFiles().Read(Alice));
    }

    [Fact]
    public void Enabled_NeedsTheSharedSwitchAndAnActiveCharacter()
    {
        var profiles = NewProfiles();
        profiles.Activate(Alice);
        Assert.True(profiles.Enabled);

        shared.Enabled = false;

        Assert.False(profiles.Enabled);
    }

    [Fact]
    public void CorruptFile_FallsBackToTheSharedSettingsAndIsRewritten()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, $"{Alice}.json"), "{ not json");

        var profiles = NewProfiles();
        profiles.Activate(Alice);

        Assert.Equal(NewCharacter.Settings, profiles.Stored);
        Assert.Equal(NewCharacter, NewFiles().Read(Alice));
    }

    [Fact]
    public void FileWithAMissingField_FallsBackToTheSharedSettings()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, $"{Alice}.json"), """{ "ServerUrl": "wss://x.example.org", "Channel": "c" }""");

        var profiles = NewProfiles();
        profiles.Activate(Alice);

        Assert.Equal(NewCharacter.Settings, profiles.Stored);
    }

    [Fact]
    public void StoredReplaced_IsRaisedOnCharacterChangesOnly()
    {
        var profiles = NewProfiles();
        var raised = 0;
        profiles.StoredReplaced += () => raised++;

        profiles.Activate(Alice);
        profiles.Activate(Alice);
        profiles.Save(Shared.Settings);
        profiles.Activate(Bob);
        profiles.Deactivate();
        profiles.Deactivate();

        Assert.Equal(3, raised);
    }

    private CharacterProfiles NewProfiles() => new(shared, NewFiles());

    private ProfileFileStore NewFiles() => new(directory, new SilentLog());

    private sealed class FakeSharedSettings(ConnectionProfile template) : ISharedSettings
    {
        public bool Enabled { get; set; } = true;

        public ConnectionProfile Template { get; } = template;
    }
}
