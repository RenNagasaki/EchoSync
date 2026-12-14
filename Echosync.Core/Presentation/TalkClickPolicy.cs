namespace Echosync.Core.Presentation;

public enum TalkClickDecision
{
    IgnoreAndSuppress,
    PassThrough,
    ApplyAdvanceRule,
}

public static class TalkClickPolicy
{
    // Own windows win over the Echokraut toolbar: a click there is meant for the window, not for Talk.
    public static TalkClickDecision Decide(ScreenPoint click, IReadOnlyList<ScreenRect> ownRectangles, Func<ScreenPoint, bool> isInEchokrautToolbar)
    {
        foreach (var rectangle in ownRectangles)
        {
            if (rectangle.Contains(click))
                return TalkClickDecision.IgnoreAndSuppress;
        }

        return isInEchokrautToolbar(click) ? TalkClickDecision.PassThrough : TalkClickDecision.ApplyAdvanceRule;
    }
}
