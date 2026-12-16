using Echosync.Core.Game;

namespace Echosync.Core.Tests.Game;

public class DialogueKeysTests
{
    private readonly DialogueKeys _keys = new();

    [Theory]
    [InlineData(66045u, 70000u, "event:66045")]
    [InlineData(0u, 720905u, "event:720905")]
    [InlineData(0u, 0u, "event:none")]
    public void EventKey_UsesState1ThenState2ThenNone(uint state1, uint state2, string expected) =>
        Assert.Equal(expected, _keys.EventKey(state1, state2));

    [Theory]
    [InlineData(1003u, 2000u, "npc:1003")]
    [InlineData(0u, 1000102u, "npc:1000102")]
    [InlineData(0u, 0u, "npc:none")]
    public void NpcKey_UsesEventObjectThenTargetThenNone(uint eventObject, uint target, string expected) =>
        Assert.Equal(expected, _keys.NpcKey(eventObject, target));

    [Theory]
    [InlineData(1003u, 2000u, 1003u)]
    [InlineData(0u, 1017072u, 1017072u)]
    [InlineData(0u, 0u, 0u)]
    public void NpcBaseId_UsesEventObjectThenTargetThenZero(uint eventObject, uint target, uint expected) =>
        Assert.Equal(expected, _keys.NpcBaseId(eventObject, target));

    [Theory]
    [InlineData(GameLanguage.Japanese, "ja")]
    [InlineData(GameLanguage.English, "en")]
    [InlineData(GameLanguage.German, "de")]
    [InlineData(GameLanguage.French, "fr")]
    public void LanguageCode_MapsEveryClientLanguage(GameLanguage language, string expected) =>
        Assert.Equal(expected, _keys.LanguageCode(language));

    [Fact]
    public void LanguageCode_UndefinedValue_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _keys.LanguageCode((GameLanguage)4));
}
