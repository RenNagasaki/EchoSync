namespace Echosync.Core.Presentation;

public interface IOwnWindowHitTest
{
    IReadOnlyList<ScreenRect> GetOwnRectangles();
}
