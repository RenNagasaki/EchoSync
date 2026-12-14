using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using Echosync.Core;
using Echosync.Core.Sync;
using Echosync.Data.Protocol;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace Echosync.Game;

public sealed unsafe class SkipPromptAdapter : ISkipPromptAdapter
{
    // SelectYesno button events carry the button in the event param; the callback value 0 answers Yes.
    public const int YesEventParam = 0;
    public const int NoEventParam = 1;
    public const int YesCallbackValue = 0;

    private readonly ISyncClient _client;
    private readonly IDialogueSessionTracker _tracker;
    private readonly IAddonLifecycle _addonLifecycle;
    private readonly IGameGui _gameGui;
    private readonly ICondition _condition;
    private readonly ICoreLog _log;
    private readonly PendingAdvance _pending = new();

    private nint _openAddress;
    private bool _reported;
    private LinePosition? _positionAfterReport;

    public SkipPromptAdapter(
        ISyncClient client,
        IDialogueSessionTracker tracker,
        IAddonLifecycle addonLifecycle,
        IGameGui gameGui,
        ICondition condition,
        ICoreLog log)
    {
        _client = client;
        _tracker = tracker;
        _addonLifecycle = addonLifecycle;
        _gameGui = gameGui;
        _condition = condition;
        _log = log;

        _client.AdvanceReleased += _pending.OnReleased;
        _tracker.DialogueEntered += OnDialogueEntered;
        _tracker.DialogueEnded += OnDialogueEnded;
        _addonLifecycle.RegisterListener(AddonEvent.PostSetup, DialogueAddons.SelectYesno, OnPostSetup);
        _addonLifecycle.RegisterListener(AddonEvent.PreReceiveEvent, DialogueAddons.SelectYesno, OnPreReceiveEvent);
        _addonLifecycle.RegisterListener(AddonEvent.PreFinalize, DialogueAddons.SelectYesno, OnPreFinalize);
    }

    public void Update()
    {
        if (_openAddress == 0 || _tracker.Current == null)
        {
            _pending.Drop();
            return;
        }

        if (!_reported)
        {
            _reported = true;
            _pending.Drop();
            _client.ShowLine(new LineInput(LineKind.Skip, [], []));
            _positionAfterReport = _client.State.CurrentPosition;
            return;
        }

        if (_pending.TakeRelease(_client.State.CurrentPosition) && IsStillOpen())
        {
            _log.Debug(nameof(Update), "released, answering the skip prompt with Yes");
            ((AtkUnitBase*)_openAddress)->FireCallbackInt(YesCallbackValue);
        }
    }

    public void Dispose()
    {
        _addonLifecycle.UnregisterListener(AddonEvent.PostSetup, DialogueAddons.SelectYesno, OnPostSetup);
        _addonLifecycle.UnregisterListener(AddonEvent.PreReceiveEvent, DialogueAddons.SelectYesno, OnPreReceiveEvent);
        _addonLifecycle.UnregisterListener(AddonEvent.PreFinalize, DialogueAddons.SelectYesno, OnPreFinalize);
        _tracker.DialogueEntered -= OnDialogueEntered;
        _tracker.DialogueEnded -= OnDialogueEnded;
        _client.AdvanceReleased -= _pending.OnReleased;
    }

    public bool IsSkipPrompt(nint addonAddress) => addonAddress != 0 && addonAddress == _openAddress;

    private bool IsStillOpen()
    {
        var addon = _gameGui.GetAddonByName(DialogueAddons.SelectYesno);
        return !addon.IsNull && addon.Address == _openAddress && addon.IsVisible;
    }

    private void OnPostSetup(AddonEvent type, AddonArgs args)
    {
        if (!DialogueAddons.SelectYesnoIsSkipPrompt(_condition))
            return;

        _openAddress = args.Addon.Address;
        _reported = false;
        _positionAfterReport = null;
        _pending.Drop();
    }

    private void OnPreReceiveEvent(AddonEvent type, AddonArgs args)
    {
        if (!_reported || args.Addon.Address != _openAddress || _tracker.Current == null
            || args is not AddonReceiveEventArgs eventArgs)
            return;

        if ((AtkEventType)eventArgs.AtkEventType != AtkEventType.ButtonClick || eventArgs.PreventOriginalRequested)
            return;

        if (eventArgs.EventParam == NoEventParam)
        {
            CancelIfStillOnPrompt();
            return;
        }

        if (eventArgs.EventParam != YesEventParam || _client.RequestAdvance() == AdvanceDecision.Proceed)
            return;

        eventArgs.PreventOriginal();
        if (_client.State.CurrentPosition is { } position)
            _pending.Hold(position);
    }

    private void OnPreFinalize(AddonEvent type, AddonArgs args)
    {
        if (args.Addon.Address != _openAddress)
            return;

        CancelIfStillOnPrompt();
        _openAddress = 0;
        _reported = false;
        _positionAfterReport = null;
        _pending.Drop();
    }

    // A later line already ended the prompt's hold; cancelling then would end that line's hold instead.
    private void CancelIfStillOnPrompt()
    {
        _pending.Drop();
        if (_reported && _client.State.CurrentPosition == _positionAfterReport)
            _client.CancelHold();
    }

    private void OnDialogueEntered(DialogueContext dialogue)
    {
        _reported = false;
        _positionAfterReport = null;
        _pending.Drop();
    }

    private void OnDialogueEnded() => _pending.Drop();
}
