namespace Echosync.Core.Presentation;

public readonly record struct ScreenPoint(float X, float Y);

public readonly record struct ScreenSize(float Width, float Height);

// Edges count as inside, so a click on a window's border never reaches the game.
public readonly record struct ScreenRect(float X, float Y, float Width, float Height)
{
    public bool Contains(ScreenPoint point) =>
        point.X >= X && point.X <= X + Width && point.Y >= Y && point.Y <= Y + Height;
}

public static class WindowHitTest
{
    // The measured scaled size can be zero before the addon's first layout pass; Size * Scale is the fallback.
    public static ScreenRect Rectangle(ScreenPoint origin, ScreenSize measuredScaledSize, ScreenSize size, float scale)
    {
        var measured = measuredScaledSize.Width > 0 && measuredScaledSize.Height > 0;
        var width = measured ? measuredScaledSize.Width : size.Width * scale;
        var height = measured ? measuredScaledSize.Height : size.Height * scale;
        return new ScreenRect(origin.X, origin.Y, width, height);
    }

    public static ScreenRect? VisibleRectangle(bool visible, ScreenPoint origin, ScreenSize measuredScaledSize, ScreenSize size, float scale) =>
        visible ? Rectangle(origin, measuredScaledSize, size, scale) : null;

    public static bool Contains(ScreenPoint click, ScreenPoint origin, ScreenSize measuredScaledSize, ScreenSize size, float scale) =>
        Rectangle(origin, measuredScaledSize, size, scale).Contains(click);
}
