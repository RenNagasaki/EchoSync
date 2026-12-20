using Echosync.Core.Game;

namespace Echosync.Core.Tests.Game;

public class ListAddonClassifierTests
{
    private const string SelectString = ListAddonClassifier.SelectString;
    private const string CutSceneSelectString = ListAddonClassifier.CutSceneSelectString;

    [Theory]
    [InlineData(SelectString, true, true, ListAddonKind.SkipPrompt)]
    [InlineData(SelectString, false, true, ListAddonKind.SkipPrompt)]
    [InlineData(SelectString, true, false, ListAddonKind.DialogueChoice)]
    [InlineData(SelectString, false, false, ListAddonKind.None)]
    [InlineData(CutSceneSelectString, true, true, ListAddonKind.DialogueChoice)]
    [InlineData(CutSceneSelectString, false, false, ListAddonKind.DialogueChoice)]
    [InlineData("SelectYesno", true, true, ListAddonKind.None)]
    public void Rule_ClassifiesByAddonAndFlags(string addon, bool questEvent, bool cutscene, ListAddonKind expected) =>
        Assert.Equal(expected, ListAddonClassifier.Rule(addon, questEvent, cutscene));

    [Fact]
    public void SkipPrompt_StaysASkipPrompt_WhenTheCutsceneFlagDrops()
    {
        var classifier = new ListAddonClassifier();

        var first = classifier.Classify(0x1000, SelectString, questEvent: true, cutscene: true);
        var afterDrop = classifier.Classify(0x1000, SelectString, questEvent: true, cutscene: false);

        Assert.Equal(ListAddonKind.SkipPrompt, first);
        Assert.Equal(ListAddonKind.SkipPrompt, afterDrop);
    }

    [Fact]
    public void NewAddressOrForgottenAddress_IsClassifiedAnew()
    {
        var classifier = new ListAddonClassifier();
        classifier.Classify(0x1000, SelectString, questEvent: true, cutscene: true);

        var other = classifier.Classify(0x2000, SelectString, questEvent: true, cutscene: false);
        classifier.Forget(0x1000);
        var reused = classifier.Classify(0x1000, SelectString, questEvent: true, cutscene: false);

        Assert.Equal(ListAddonKind.DialogueChoice, other);
        Assert.Equal(ListAddonKind.DialogueChoice, reused);
    }

    [Fact]
    public void NullAddress_IsNone_AndNotLatched()
    {
        var classifier = new ListAddonClassifier();

        Assert.Equal(ListAddonKind.None, classifier.Classify(0, SelectString, questEvent: true, cutscene: true));
    }
}
