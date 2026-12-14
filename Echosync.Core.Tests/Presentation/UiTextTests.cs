using Echosync.Core.Game;
using Echosync.Core.Localization;
using Echosync.Core.Presentation;

namespace Echosync.Core.Tests.Presentation;

[CollectionDefinition(nameof(LocLanguageCollection), DisableParallelization = true)]
public sealed class LocLanguageCollection;

[Collection(nameof(LocLanguageCollection))]
public class UiTextTests
{
    [Fact]
    public void Resolve_English_FormatsNestedArgumentsAndLists()
    {
        var text = UiText.Key("Behind: {0}", UiText.List([UiText.Key("Anonymous"), UiText.Plain("Bob")]));

        Assert.Equal("Behind: Anonymous, Bob", text.Resolve());
    }

    [Fact]
    public void Resolve_German_TranslatesKeysButNotPlainValues()
    {
        Loc.Initialize(GameLanguage.German);
        try
        {
            var text = UiText.Key("{0}/{1} ready", UiText.Number(2), UiText.Number(3));
            var list = UiText.Key("Behind: {0}", UiText.List([UiText.Key("Anonymous"), UiText.Plain("Anonymous")]));

            Assert.Equal("2/3 bereit", text.Resolve());
            Assert.Equal("Hinterher: Anonym, Anonymous", list.Resolve());
        }
        finally
        {
            Loc.Initialize(GameLanguage.English);
        }
    }

    [Fact]
    public void Keys_ListsEveryNestedKeyButNoPlainValue()
    {
        var text = UiText.Key("Behind: {0}", UiText.List([UiText.Key("Anonymous"), UiText.Plain("Bob")]));

        Assert.Equal(["Behind: {0}", "Anonymous"], text.Keys().ToList());
    }

    [Fact]
    public void Equality_IsStructural()
    {
        Assert.Equal(UiText.Key("+{0} more", UiText.Number(2)), UiText.Key("+{0} more", UiText.Plain("2")));
        Assert.NotEqual(UiText.Key("Anonymous"), UiText.Plain("Anonymous"));
        Assert.NotEqual(UiText.Key("+{0} more", UiText.Number(2)), UiText.Key("+{0} more", UiText.Number(3)));
    }
}
