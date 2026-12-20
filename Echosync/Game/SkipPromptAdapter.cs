using Echosync.Core;
using Echosync.Core.Sync;
using Echosync.Data.Protocol;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace Echosync.Game;

// The cutscene skip prompt is a SelectString with the options Yes (0) and No (1). Only Yes is held; No, Esc
// and any other close report the prompt as closed.
public sealed unsafe class SkipPromptAdapter : ISkipPromptAdapter
{
    public const int YesIndex = 0;

    private readonly ISyncClient _client;
    private readonly IDialogueSessionTracker _tracker;
    private readonly IListAddonTracker _listAddons;
    private readonly IListPickHook _picks;
    private readonly ICoreLog _log;

    private nint _openAddress;
    private bool _reported;
    private bool _held;
    private bool _released;

    public SkipPromptAdapter(
        ISyncClient client,
        IDialogueSessionTracker tracker,
        IListAddonTracker listAddons,
        IListPickHook picks,
        ICoreLog log)
    {
        _client = client;
        _tracker = tracker;
        _listAddons = listAddons;
        _picks = picks;
        _log = log;

        _client.AdvanceReleased += OnReleased;
        _tracker.DialogueEnded += OnDialogueEnded;
        _picks.Picked += OnPicked;
    }

    public void Update()
    {
        var visible = _listAddons.VisibleSkipPrompt();
        if (visible != _openAddress)
        {
            Close();
            _openAddress = visible;
        }

        if (_openAddress == 0 || _tracker.Current == null)
            return;

        if (!_reported)
        {
            _reported = true;
            _client.OpenSkipPrompt();
            return;
        }

        // A re-entered dialogue ends the client's skip hold without a release; Yes is picked anew.
        if (_held && _client.State.SkipHold == null)
            _held = false;

        if (!_released)
            return;

        _released = false;
        _log.Info(nameof(Update), "skip released, answering the prompt with Yes");
        ((AtkUnitBase*)_openAddress)->FireCallbackInt(YesIndex);
    }

    public void Dispose()
    {
        _picks.Picked -= OnPicked;
        _tracker.DialogueEnded -= OnDialogueEnded;
        _client.AdvanceReleased -= OnReleased;
    }

    private void OnPicked(ListPick pick)
    {
        if (!_reported || pick.AddonAddress != _openAddress || pick.Index != YesIndex)
            return;

        if (_held && _client.State.SkipHold != null)
        {
            pick.Suppress = true;
            return;
        }

        if (_client.RequestSkip() == AdvanceDecision.Proceed)
            return;

        pick.Suppress = true;
        _held = true;
        _log.Info(nameof(OnPicked), "skip Yes held");
    }

    private void OnReleased(LinePosition position)
    {
        if (position.Kind != LineKind.Skip || !_held)
            return;

        _held = false;
        _released = true;
    }

    private void Close()
    {
        if (_reported)
            _client.CloseSkipPrompt();
        _openAddress = 0;
        Reset();
    }

    // ExitDialogue already cleared the client's prompt state; a prompt still open is reported again.
    private void OnDialogueEnded() => Reset();

    private void Reset()
    {
        _reported = false;
        _held = false;
        _released = false;
    }
}
