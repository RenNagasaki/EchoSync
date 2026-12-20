using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Echosync.Core.Localization;
using Echosync.Core.Presentation;
using Echosync.Core.Profiles;
using Echosync.Core.Sync;
using Echosync.Data.Protocol;
using Echosync.DataClasses;
using Echotools.Logging.DataClasses;
using Echotools.Logging.Enums;
using Echotools.Logging.Services;
using Echotools.UI.Nodes;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

using static Echosync.Windows.Native.NativeNodes;

namespace Echosync.Windows.Native;

// Single page; every node is built in OnSetup and only updated afterwards, none is disposed while the window is open.
public sealed unsafe class MainWindow : NativeAddon
{
    private const float LabelWidth = 140f;
    private const float RowHeight = 28f;
    private const float MemberStateWidth = 140f;

    private static readonly Vector4 ErrorColor = new(1f, 0.45f, 0.45f, 1f);
    private static readonly Vector4 DimmedTextColor = new(0.6f, 0.6f, 0.6f, 1f);
    private static readonly Vector4 NormalTextColor = new(1f, 1f, 1f, 1f);

    private readonly Configuration _configuration;
    private readonly IConnectionSettingsEditor _editor;
    private readonly ICharacterProfiles _profiles;
    private readonly ISyncClient _client;
    private readonly ILogService _log;

    private ScrollingListNode? _panel;
    private float _contentWidth;

    private CheckboxNode? _onlySpecialNpcsCheck;
    private CheckboxNode? _connectAtStartCheck;
    private bool _draftReplaced;
    private CheckboxNode? _cutsceneSkipCheck;
    private TextInputNode? _serverInput;
    private TextInputNode? _channelInput;
    private TextInputNode? _passwordInput;
    private TextInputNode? _displayNameInput;
    private TextButtonNode? _connectButton;
    private TextButtonNode? _applyButton;
    private TextButtonNode? _revertButton;
    private TextButtonNode? _disconnectButton;

    private LiveText? _status;
    private LiveText? _error;
    private LiveText? _notice;
    private LiveText? _channelSkip;
    private readonly LiveText?[] _memberNames = new LiveText?[MemberListView.MaxRows];
    private readonly LiveText?[] _memberStates = new LiveText?[MemberListView.MaxRows];
    private readonly ResNode?[] _memberRows = new ResNode?[MemberListView.MaxRows];
    private readonly bool?[] _memberDimmed = new bool?[MemberListView.MaxRows];
    private LiveText? _moreMembers;
    private bool? _enabledShown;
    private bool _disposed;

    [SetsRequiredMembers]
    public MainWindow(
        Configuration configuration,
        IConnectionSettingsEditor editor,
        ICharacterProfiles profiles,
        ISyncClient client,
        ILogService log)
    {
        InternalName = "EchosyncMain";
        Title = $"Echosync {Plugin.PluginVersion}";
        Size = new Vector2(560, 640);
        RespectCloseAll = false;

        _configuration = configuration;
        _editor = editor;
        _profiles = profiles;
        _client = client;
        _log = log;
        _editor.DraftReplaced += () => _draftReplaced = true;
    }

    public event Action? OpenLogRequested;

    public override void Dispose()
    {
        _disposed = true;
        base.Dispose();
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        try
        {
            _contentWidth = ContentSize.X;
            _enabledShown = null;
            Array.Clear(_memberDimmed);
            _panel = new ScrollingListNode
            {
                Position = ContentStartPosition,
                Size = ContentSize,
                FitWidth = true,
                ItemSpacing = 4,
            };
            BuildSettings(_panel);
            BuildStatus(_panel);
            BuildMembers(_panel);
            AddNode(_panel);
            SyncInputsFromDraft();
            Refresh();
        }
        catch (Exception ex)
        {
            _log.Error(nameof(OnSetup), $"Failed to set up the main window: {ex}", new EchoEventId(0, TextSource.None));
        }
    }

    // A closing addon still gets updates until the game finalizes it; at unload KamiToolKit
    // force-disposes its nodes before that, so nothing may touch them after Dispose or Finalize.
    protected override void OnUpdate(AtkUnitBase* addon)
    {
        if (_disposed)
            return;

        try
        {
            Refresh();
        }
        catch (Exception ex)
        {
            _log.Error(nameof(OnUpdate), $"Error in the main window update: {ex}", new EchoEventId(0, TextSource.None));
        }
    }

    protected override void OnFinalize(AtkUnitBase* addon) => _panel = null;

