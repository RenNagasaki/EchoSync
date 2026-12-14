using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;

namespace Echosync.Game;

public static class DialogueAddons
{
    public const string Talk = "Talk";
    public const string SelectString = "SelectString";
    public const string CutSceneSelectString = "CutSceneSelectString";
    public const string SelectYesno = "SelectYesno";

    // SelectString is also used by menus outside dialogues; only quest events count as dialogue choices.
    public static bool SelectStringIsDialogueChoice(ICondition condition) =>
        condition[ConditionFlag.OccupiedInQuestEvent];

    public static bool SelectYesnoIsSkipPrompt(ICondition condition) =>
        condition[ConditionFlag.OccupiedInCutSceneEvent] || condition[ConditionFlag.WatchingCutscene];

    public static bool IsVisible(IGameGui gameGui, string addonName)
    {
        var addon = gameGui.GetAddonByName(addonName);
        return !addon.IsNull && addon.IsVisible;
    }
}
