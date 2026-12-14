using System;
using System.Collections.Generic;
using Dalamud.Game.Text.SeStringHandling;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace Echosync.Game;

public static unsafe class AtkText
{
    public static string Read(AtkTextNode* node) => node == null ? string.Empty : Read(node->NodeText);

    public static string Read(Utf8String text)
    {
        var length = text.BufUsed - 1;
        if (length is <= 0 or > int.MaxValue)
            return string.Empty;

        return SeString.Parse(text.StringPtr, Convert.ToInt32(length)).TextValue;
    }

    public static List<string> ReadOptions(AtkComponentList* list)
    {
        var options = new List<string>();
        if (list == null)
            return options;

        for (var index = 0; index < list->ListLength; index++)
        {
            var renderer = list->ItemRendererList[index].AtkComponentListItemRenderer;
            options.Add(renderer == null ? string.Empty : Read(renderer->AtkComponentButton.ButtonTextNode));
        }

        return options;
    }
}