    private void BuildSettings(ScrollingListNode list)
    {
        var w = _contentWidth;

        list.AddNode(Check(Loc.S("Enabled"), w, _configuration.Enabled, OnEnabledChanged));
        _onlySpecialNpcsCheck = Check(Loc.S("Only special NPCs (Any marker above head)"), w, _configuration.OnlySpecialNpcs, v =>
        {
            _configuration.OnlySpecialNpcs = v;
            _configuration.Save();
        });
        list.AddNode(_onlySpecialNpcsCheck);
        _connectAtStartCheck = Check(Loc.S("Connect at start"), w, _profiles.ConnectAtStart, _profiles.SetConnectAtStart);
        list.AddNode(_connectAtStartCheck);

        _serverInput = Input(256, _editor.SetServerUrl);
        _channelInput = Input(ProtocolLimits.MaxChannelLength, _editor.SetChannel);
        _passwordInput = Input(ProtocolLimits.MaxPasswordLength, _editor.SetPassword);
        _displayNameInput = Input(ConnectionSettingsEditor.MaxDisplayNameLength, _editor.SetDisplayName);
        list.AddNode(LabeledRow(Loc.S("Sync server"), _serverInput, w));
        list.AddNode(LabeledRow(Loc.S("Sync channel"), _channelInput, w));
        list.AddNode(LabeledRow(Loc.S("Sync password"), _passwordInput, w));
        list.AddNode(LabeledRow(Loc.S("Display name"), _displayNameInput, w));

        _cutsceneSkipCheck = Check(Loc.S("Synced cutscene skip (used when you create a channel)"), w,
            _editor.Draft.CutsceneSkip == CutsceneSkipMode.Synced,
            v => _editor.SetCutsceneSkip(v ? CutsceneSkipMode.Synced : CutsceneSkipMode.Free));
        list.AddNode(TwoLineCheck(_cutsceneSkipCheck, w));

        _connectButton = Button(Loc.S("Connect"), () =>
        {
            CommitInputs();
            _editor.Connect();
        });
        _applyButton = Button(Loc.S("Apply"), () =>
        {
            CommitInputs();
            _editor.Apply();
        });
        _revertButton = Button(Loc.S("Revert"), () =>
        {
            _editor.Revert();
            SyncInputsFromDraft();
        });
        _disconnectButton = Button(Loc.S("Disconnect"), _editor.Disconnect);
        var openLogButton = Button(Loc.S("Open log"), () => OpenLogRequested?.Invoke());

        var buttons = new HorizontalListNode { Size = new Vector2(w, RowHeight), ItemSpacing = 6 };
        buttons.AddNode(_connectButton);
        buttons.AddNode(_applyButton);
        buttons.AddNode(_revertButton);
        buttons.AddNode(_disconnectButton);
        buttons.AddNode(openLogButton);
        list.AddNode(buttons);
    }

    private void BuildStatus(ScrollingListNode list)
    {
        var w = _contentWidth;
        list.AddNode(Separator(w));
        _status = AddLive(list, w);
        _error = AddLive(list, w, ErrorColor, wrap: true);
        _notice = AddLive(list, w, wrap: true);
        _channelSkip = AddLive(list, w);
    }

    private void BuildMembers(ScrollingListNode list)
    {
        var w = _contentWidth;
        list.AddNode(Separator(w));
        list.AddNode(Label(Loc.S("Channel members"), w));
        for (var i = 0; i < MemberListView.MaxRows; i++)
        {
            // Fixed positions instead of a HorizontalListNode: its layout skips hidden labels and let the state
            // slide over the name.
            var row = new ResNode { Size = new Vector2(w, 18), IsVisible = false };
            var name = Label(string.Empty, w - MemberStateWidth - 4);
            var state = Label(string.Empty, MemberStateWidth);
            state.X = w - MemberStateWidth;
            name.AttachNode(row);
            state.AttachNode(row);
            list.AddNode(row);
            _memberRows[i] = row;
            _memberNames[i] = new LiveText(name);
            _memberStates[i] = new LiveText(state);
        }

        _moreMembers = AddLive(list, w);
    }

