using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using Echosync.Core;
using Echosync.Core.Game;
using Echosync.Core.Presentation;
using Echosync.Core.Sync;
using Echosync.Data.Protocol;
using Echosync.Helper;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace Echosync.Game;

public sealed unsafe class TalkAdapter : ITalkAdapter
{
    // Same advance rule as Echokraut: a click with this modifier bit set does not advance the Talk box.
    public const byte NonAdvancingClickModifier = 0b0001_0000;

    private readonly ISyncClient _client;
    private readonly IDialogueSessionTracker _tracker;
    private readonly ICondition _condition;
    private readonly ILineCandidateSource _candidates;
    private readonly ITalkLineDetector _detector;
    private readonly IReleasedAdvanceCheck _advanceCheck;
    private readonly IAddonLifecycle _addonLifecycle;
    private readonly IGameGui _gameGui;
    private readonly IEchokrautIpcClient _echokraut;
    private readonly IOwnWindowHitTest _ownWindows;
    private readonly IListWindowHitTest _listWindows;
    private readonly ICoreLog _log;
    private readonly PendingAdvance _pending = new();

    private bool _passClick;
    private bool _advancePassed;
    private bool _refreshed;
    private string? _lastSpeaker;
    private string? _lastText;

    public TalkAdapter(
        ISyncClient client,
        IDialogueSessionTracker tracker,
        ILineCandidateSource candidates,
        ITalkLineDetector detector,
        IReleasedAdvanceCheck advanceCheck,
        IAddonLifecycle addonLifecycle,
        IGameGui gameGui,
        ICondition condition,
        IEchokrautIpcClient echokraut,
        IOwnWindowHitTest ownWindows,
        IListWindowHitTest listWindows,
        ICoreLog log)
    {
        _client = client;
        _tracker = tracker;
        _candidates = candidates;
        _detector = detector;
        _advanceCheck = advanceCheck;
        _addonLifecycle = addonLifecycle;
        _gameGui = gameGui;
        _condition = condition;
        _echokraut = echokraut;
        _ownWindows = ownWindows;
        _listWindows = listWindows;
        _log = log;

        _client.AdvanceReleased += _pending.OnReleased;
        _tracker.DialogueEntered += OnDialogueEntered;
        _tracker.DialogueEnded += OnDialogueEnded;
        _addonLifecycle.RegisterListener(AddonEvent.PreReceiveEvent, DialogueAddons.Talk, OnPreReceiveEvent);
        _addonLifecycle.RegisterListener(AddonEvent.PostRefresh, DialogueAddons.Talk, OnPostRefresh);
    }

    public void Update()
    {
        _passClick = false;
        var refreshed = _refreshed;
        _refreshed = false;

        var talk = (AddonTalk*)_gameGui.GetAddonByName(DialogueAddons.Talk).Address;
        if (talk == null || !talk->AtkUnitBase.IsVisible || _tracker.Current is not { } dialogue)
        {
            _pending.Drop();
            _advanceCheck.Cancel();
            return;
        }

        var speaker = AtkText.Read(talk->AtkTextNode220);
        var text = AtkText.Read(talk->AtkTextNode228);
        var position = _client.State.CurrentPosition;
        if (_pending.TakeRelease(position) && position is { } released)
        {
            _log.Info(nameof(Update), "released, advancing Talk");
            ClickAdvance(talk);
            _advanceCheck.Start(released, speaker, text);
        }

        ReportLine(dialogue, speaker, text, refreshed);

        if (_advanceCheck.ShouldRetry(_client.State.CurrentPosition, speaker, text))
        {
            _log.Info(nameof(Update), "Talk still on the released line, advancing again");
            ClickAdvance(talk);
        }
    }

    public void Dispose()
    {
        _addonLifecycle.UnregisterListener(AddonEvent.PreReceiveEvent, DialogueAddons.Talk, OnPreReceiveEvent);
        _addonLifecycle.UnregisterListener(AddonEvent.PostRefresh, DialogueAddons.Talk, OnPostRefresh);
        _tracker.DialogueEntered -= OnDialogueEntered;
        _tracker.DialogueEnded -= OnDialogueEnded;
        _client.AdvanceReleased -= _pending.OnReleased;
    }

