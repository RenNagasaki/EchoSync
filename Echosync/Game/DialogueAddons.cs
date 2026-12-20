using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using Echosync.Core.Game;

namespace Echosync.Game;

public static class DialogueAddons
{
    public const string Talk = "Talk";
    public const string SelectString = ListAddonClassifier.SelectString;
    public const string CutSceneSelectString = ListAddonClassifier.CutSceneSelectString;
    public const string SelectYesno = "SelectYesno";

    public static bool InCutscene(ICondition condition) =>
        condition[ConditionFlag.OccupiedInCutSceneEvent] || condition[ConditionFlag.WatchingCutscene];

    public static bool IsVisible(IGameGui gameGui, string addonName)
    {
        var addon = gameGui.GetAddonByName(addonName);
        return !addon.IsNull && addon.IsVisible;
    }
}
