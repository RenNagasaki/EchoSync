using System;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using Echosync.Core;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace Echosync.Game;

// A subscriber sets Suppress to keep the pick from reaching the list; the addon stays open.
public sealed class ListPick
{
    public ListPick(nint addonAddress, int index)
    {
        AddonAddress = addonAddress;
        Index = index;
    }

    public nint AddonAddress { get; }

    public int Index { get; }

    public bool Suppress { get; set; }
}

public interface IListPickHook : IDisposable
{
    // Raised inside the game's event handler: subscribers only decide on holding and act in a later update.
    event Action<ListPick>? Picked;

    // Called once per framework update; hooks a SelectString that was already open at plugin load.
    void Update();
}

// Mouse and keyboard picks in a SelectString never reach the addon's ReceiveEvent, only its PopupMenu's
// (measured 2026-12-17), so they are intercepted there.
public sealed unsafe class ListPickHook : IListPickHook
{
    private const int ReceiveEventVtableSlot = 2;

    private delegate void ReceiveEventDelegate(AtkEventListener* self, AtkEventType eventType, int eventParam, AtkEvent* atkEvent, AtkEventData* eventData);

    private readonly IGameInteropProvider _gameInterop;
    private readonly IAddonLifecycle _addonLifecycle;
    private readonly IGameGui _gameGui;
    private readonly ICoreLog _log;

    private Hook<ReceiveEventDelegate>? _hook;
    private bool _failed;

    public ListPickHook(IGameInteropProvider gameInterop, IAddonLifecycle addonLifecycle, IGameGui gameGui, ICoreLog log)
    {
        _gameInterop = gameInterop;
        _addonLifecycle = addonLifecycle;
        _gameGui = gameGui;
        _log = log;

        _addonLifecycle.RegisterListener(AddonEvent.PostSetup, DialogueAddons.SelectString, OnPostSetup);
    }

    public event Action<ListPick>? Picked;

    public void Update()
    {
        if (_hook != null || _failed)
            return;

        var addon = _gameGui.GetAddonByName(DialogueAddons.SelectString);
        if (!addon.IsNull)
            Install((AddonSelectString*)addon.Address);
    }

    public void Dispose()
    {
        _addonLifecycle.UnregisterListener(AddonEvent.PostSetup, DialogueAddons.SelectString, OnPostSetup);
        _hook?.Dispose();
        _hook = null;
    }

    private void OnPostSetup(AddonEvent type, AddonArgs args)
    {
        if (_hook == null && !_failed)
            Install((AddonSelectString*)args.Addon.Address);
    }

    private void Install(AddonSelectString* addon)
    {
        try
        {
            var vtable = *(nint**)&addon->PopupMenu;
            if (vtable == null || vtable[ReceiveEventVtableSlot] == 0)
                throw new InvalidOperationException("SelectString PopupMenu has no ReceiveEvent in its vtable");

            var receiveEvent = vtable[ReceiveEventVtableSlot];
            _hook = _gameInterop.HookFromAddress<ReceiveEventDelegate>(receiveEvent, OnReceiveEvent);
            _hook.Enable();
            _log.Info(nameof(Install), $"list pick hook installed at {receiveEvent:X}");
        }
        catch (Exception exception)
        {
            _failed = true;
            _hook?.Dispose();
            _hook = null;
            _log.Error(nameof(Install), $"list pick hook not installed, list picks pass unheld: {exception.Message}");
        }
    }

    private void OnReceiveEvent(AtkEventListener* self, AtkEventType eventType, int eventParam, AtkEvent* atkEvent, AtkEventData* eventData)
    {
        if (eventType == AtkEventType.ListItemClick && eventData != null && ShouldSuppress(self, eventData->ListItemData.SelectedIndex))
            return;

        _hook!.Original(self, eventType, eventParam, atkEvent, eventData);
    }

    // The hook sees every PopupMenu of the game; only the open SelectString's own one counts.
    private bool ShouldSuppress(AtkEventListener* self, int index)
    {
        try
        {
            var addon = _gameGui.GetAddonByName(DialogueAddons.SelectString);
            if (addon.IsNull || index < 0 || (nint)self != (nint)(&((AddonSelectString*)addon.Address)->PopupMenu))
                return false;

            var pick = new ListPick(addon.Address, index);
            Picked?.Invoke(pick);
            return pick.Suppress;
        }
        catch (Exception exception)
        {
            _log.Error(nameof(OnReceiveEvent), $"list pick handler failed, pick passes: {exception.Message}");
            return false;
        }
    }
}
