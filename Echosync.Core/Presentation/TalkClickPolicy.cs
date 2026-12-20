namespace Echosync.Core.Presentation;

public enum TalkClickDecision
{
    IgnoreAndSuppress,
    PassThrough,
    ApplyAdvanceRule,
}

public static class TalkClickPolicy
{
    // Own windows and game list windows win over the Echokraut toolbar: a click there is meant for the
    // window, but the game also delivers it to Talk below (measured 2026-12-17 on the skip prompt).
    public static TalkClickDecision Decide(ScreenPoint click, IReadOnlyList<ScreenRect> ownRectangles,
        IReadOnlyList<ScreenRect> listWindowRectangles, Func<ScreenPoint, bool> isInEchokrautToolbar)
    {
        foreach (var rectangle in ownRectangles.Concat(listWindowRectangles))
        {
            if (rectangle.Contains(click))
                return TalkClickDecision.IgnoreAndSuppress;
        }

        return isInEchokrautToolbar(click) ? TalkClickDecision.PassThrough : TalkClickDecision.ApplyAdvanceRule;
    }
}