    // An unchanged text counts as a new box only after a refresh, so a box that is still on screen
    // right after an advance is not reported twice.
    private void ReportLine(DialogueContext dialogue, string speaker, string text, bool refreshed)
    {
        var changed = text != _lastText || speaker != _lastSpeaker;
        if (!changed && !refreshed)
            return;

        _lastSpeaker = speaker;
        _lastText = text;
        if (!_detector.IsNewLine(speaker, text, _advancePassed))
            return;

        _advancePassed = false;
        _pending.Drop();
        _advanceCheck.Cancel();
        _client.ShowLine(new LineInput(LineKind.Line, [text], _candidates.GetCandidates(dialogue)));
    }

    // The own-window guard runs before the dialogue check: a click meant for an own window must never
    // advance Talk, also outside a synced dialogue.
    private void OnPreReceiveEvent(AddonEvent type, AddonArgs args)
    {
        if (args is not AddonReceiveEventArgs eventArgs)
            return;

        var eventData = (AtkEventData*)eventArgs.AtkEventData;
        if (eventData == null)
            return;

        var eventType = (AtkEventType)eventArgs.AtkEventType;
        var isClick = eventType == AtkEventType.MouseClick
                      && ((byte)eventData->MouseData.Modifier & NonAdvancingClickModifier) == 0;
        var isConfirm = eventType == AtkEventType.InputReceived && IsAdvanceInput((int)eventData->InputData.InputId);
        if (!isClick && !isConfirm)
            return;

        if (_passClick)
        {
            _passClick = false;
            _advancePassed = true;
            return;
        }

        var clickDecision = isClick ? DecideClick(eventData) : TalkClickDecision.ApplyAdvanceRule;
        if (clickDecision == TalkClickDecision.IgnoreAndSuppress)
        {
            eventArgs.PreventOriginal();
            return;
        }

        if (_tracker.Current == null || eventArgs.PreventOriginalRequested || clickDecision == TalkClickDecision.PassThrough)
        {
            // Temporary M4 diagnostic (stuck barrier): remove with the fix.
            _log.Info(nameof(OnPreReceiveEvent), $"advance passes: dialogue={_tracker.Current != null} prevented={eventArgs.PreventOriginalRequested} decision={clickDecision}");
            return;
        }

        var advance = _client.RequestAdvance();
        var state = _client.State;
        _log.Info(nameof(OnPreReceiveEvent), $"advance {advance}: status={state.Status} holding={state.Holding} line={state.CurrentPosition?.LineIndex.ToString() ?? "-"} group={(state.OwnGroup is { } g ? $"{g.ReadyCount}/{g.Total}" : "-")}");
        if (advance == AdvanceDecision.Proceed)
        {
            _advancePassed = true;
            _advanceCheck.Cancel();
            return;
        }

        eventArgs.PreventOriginal();
        if (_client.State.CurrentPosition is { } position)
            _pending.Hold(position);
    }

    private bool IsAdvanceInput(int inputId)
    {
        if (inputId != TalkInputRule.CancelInputId)
            return TalkInputRule.IsAdvance(inputId, false);

        var inCutscene = DialogueAddons.InCutscene(_condition);
        _log.Info(nameof(IsAdvanceInput), $"Esc on Talk: inCutscene={inCutscene}, {(inCutscene ? "passes for the skip prompt" : "handled as advance")}");
        return TalkInputRule.IsAdvance(inputId, inCutscene);
    }

    private void ClickAdvance(AddonTalk* talk)
    {
        _passClick = true;
        ClickHelper.ClickDialogue(&talk->AtkUnitBase);
    }

    private TalkClickDecision DecideClick(AtkEventData* eventData) =>
        TalkClickPolicy.Decide(
            new ScreenPoint(eventData->MouseData.PosX, eventData->MouseData.PosY),
            _ownWindows.GetOwnRectangles(),
            _listWindows.GetVisibleRectangles(),
            click => _echokraut.IsClickInEchokrautToolbar((int)click.X, (int)click.Y));

    private void OnPostRefresh(AddonEvent type, AddonArgs args) => _refreshed = true;

    private void OnDialogueEntered(DialogueContext dialogue)
    {
        _detector.Reset();
        _pending.Drop();
        _advanceCheck.Cancel();
        _advancePassed = false;
        _lastSpeaker = null;
        _lastText = null;
    }

    private void OnDialogueEnded()
    {
        _pending.Drop();
        _advanceCheck.Cancel();
    }
}