    private void Refresh()
    {
        if (_panel == null)
            return;

        // A character change replaces the draft; the inputs follow here, on the window's own update.
        if (_draftReplaced)
        {
            _draftReplaced = false;
            SyncInputsFromDraft();
        }

        var state = _client.State;
        var relayout = false;

        var status = ConnectionStatusView.Build(state);
        relayout |= _status!.Set(Loc.F("Status: {0}", status.Status.Resolve()));
        relayout |= _error!.Set(status.Error?.Resolve());
        relayout |= _notice!.Set(_editor.Notice?.Resolve());
        relayout |= _channelSkip!.Set(status.CutsceneSkip?.Resolve());

        var members = MemberListView.Build(state);
        for (var i = 0; i < MemberListView.MaxRows; i++)
        {
            var row = i < members.Rows.Count ? members.Rows[i] : null;
            var name = row is null ? null
                : row.Marker is { } marker ? $"{row.Name.Resolve()} {marker.Resolve()}"
                : row.Name.Resolve();
            _memberNames[i]!.Set(name);
            _memberStates[i]!.Set(row?.ConnectionState.Resolve());
            var dimmed = row is { Connected: false };
            if (_memberDimmed[i] != dimmed)
            {
                _memberDimmed[i] = dimmed;
                _memberStates[i]!.Node.TextColor = dimmed ? DimmedTextColor : NormalTextColor;
            }
            if (_memberRows[i]!.IsVisible != row is not null)
            {
                _memberRows[i]!.IsVisible = row is not null;
                relayout = true;
            }
        }
        relayout |= _moreMembers!.Set(members.More?.Resolve());

        _connectButton!.IsEnabled = _editor.ConnectOffered;
        _applyButton!.IsEnabled = _editor.ApplyOffered;
        _revertButton!.IsEnabled = _editor.RevertOffered;
        _disconnectButton!.IsEnabled = _editor.DisconnectOffered;

        var enabled = _configuration.Enabled;
        if (_enabledShown != enabled)
        {
            _enabledShown = enabled;
            foreach (var node in EnabledDependentNodes())
                node.Alpha = enabled ? 1.0f : 0.4f;
        }

        if (relayout)
            _panel.RecalculateLayout();
    }

    private IEnumerable<NodeBase> EnabledDependentNodes()
    {
        yield return _onlySpecialNpcsCheck!;
        yield return _connectAtStartCheck!;
        yield return _cutsceneSkipCheck!;
        yield return _serverInput!;
        yield return _channelInput!;
        yield return _passwordInput!;
        yield return _displayNameInput!;
    }

    private void OnEnabledChanged(bool enabled)
    {
        _configuration.Enabled = enabled;
        _configuration.Save();
        if (!enabled)
            _editor.Disconnect();
    }

    // A button press also takes text the player typed without pressing Enter; the editor still decides.
    private void CommitInputs()
    {
        if (_serverInput != null) _editor.SetServerUrl(_serverInput.String.ToString());
        if (_channelInput != null) _editor.SetChannel(_channelInput.String.ToString());
        if (_passwordInput != null) _editor.SetPassword(_passwordInput.String.ToString());
        if (_displayNameInput != null) _editor.SetDisplayName(_displayNameInput.String.ToString());
    }

    private void SyncInputsFromDraft()
    {
        var draft = _editor.Draft;
        _serverInput?.SetValueSilent(draft.ServerUrl);
        _channelInput?.SetValueSilent(draft.Channel);
        _passwordInput?.SetValueSilent(draft.Password);
        _displayNameInput?.SetValueSilent(draft.DisplayName);
        _cutsceneSkipCheck?.SetValueSilent(draft.CutsceneSkip == CutsceneSkipMode.Synced);
        _connectAtStartCheck?.SetValueSilent(_profiles.ConnectAtStart);
    }

    private LiveText AddLive(ScrollingListNode list, float width, Vector4? color = null, bool wrap = false)
    {
        var node = Label(string.Empty, width);
        node.IsVisible = false;
        if (color is { } c)
            node.TextColor = c;
        if (wrap)
        {
            node.AddTextFlags(TextFlags.WordWrap, TextFlags.MultiLine);
            node.Size = new Vector2(width, 32);
        }
        list.AddNode(node);
        return new LiveText(node);
    }

    private static HorizontalListNode LabeledRow(string label, TextInputNode input, float width)
    {
        var row = new HorizontalListNode { Size = new Vector2(width, RowHeight), ItemSpacing = 4 };
        var text = Label(label, LabelWidth);
        text.Size = new Vector2(LabelWidth, RowHeight);
        input.Size = new Vector2(width - LabelWidth - 4, RowHeight);
        row.AddNode(text);
        row.AddNode(input);
        return row;
    }

    private static TextButtonNode Button(string label, Action onClick)
    {
        const float minWidth = 80f;
        var node = new TextButtonNode { Size = new Vector2(minWidth, 24), String = label };
        var textWidth = node.LabelNode.GetTextDrawSize(label).X + 36;
        if (textWidth > minWidth)
            node.Size = new Vector2(textWidth, 24);
        node.OnClick = onClick;
        return node;
    }

    private static TextInputNode Input(int maxCharacters, Action<string> onComplete)
    {
        var node = new TextInputNode
        {
            Size = new Vector2(200, RowHeight),
            MaxCharacters = maxCharacters,
        };
        node.OnInputComplete = s => onComplete(s.ToString());
        node.OnUnfocused = () => onComplete(node.String.ToString());
        return node;
    }

    private static HorizontalLineNode Separator(float width) => new() { Size = new Vector2(width, 4) };
}
