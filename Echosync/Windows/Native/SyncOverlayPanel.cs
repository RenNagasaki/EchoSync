using System;
using System.Numerics;
using Echosync.Core.Presentation;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Primitives.NodeBase;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.ComponentNode;

namespace Echosync.Windows.Native;

// One overlay on one addon: a container ResNode with a fixed node pool, built on attach and only updated afterwards.
public sealed unsafe class SyncOverlayPanel : IDisposable
{
    private const int OthersLineCount = 3;
    private const float Width = 300f;
    private const float RowHeight = 20f;
    private const float TextHeight = 18f;
    private const float IconSize = 18f;
    private const float ButtonHeight = 24f;
    private const float Spacing = 2f;
    private const float LeftInset = 24f;
    private const float GapAboveAddon = 4f;

    private static readonly Vector4 OwnRowColor = new(1f, 0.85f, 0.4f, 1f);
    private static readonly Vector4 TextColor = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 OutlineColor = new(0f, 0f, 0f, 1f);

    private readonly OverlayKind _kind;
    private readonly Action _onContinue;

    private nint _addon;
    private ResNode? _container;
    private readonly IconImageNode?[] _icons = new IconImageNode?[SyncOverlayView.MaxRows];
    private readonly TextNode?[] _names = new TextNode?[SyncOverlayView.MaxRows];
    private readonly TextNode?[] _othersLines = new TextNode?[OthersLineCount];
    private TextNode? _more;
    private TextNode? _readyCount;
    private TextNode? _startHold;
    private TextButtonNode? _continueButton;

    private SyncOverlayModel? _shown;
    private bool? _containerVisible;
    private float _addonScale = 1f;

    public SyncOverlayPanel(OverlayKind kind, Action onContinue)
    {
        _kind = kind;
        _onContinue = onContinue;
    }

    public ScreenRect? ButtonRectangle
    {
        get
        {
            if (_continueButton is not { } button || _containerVisible != true || !button.IsVisible)
                return null;
            var origin = new ScreenPoint(button.ScreenPosition.X, button.ScreenPosition.Y);
            return WindowHitTest.Rectangle(origin, default, new ScreenSize(button.Width, button.Height), _addonScale);
        }
    }

    public bool IsAttachedTo(AtkUnitBase* addon) => _container != null && _addon == (nint)addon;

    public void Attach(AtkUnitBase* addon)
    {
        DisposeNodes();
        _addon = (nint)addon;

        _container = new ResNode { Size = new Vector2(Width, 0), IsVisible = false };
        for (var i = 0; i < SyncOverlayView.MaxRows; i++)
        {
            _icons[i] = new IconImageNode { Size = new Vector2(IconSize, IconSize), IsVisible = false };
            _icons[i]!.AttachNode(_container);
            _names[i] = Text();
            _names[i]!.AttachNode(_container);
        }

        _more = Text();
        _more.AttachNode(_container);
        _readyCount = Text();
        _readyCount.AttachNode(_container);
        for (var i = 0; i < OthersLineCount; i++)
        {
            _othersLines[i] = Text();
            _othersLines[i]!.AttachNode(_container);
        }

        _startHold = Text();
        _startHold.AttachNode(_container);

        _continueButton = new TextButtonNode
        {
            Size = new Vector2(Width - LeftInset, ButtonHeight),
            String = UiText.Key(SyncOverlayView.ContinueKey).Resolve(),
            IsVisible = false,
            OnClick = _onContinue,
        };
        _continueButton.AttachNode(_container);

        _container.AttachNode(addon);
    }

    public void Update(AtkUnitBase* addon, SyncOverlayModel model)
    {
        if (!IsAttachedTo(addon))
            return;

        _addonScale = addon->Scale > 0 ? addon->Scale : 1f;
        var visible = model.Visible && model.Kind == _kind;
        if (visible && !model.Equals(_shown))
        {
            _shown = model;
            Apply(model);
        }

        if (_containerVisible != visible)
        {
            _containerVisible = visible;
            _container!.IsVisible = visible;
        }
    }

    public void Detach(AtkUnitBase* addon)
    {
        if (_addon == (nint)addon)
            DisposeNodes();
    }

    public void Dispose() => DisposeNodes();

    // Texts first, visibility after: setting the text of a hidden, empty TextNode shows it again.
    private void Apply(SyncOverlayModel model)
    {
        for (var i = 0; i < SyncOverlayView.MaxRows; i++)
        {
            if (i >= model.Rows.Count)
                continue;
            var row = model.Rows[i];
            var iconId = OverlayIcons.For(row.State);
            if (_icons[i]!.IconId != iconId)
                _icons[i]!.IconId = iconId;
            _names[i]!.String = row.Name.Resolve();
            _names[i]!.TextColor = row.IsSelf ? OwnRowColor : TextColor;
        }

        SetText(_more!, model.More);
        SetText(_readyCount!, model.ReadyCount);
        for (var i = 0; i < OthersLineCount; i++)
            SetText(_othersLines[i]!, i < model.OthersLines.Count ? model.OthersLines[i] : null);
        SetText(_startHold!, model.StartHold);
        _continueButton!.IsEnabled = model.ContinueEnabled;

        var y = 0f;
        for (var i = 0; i < SyncOverlayView.MaxRows; i++)
        {
            var shown = i < model.Rows.Count;
            _icons[i]!.IsVisible = shown;
            _names[i]!.IsVisible = shown;
            if (!shown)
                continue;
            _icons[i]!.Position = new Vector2(LeftInset, y + (RowHeight - IconSize) / 2);
            _names[i]!.Position = new Vector2(LeftInset + IconSize + 4, y + (RowHeight - TextHeight) / 2);
            y += RowHeight;
        }

        y = Place(_more!, model.More is not null, y);
        y = Place(_readyCount!, model.ReadyCount is not null, y);
        for (var i = 0; i < OthersLineCount; i++)
            y = Place(_othersLines[i]!, i < model.OthersLines.Count, y);
        y = Place(_startHold!, model.StartHold is not null, y);

        _continueButton.IsVisible = true;
        _continueButton.Position = new Vector2(LeftInset, y + Spacing);
        y += Spacing + ButtonHeight;

        _container!.Size = new Vector2(Width, y);
        _container.Position = new Vector2(0, -y - GapAboveAddon);
    }

    private static float Place(TextNode node, bool shown, float y)
    {
        node.IsVisible = shown;
        if (!shown)
            return y;
        node.Position = new Vector2(LeftInset, y);
        return y + TextHeight + Spacing;
    }

    private static void SetText(TextNode node, UiText? text) => node.String = text?.Resolve() ?? string.Empty;

    private static TextNode Text() => new()
    {
        Size = new Vector2(Width - LeftInset, TextHeight),
        FontSize = 14,
        TextColor = TextColor,
        TextOutlineColor = OutlineColor,
        TextFlags = TextFlags.Edge,
        IsVisible = false,
    };

    private void DisposeNodes()
    {
        _container?.Dispose();
        _container = null;
        Array.Clear(_icons);
        Array.Clear(_names);
        Array.Clear(_othersLines);
        _more = null;
        _readyCount = null;
        _startHold = null;
        _continueButton = null;
        _addon = 0;
        _shown = null;
        _containerVisible = null;
    }
}
