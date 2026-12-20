using Echosync.Core.Presentation;

namespace Echosync.Core.Tests.Presentation;

public class WindowHitTestTests
{
    private static readonly ScreenPoint Origin = new(100, 200);
    private static readonly ScreenSize Size = new(300, 150);

    [Theory]
    [InlineData(250, 275, true)]
    [InlineData(100, 200, true)]
    [InlineData(400, 350, true)]
    [InlineData(400, 200, true)]
    [InlineData(99.9f, 275, false)]
    [InlineData(400.1f, 275, false)]
    [InlineData(250, 350.1f, false)]
    [InlineData(250, 199.9f, false)]
    public void ScaleOne_InsideEdgeOutside(float x, float y, bool expected)
    {
        Assert.Equal(expected, WindowHitTest.Contains(new ScreenPoint(x, y), Origin, Size, Size, 1f));
    }

    [Theory]
    [InlineData(500, 300, true)]
    [InlineData(549, 324, true)]
    [InlineData(550, 425, true)]
    [InlineData(551, 300, false)]
    [InlineData(300, 426, false)]
    public void ScaleOnePointFive_RightAndBottomStripInside(float x, float y, bool expected)
    {
        var measured = new ScreenSize(450, 225);

        Assert.Equal(expected, WindowHitTest.Contains(new ScreenPoint(x, y), Origin, measured, Size, 1.5f));
    }

    [Fact]
    public void ZeroMeasuredSize_FallsBackToSizeTimesScale()
    {
        var rect = WindowHitTest.Rectangle(Origin, new ScreenSize(0, 0), Size, 1.5f);

        Assert.Equal(new ScreenRect(100, 200, 450, 225), rect);
        Assert.True(WindowHitTest.Contains(new ScreenPoint(540, 420), Origin, new ScreenSize(0, 0), Size, 1.5f));
    }

    [Fact]
    public void ZeroMeasuredHeightOnly_FallsBackForBothAxes()
    {
        var rect = WindowHitTest.Rectangle(Origin, new ScreenSize(999, 0), Size, 2f);

        Assert.Equal(new ScreenRect(100, 200, 600, 300), rect);
    }

    [Fact]
    public void MeasuredSize_WinsOverFallback()
    {
        var rect = WindowHitTest.Rectangle(Origin, new ScreenSize(320, 160), Size, 2f);

        Assert.Equal(new ScreenRect(100, 200, 320, 160), rect);
    }
}

public class TalkClickPolicyTests
{
    private static readonly ScreenRect MainWindow = new(100, 100, 400, 300);
    private static readonly ScreenRect OverlayButton = new(800, 900, 120, 30);
    private static readonly ScreenRect[] Own = [MainWindow, OverlayButton];

    [Fact]
    public void InsideOwnWindow_IgnoreAndSuppress()
    {
        Assert.Equal(TalkClickDecision.IgnoreAndSuppress, TalkClickPolicy.Decide(new ScreenPoint(150, 150), Own, [], _ => false));
    }

    [Fact]
    public void InsideOverlayButton_IgnoreAndSuppress()
    {
        Assert.Equal(TalkClickDecision.IgnoreAndSuppress, TalkClickPolicy.Decide(new ScreenPoint(860, 915), Own, [], _ => false));
    }

    [Fact]
    public void InsideOwnWindowOverEchokrautToolbar_OwnWindowWins()
    {
        Assert.Equal(TalkClickDecision.IgnoreAndSuppress, TalkClickPolicy.Decide(new ScreenPoint(150, 150), Own, [], _ => true));
    }

    [Fact]
    public void OutsideAll_ExistingAdvanceRule()
    {
        Assert.Equal(TalkClickDecision.ApplyAdvanceRule, TalkClickPolicy.Decide(new ScreenPoint(600, 600), Own, [], _ => false));
    }

    [Fact]
    public void NoOwnWindows_ExistingAdvanceRule()
    {
        Assert.Equal(TalkClickDecision.ApplyAdvanceRule, TalkClickPolicy.Decide(new ScreenPoint(150, 150), [], [], _ => false));
    }

    [Fact]
    public void InsideEchokrautToolbar_PassThrough_CheckedAtTheClickPoint()
    {
        var checkedAt = new List<ScreenPoint>();

        var decision = TalkClickPolicy.Decide(new ScreenPoint(600, 600), Own, [], point =>
        {
            checkedAt.Add(point);
            return true;
        });

        Assert.Equal(TalkClickDecision.PassThrough, decision);
        Assert.Equal([new ScreenPoint(600, 600)], checkedAt);
    }

    private static readonly ScreenRect SkipPrompt = new(700, 400, 200, 80);

    [Fact]
    public void InsideAVisibleListWindow_IgnoreAndSuppress_EvenOverTheEchokrautToolbar()
    {
        Assert.Equal(TalkClickDecision.IgnoreAndSuppress,
            TalkClickPolicy.Decide(new ScreenPoint(750, 440), [], [SkipPrompt], _ => true));
    }

    [Fact]
    public void JustOutsideAListWindow_ExistingAdvanceRule()
    {
        Assert.Equal(TalkClickDecision.ApplyAdvanceRule,
            TalkClickPolicy.Decide(new ScreenPoint(901, 440), [], [SkipPrompt], _ => false));
    }

    [Fact]
    public void InvisibleListWindow_HasNoRectangle()
    {
        Assert.Null(WindowHitTest.VisibleRectangle(false, new ScreenPoint(700, 400), new ScreenSize(200, 80), new ScreenSize(200, 80), 1f));
        Assert.Equal(SkipPrompt,
            WindowHitTest.VisibleRectangle(true, new ScreenPoint(700, 400), new ScreenSize(0, 0), new ScreenSize(100, 40), 2f));
    }
}
