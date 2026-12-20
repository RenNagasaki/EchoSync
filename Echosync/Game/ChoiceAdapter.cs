using System.Collections.Generic;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using Echosync.Core;
using Echosync.Core.Game;
using Echosync.Core.Sync;
using Echosync.Data.Protocol;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace Echosync.Game;

public sealed unsafe class ChoiceAdapter : IChoiceAdapter
{
    private static readonly string[] AddonNames = [DialogueAddons.SelectString, DialogueAddons.CutSceneSelectString];

    private readonly ISyncClient _client;
    private readonly IDialogueSessionTracker _tracker;
    private readonly ILineCandidateSource _candidates;
    private readonly IAddonLifecycle _addonLifecycle;
    private readonly IGameGui _gameGui;
    private readonly IListAddonTracker _listAddons;
    private readonly IListPickHook _picks;
    private readonly ICoreLog _log;
    private readonly PendingAdvance _pending = new();

    private string? _openName;
    private nint _openAddress;
    private List<string> _options = [];
    private bool _reported;
    private int _pendingIndex;

    public ChoiceAdapter(
        ISyncClient client,
        IDialogueSessionTracker tracker,
        ILineCandidateSource candidates,
        IAddonLifecycle addonLifecycle,
        IGameGui gameGui,
        IListAddonTracker listAddons,
        IListPickHook picks,
        ICoreLog log)
    {
        _client = client;
        _tracker = tracker;
        _candidates = candidates;
        _addonLifecycle = addonLifecycle;
        _gameGui = gameGui;
        _listAddons = listAddons;
        _picks = picks;
        _log = log;

        _client.AdvanceReleased += _pending.OnReleased;
        _tracker.DialogueEntered += OnDialogueEntered;
        _tracker.DialogueEnded += OnDialogueEnded;
        _picks.Picked += OnPicked;
        _addonLifecycle.RegisterListener(AddonEvent.PostSetup, AddonNames, OnPostSetup);
        _addonLifecycle.RegisterListener(AddonEvent.PreReceiveEvent, AddonNames, OnPreReceiveEvent);
        _addonLifecycle.RegisterListener(AddonEvent.PreFinalize, AddonNames, OnPreFinalize);
    }

    public void Update()
    {
        if (_openName == null || _tracker.Current is not { } dialogue)
        {
            _pending.Drop();
            return;
        }

        if (!_reported && _options.Count > 0)
        {
            _reported = true;
            _pending.Drop();
            _client.ShowLine(new LineInput(LineKind.Choice, _options, _candidates.GetCandidates(dialogue)));
            return;
        }

        if (_pending.TakeRelease(_client.State.CurrentPosition) && IsStillOpen())
        {
            _log.Debug(nameof(Update), $"released, picking option {_pendingIndex}");
            ((AtkUnitBase*)_openAddress)->FireCallbackInt(_pendingIndex);
        }
    }

    public void Dispose()
    {
        _addonLifecycle.UnregisterListener(AddonEvent.PostSetup, AddonNames, OnPostSetup);
        _addonLifecycle.UnregisterListener(AddonEvent.PreReceiveEvent, AddonNames, OnPreReceiveEvent);
        _addonLifecycle.UnregisterListener(AddonEvent.PreFinalize, AddonNames, OnPreFinalize);
        _picks.Picked -= OnPicked;
        _tracker.DialogueEntered -= OnDialogueEntered;
        _tracker.DialogueEnded -= OnDialogueEnded;
        _client.AdvanceReleased -= _pending.OnReleased;
    }

    private bool IsStillOpen()
    {
        var addon = _gameGui.GetAddonByName(_openName!);
        return !addon.IsNull && addon.Address == _openAddress && addon.IsVisible;
    }

    private void OnPostSetup(AddonEvent type, AddonArgs args)
    {
        if (_listAddons.KindOf(args.Addon.Address, args.AddonName) != ListAddonKind.DialogueChoice)
            return;

        AtkComponentList* list;
        if (args.AddonName == DialogueAddons.SelectString)
        {
            list = ((AddonSelectString*)args.Addon.Address)->PopupMenu.PopupMenu.List;
        }
        else
        {
            list = ((AddonCutSceneSelectString*)args.Addon.Address)->OptionList;
        }

        _openName = args.AddonName;
        _openAddress = args.Addon.Address;
        _options = AtkText.ReadOptions(list);
        _reported = false;
        _pending.Drop();
    }

    // SelectString picks arrive through the list hook, CutSceneSelectString picks as addon events.
    private void OnPicked(ListPick pick) => pick.Suppress = HoldPick(pick.AddonAddress, pick.Index);

    private void OnPreReceiveEvent(AddonEvent type, AddonArgs args)
    {
        if (args is not AddonReceiveEventArgs eventArgs || eventArgs.PreventOriginalRequested)
            return;

        var eventData = (AtkEventData*)eventArgs.AtkEventData;
        if (eventData == null || (AtkEventType)eventArgs.AtkEventType != AtkEventType.ListItemClick)
            return;

        if (HoldPick(args.Addon.Address, eventData->ListItemData.SelectedIndex))
            eventArgs.PreventOriginal();
    }

    private bool HoldPick(nint addonAddress, int index)
    {
        if (!_reported || addonAddress != _openAddress || _tracker.Current == null || index < 0 || index >= _options.Count)
            return false;

        if (_client.RequestAdvance() == AdvanceDecision.Proceed)
            return false;

        _pendingIndex = index;
        if (_client.State.CurrentPosition is { } position)
            _pending.Hold(position);
        return true;
    }

    private void OnPreFinalize(AddonEvent type, AddonArgs args)
    {
        if (args.Addon.Address != _openAddress)
            return;

        _openName = null;
        _openAddress = 0;
        _options = [];
        _reported = false;
        _pending.Drop();
    }

    private void OnDialogueEntered(DialogueContext dialogue)
    {
        _reported = false;
        _pending.Drop();
    }

    private void OnDialogueEnded() => _pending.Drop();
}
