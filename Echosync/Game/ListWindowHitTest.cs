using System.Collections.Generic;
using Dalamud.Plugin.Services;
using Echosync.Core.Presentation;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace Echosync.Game;

public interface IListWindowHitTest
{
    IReadOnlyList<ScreenRect> GetVisibleRectangles();
}

// A pick in these windows is also delivered to Talk below them, so their area never advances Talk.
public sealed unsafe class ListWindowHitTest : IListWindowHitTest
{
    private static readonly string[] AddonNames =
        [DialogueAddons.SelectString, DialogueAddons.CutSceneSelectString, DialogueAddons.SelectYesno];

    private readonly IGameGui _gameGui;

    public ListWindowHitTest(IGameGui gameGui)
    {
        _gameGui = gameGui;
    }

    public IReadOnlyList<ScreenRect> GetVisibleRectangles()
    {
        var rectangles = new List<ScreenRect>(AddonNames.Length);
        foreach (var name in AddonNames)
        {
            var handle = _gameGui.GetAddonByName(name);
            if (handle.IsNull)
                continue;

            var addon = (AtkUnitBase*)handle.Address;
            var root = addon->RootNode;
            var rectangle = WindowHitTest.VisibleRectangle(
                handle.IsVisible,
                new ScreenPoint(addon->X, addon->Y),
                new ScreenSize(addon->GetScaledWidth(true), addon->GetScaledHeight(true)),
                root == null ? default : new ScreenSize(root->Width, root->Height),
                addon->Scale);
            if (rectangle is { } visible)
                rectangles.Add(visible);
        }
        return rectangles;
    }
}
