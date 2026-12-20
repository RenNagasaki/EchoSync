using System;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using Echosync.Core.Game;

namespace Echosync.Game;

public interface IListAddonTracker : IDisposable
{
    ListAddonKind KindOf(nint address, string addonName);

    // The open cutscene skip prompt, also one already open when the plugin loaded; 0 when none.
    nint VisibleSkipPrompt();

    bool IsDialogueChoiceVisible();
}

// Constructed before the adapters, so its PostSetup listener classifies a new instance first.
public sealed class ListAddonTracker : IListAddonTracker
{
    private static readonly string[] AddonNames = [DialogueAddons.SelectString, DialogueAddons.CutSceneSelectString];

    private readonly IListAddonClassifier _classifier;
    private readonly IAddonLifecycle _addonLifecycle;
    private readonly IGameGui _gameGui;
    private readonly ICondition _condition;

    public ListAddonTracker(IListAddonClassifier classifier, IAddonLifecycle addonLifecycle, IGameGui gameGui, ICondition condition)
    {
        _classifier = classifier;
        _addonLifecycle = addonLifecycle;
        _gameGui = gameGui;
        _condition = condition;

        _addonLifecycle.RegisterListener(AddonEvent.PostSetup, AddonNames, OnPostSetup);
        _addonLifecycle.RegisterListener(AddonEvent.PreFinalize, AddonNames, OnPreFinalize);
    }

    public ListAddonKind KindOf(nint address, string addonName) =>
        _classifier.Classify(address, addonName, _condition[ConditionFlag.OccupiedInQuestEvent], DialogueAddons.InCutscene(_condition));

    public nint VisibleSkipPrompt()
    {
        var addon = _gameGui.GetAddonByName(DialogueAddons.SelectString);
        return !addon.IsNull && addon.IsVisible && KindOf(addon.Address, DialogueAddons.SelectString) == ListAddonKind.SkipPrompt
            ? addon.Address
            : 0;
    }

    public bool IsDialogueChoiceVisible() =>
        IsVisibleChoice(DialogueAddons.SelectString) || IsVisibleChoice(DialogueAddons.CutSceneSelectString);

    public void Dispose()
    {
        _addonLifecycle.UnregisterListener(AddonEvent.PostSetup, AddonNames, OnPostSetup);
        _addonLifecycle.UnregisterListener(AddonEvent.PreFinalize, AddonNames, OnPreFinalize);
    }

    private bool IsVisibleChoice(string addonName)
    {
        var addon = _gameGui.GetAddonByName(addonName);
        return !addon.IsNull && addon.IsVisible && KindOf(addon.Address, addonName) == ListAddonKind.DialogueChoice;
    }

    // A reused instance gets new content at PostSetup, so its old classification is dropped there.
    private void OnPostSetup(AddonEvent type, AddonArgs args)
    {
        _classifier.Forget(args.Addon.Address);
        KindOf(args.Addon.Address, args.AddonName);
    }

    private void OnPreFinalize(AddonEvent type, AddonArgs args) => _classifier.Forget(args.Addon.Address);
}
