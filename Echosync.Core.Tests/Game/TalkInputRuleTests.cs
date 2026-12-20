using Echosync.Core.Game;

namespace Echosync.Core.Tests.Game;

public class TalkInputRuleTests
{
    [Theory]
    [InlineData(TalkInputRule.ConfirmInputId, false, true)]
    [InlineData(TalkInputRule.ConfirmInputId, true, true)]
    [InlineData(TalkInputRule.CancelInputId, false, true)]
    [InlineData(TalkInputRule.CancelInputId, true, false)]
    [InlineData(0, false, false)]
    [InlineData(2, false, false)]
    public void IsAdvance_ConfirmAlways_EscOnlyOutsideACutscene(int inputId, bool inCutscene, bool expected) =>
        Assert.Equal(expected, TalkInputRule.IsAdvance(inputId, inCutscene));
}
