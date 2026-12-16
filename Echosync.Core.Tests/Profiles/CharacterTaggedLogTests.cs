using Echosync.Core.Presentation;
using Echosync.Core.Profiles;
using Echosync.Core.Tests.Presentation;
using Echosync.Core.Tests.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Profiles;

public sealed class CharacterTaggedLogTests
{
    private static ConnectionSettings Named(string name) => new("ws://example.org", "channel", "pw", name, CutsceneSkipMode.Free);

    [Fact]
    public void EveryLevel_IsPrefixedWithTheCurrentDisplayName()
    {
        var inner = new RecordingLog();
        var log = new CharacterTaggedLog(inner, new InMemorySettingsStore(Named("Alice")));

        log.Debug("M", "one");
        log.Info("M", "two");
        log.Error("M", "three");

        Assert.Equal(["debug M: [Alice] one", "info M: [Alice] two", "error M: [Alice] three"], inner.Entries);
    }

    [Fact]
    public void CharacterSwitch_TagsLaterLinesWithTheNewName()
    {
        var inner = new RecordingLog();
        var store = new InMemorySettingsStore(Named("Alice"));
        var log = new CharacterTaggedLog(inner, store);

        log.Info("M", "before");
        store.Replace(Named("Bob"));
        log.Info("M", "after");

        Assert.Equal(["info M: [Alice] before", "info M: [Bob] after"], inner.Entries);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void NoDisplayName_LeavesTheMessageUntouched(string name)
    {
        var inner = new RecordingLog();
        var log = new CharacterTaggedLog(inner, new InMemorySettingsStore(Named(name)));

        log.Info("M", "plain");

        Assert.Equal(["info M: plain"], inner.Entries);
    }
}
