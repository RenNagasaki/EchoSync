using System.Collections.Generic;
using Echosync.Core.Presentation;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Primitives.NativeAddon;

namespace Echosync.Windows.Native;

// Every own NativeAddon has to be listed here, or clicks on it fall through and advance the Talk box.
public sealed unsafe class OwnWindowHitTest : IOwnWindowHitTest
{
    private readonly MainWindow _mainWindow;
    private readonly LogWindow _logWindow;
    private readonly ISyncOverlayController _overlay;

    public OwnWindowHitTest(MainWindow mainWindow, LogWindow logWindow, ISyncOverlayController overlay)
    {
        _mainWindow = mainWindow;
        _logWindow = logWindow;
        _overlay = overlay;
    }

    public IReadOnlyList<ScreenRect> GetOwnRectangles()
    {
        var rectangles = new List<ScreenRect>(4);
        AddWindow(rectangles, _mainWindow);
        AddWindow(rectangles, _logWindow);
        rectangles.AddRange(_overlay.GetButtonRectangles());
        return rectangles;
    }

    // The game draws an addon at Size * Scale; GetScaledWidth/Height is its own measurement and reads 0
    // before its first layout pass, where WindowHitTest falls back to Size * Scale.
    private static void AddWindow(List<ScreenRect> rectangles, NativeAddon window)
    {
        if (!window.IsOpen)
            return;

        AtkUnitBase* addon = window;
        if (addon == null)
            return;

        rectangles.Add(WindowHitTest.Rectangle(
            new ScreenPoint(addon->X, addon->Y),
            new ScreenSize(addon->GetScaledWidth(true), addon->GetScaledHeight(true)),
            new ScreenSize(window.Size.X, window.Size.Y),
            addon->Scale));
    }
}
