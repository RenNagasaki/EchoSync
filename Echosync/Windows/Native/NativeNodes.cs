using System;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.ComponentNode;

namespace Echosync.Windows.Native;

internal static class NativeNodes
{
    public static CheckboxNode Check(string label, float width, bool initial, Action<bool> onChange) => new()
    {
        Size = new Vector2(width, 24),
        String = label,
        IsChecked = initial,
        OnChecked = onChange,
    };

    // CheckboxNode sizes its box from its height, so a long label wraps inside a taller row instead.
    public static ResNode TwoLineCheck(CheckboxNode check, float width)
    {
        const float rowHeight = 36;
        check.Width = width;
        check.Label.TextFlags = TextFlags.WordWrap | TextFlags.MultiLine;
        check.Label.AlignmentType = AlignmentType.TopLeft;
        check.Label.Size = new Vector2(width - check.Height, rowHeight);
        var row = new ResNode { Size = new Vector2(width, rowHeight) };
        check.AttachNode(row);
        return row;
    }

    public static TextNode Label(string text, float width) => new()
    {
        Size = new Vector2(width, 18),
        String = text,
        FontType = FontType.Axis,
        FontSize = 12,
    };
}
