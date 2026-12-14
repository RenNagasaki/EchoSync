using Echosync.Core.Game;

namespace Echosync.Core.Tests.Game;

public class TalkLineDetectorTests
{
    private readonly TalkLineDetector _detector = new();

    [Fact]
    public void FirstText_IsNewLine() =>
        Assert.True(_detector.IsNewLine("Momodi", "Welcome.", advancedSinceLastLine: false));

    [Fact]
    public void SameSpeakerAndText_WithoutAdvance_IsNotNewLine()
    {
        _detector.IsNewLine("Momodi", "Welcome.", false);
        Assert.False(_detector.IsNewLine("Momodi", "Welcome.", false));
    }

    [Fact]
    public void SameSpeakerAndText_AfterAdvance_IsNewLine()
    {
        _detector.IsNewLine("Momodi", "...", false);
        Assert.True(_detector.IsNewLine("Momodi", "...", true));
    }

    [Fact]
    public void ChangedText_IsNewLine()
    {
        _detector.IsNewLine("Momodi", "Welcome.", false);
        Assert.True(_detector.IsNewLine("Momodi", "Follow me.", false));
    }

    [Fact]
    public void SameTextFromOtherSpeaker_IsNewLine()
    {
        _detector.IsNewLine("Momodi", "Indeed.", false);
        Assert.True(_detector.IsNewLine("Baderon", "Indeed.", false));
    }

    [Fact]
    public void EmptyText_IsNeverNewLineAndKeepsLastLine()
    {
        _detector.IsNewLine("Momodi", "Welcome.", false);
        Assert.False(_detector.IsNewLine("Momodi", " ", true));
        Assert.False(_detector.IsNewLine("Momodi", "Welcome.", false));
    }

    [Fact]
    public void Reset_MakesSameTextNewAgain()
    {
        _detector.IsNewLine("Momodi", "Welcome.", false);
        _detector.Reset();
        Assert.True(_detector.IsNewLine("Momodi", "Welcome.", false));
    }

    [Fact]
    public void NarrationWithoutSpeaker_IsNewLine() =>
        Assert.True(_detector.IsNewLine(string.Empty, "The wind howls.", false));
}
