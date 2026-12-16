using Echosync.Core.Game;

namespace Echosync.Core.Tests.Game;

public class CandidateTextFilterTests
{
    [Theory]
    [InlineData("", false)]
    [InlineData("  \n", false)]
    [InlineData("\u7a7a\u30e9\u30d9\u30eb", false)]
    [InlineData(" \u7a7a\u30e9\u30d9\u30eb\n", false)]
    [InlineData("Well met, adventurer.", true)]
    [InlineData("\u7a7a\u30e9\u30d9\u30eb\u3067\u3059", true)]
    [InlineData("\u3088\u3046\u3053\u305d", true)]
    public void IsSpeakable_DropsEmptyAndPlaceholderTexts(string text, bool expected) =>
        Assert.Equal(expected, CandidateTextFilter.IsSpeakable(text));
}
