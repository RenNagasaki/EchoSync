using System;
using System.Collections.Generic;
using Dalamud.Plugin.Services;
using Echosync.Core.Game;
using Echosync.Core.Presentation;
using Echosync.Core.Sync;
using Echosync.Game;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Services.Controllers;
using KamiToolKit.UI.Overlays.UiOverlay;

namespace Echosync.Windows.Native;

public interface ISyncOverlayController : IDisposable
{
    IReadOnlyList<ScreenRect> GetButtonRectangles();
}

public sealed unsafe class SyncOverlayController : ISyncOverlayController
{
    private readonly ISyncClient _client;
    private readonly ISyncOverlayView _view;
    private readonly IListAddonTracker _listAddons;
    private readonly OverlayController _overlays = new();
    private readonly AddonController _talkController;
    private readonly AddonController _skipPromptController;
    private readonly SyncOverlayPanel _talkPanel;
    private readonly SyncOverlayPanel _skipPromptPanel;

    public SyncOverlayController(ISyncClient client, ISyncOverlayView view, IListAddonTracker listAddons, IFramework framework)
    {
        _client = client;
        _view = view;
        _listAddons = listAddons;
        _talkPanel = new SyncOverlayPanel(OverlayKind.Talk, ContinueWithoutWaiting, _overlays);
        _skipPromptPanel = new SyncOverlayPanel(OverlayKind.SkipPrompt, ContinueWithoutWaiting, _overlays);

        _talkController = new AddonController
        {
            AddonName = DialogueAddons.Talk,
            OnPostSetup = addon => _talkPanel.Attach(addon),
            OnPostUpdate = addon => _talkPanel.Update(addon, _view.Build(_client.State)),
            OnFinalize = addon => _talkPanel.Detach(addon),
        };
        _skipPromptController = new AddonController
        {
            AddonName = DialogueAddons.SelectString,
            OnPostUpdate = UpdateSkipPrompt,
            OnFinalize = addon => _skipPromptPanel.Detach(addon),
        };

        // AddonController.Enable() asserts the framework thread; the plugin ctor runs off it.
        framework.RunOnFrameworkThread(() =>
        {
            _ = _overlays.EnableAsync();
            _talkController.Enable();
            _skipPromptController.Enable();
        });
    }

    public IReadOnlyList<ScreenRect> GetButtonRectangles()
    {
        var rectangles = new List<ScreenRect>(2);
        if (_talkPanel.ButtonRectangle is { } talk)
            rectangles.Add(talk);
        if (_skipPromptPanel.ButtonRectangle is { } skip)
            rectangles.Add(skip);
        return rectangles;
    }

    public void Dispose()
    {
        _talkController.Dispose();
        _skipPromptController.Dispose();
        _talkPanel.Dispose();
        _skipPromptPanel.Dispose();
        _overlays.Dispose();
    }

    // Attached on update, not on setup: the list addon tracker classifies the addon in its own PostSetup
    // listener, whose order relative to KamiToolKit's listener is not defined. Other lists never get nodes.
    private void UpdateSkipPrompt(AtkUnitBase* addon)
    {
        if (!_skipPromptPanel.IsAttachedTo(addon))
        {
            if (_listAddons.KindOf((nint)addon, DialogueAddons.SelectString) != ListAddonKind.SkipPrompt)
                return;
            _skipPromptPanel.Attach(addon);
        }

        _skipPromptPanel.Update(addon, _view.Build(_client.State));
    }

    private void ContinueWithoutWaiting() => _client.ContinueWithoutWaiting();
}
