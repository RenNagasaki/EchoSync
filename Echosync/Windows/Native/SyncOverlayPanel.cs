using System;
using System.Numerics;
using Echosync.Core.Presentation;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Simplified;
using KamiToolKit.UI.Overlays.UiOverlay;

namespace Echosync.Windows.Native;

// One overlay for one addon: a fixed node pool built on attach and only updated afterwards. The nodes live in a
// KamiToolKit overlay layer that follows the addon, because the game only routes mouse input to a node inside the
// bounds of the addon it is attached to.
public sealed unsafe class SyncOverlayPanel : IDisposable
{
    private const OverlayLayer Layer = OverlayLayer.BehindUserInterface;

    private const int OthersLineCount = 3;
    private const float Width = 300f;
    private const float RowHeight = 20f;
    private const float TextHeight = 18f;
    private const float IconSize = 18f;
    private const float GlyphSize = 16.8f;
    // The glyphs sit in the upper left of their TextNode; this offset lines the icon up with them.
    private static readonly Vector2 IconOffset = new(1f, -0.5f);
    private const float ButtonHeight = 24f;
    private const float Spacing = 2f;
    private const float LeftInset = 24f;

    // Talk: the parchment's lower edge sits behind the addon (counterpart of the Echokraut toolbar under Talk) and the
    // padding is the distance to the edge of the parchment part (544x144 with transparent margins and curled ends,
    // measured from ui/uld/Talk_Basic.tex and adjusted in game).
    private static readonly PanelStyle TalkStyle = new(
        Centered: false, OverlapIntoAddon: 55f, RightMargin: 20f, PaddingX: 60f, PaddingTop: 36f, PaddingBottom: 45f,
        TextColor: new Vector4(0.15f, 0.1f, 0.05f, 1f), OwnRowColor: new Vector4(0.55f, 0.3f, 0f, 1f), OutlineColor: null);

    // Skip prompt: a game window frame (its corners need 64 px above and 32 px below the content), centred over the
    // prompt; its lower edge slips behind the prompt's visible top (about 15 px below the addon's top) while the
    // button stays above it.
    private static readonly PanelStyle WindowStyle = new(
        Centered: true, OverlapIntoAddon: 22f, RightMargin: 0f, PaddingX: 12f, PaddingTop: 12f, PaddingBottom: 27f,
        TextColor: new Vector4(0.93f, 0.91f, 0.85f, 1f), OwnRowColor: new Vector4(1f, 0.82f, 0.4f, 1f),
        OutlineColor: new Vector4(0.1f, 0.07f, 0.03f, 1f));

    private sealed record PanelStyle(
        bool Centered, float OverlapIntoAddon, float RightMargin, float PaddingX, float PaddingTop, float PaddingBottom,
        Vector4 TextColor, Vector4 OwnRowColor, Vector4? OutlineColor);

    private readonly OverlayKind _kind;
    private readonly Action _onContinue;
    private readonly OverlayController _overlays;
    private PanelStyle _style = TalkStyle;

    private nint _addon;
    private PanelNode? _container;
    private Vector2 _localPosition;
    private Vector2 _addonOrigin;
    private NodeBase? _background;
    private readonly IconImageNode?[] _icons = new IconImageNode?[SyncOverlayView.MaxRows];
    private readonly TextNode?[] _names = new TextNode?[SyncOverlayView.MaxRows];
    private readonly TextNode?[] _othersLines = new TextNode?[OthersLineCount];
    private TextNode? _more;
    private TextNode? _readyCount;
    private TextNode? _skipHint;
    private TextNode? _startHold;
    private TextButtonNode? _continueButton;

    private SyncOverlayModel? _shown;
    private bool? _containerVisible;
    private float _addonScale = 1f;
    private float _addonWidth;

    public SyncOverlayPanel(OverlayKind kind, Action onContinue, OverlayController overlays)
    {
        _kind = kind;
        _onContinue = onContinue;
        _overlays = overlays;
    }

    public ScreenRect? ButtonRectangle
    {
        get
        {
            if (_continueButton is not { } button || _containerVisible != true || !button.IsVisible)
                return null;
            var position = _addonOrigin + (_localPosition + button.Position) * _addonScale;
            return WindowHitTest.Rectangle(
                new ScreenPoint(position.X, position.Y), default, new ScreenSize(button.Width, button.Height), _addonScale);
        }
    }

    public bool IsAttachedTo(AtkUnitBase* addon) => _container != null && _addon == (nint)addon;

    public void Attach(AtkUnitBase* addon)
    {
        DisposeNodes();
        _addon = (nint)addon;

        _container = new PanelNode { Size = new Vector2(Width, 0), IsVisible = false };

        // Attached first so it renders below the rows.
        _style = _kind == OverlayKind.SkipPrompt ? WindowStyle : TalkStyle;
        _background = _kind == OverlayKind.SkipPrompt ? new WindowFrameNode() : TalkParchment();
        _background.Position = new Vector2(LeftInset - _style.PaddingX, -_style.PaddingTop);
        _background.AttachNode(_container);
        for (var i = 0; i < SyncOverlayView.MaxRows; i++)
        {
            _icons[i] = new IconImageNode { Size = new Vector2(IconSize, IconSize), FitTexture = true, IsVisible = false };
            _icons[i]!.AttachNode(_container);
            _names[i] = Text();
            _names[i]!.AttachNode(_container);
        }

        _more = Text();
        _more.AttachNode(_container);
        _readyCount = Text();
        _readyCount.AttachNode(_container);
        _skipHint = Text();
        _skipHint.AttachNode(_container);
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

        _overlays.AddNode(_container);
    }

    public void Update(AtkUnitBase* addon, SyncOverlayModel model)
    {
        if (!IsAttachedTo(addon))
            return;

        _addonScale = addon->Scale > 0 ? addon->Scale : 1f;
        var addonWidth = (float)addon->RootNode->Width;
        if (addonWidth != _addonWidth)
        {
            _addonWidth = addonWidth;
            _shown = null;
        }

        var visible = model.Visible && model.Kind == _kind && addon->IsVisible && FollowAddon(addon);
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
            var iconSize = OverlayIcons.SizeFor(row.State, GlyphSize);
            _icons[i]!.Size = new Vector2(iconSize, iconSize);
            _names[i]!.String = row.Name.Resolve();
            _names[i]!.TextColor = row.IsSelf ? _style.OwnRowColor : _style.TextColor;
        }

        SetText(_more!, model.More);
        SetText(_readyCount!, model.ReadyCount);
        SetText(_skipHint!, model.SkipHint);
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
            var inset = (IconSize - _icons[i]!.Width) / 2;
            _icons[i]!.Position = new Vector2(LeftInset + inset, y + (RowHeight - IconSize) / 2 + inset) + IconOffset;
            _names[i]!.Position = new Vector2(LeftInset + IconSize + 4, y + (RowHeight - TextHeight) / 2);
            y += RowHeight;
        }

        y = Place(_more!, model.More is not null, y);
        y = Place(_readyCount!, model.ReadyCount is not null, y);
        y = Place(_skipHint!, model.SkipHint is not null, y);
        for (var i = 0; i < OthersLineCount; i++)
            y = Place(_othersLines[i]!, i < model.OthersLines.Count, y);
        y = Place(_startHold!, model.StartHold is not null, y);

        _continueButton.IsVisible = true;
        _continueButton.Position = new Vector2(LeftInset, y + Spacing);
        y += Spacing + ButtonHeight;

        var backgroundWidth = Width - LeftInset + 2 * _style.PaddingX;
        _background!.Size = new Vector2(backgroundWidth, y + _style.PaddingTop + _style.PaddingBottom);
        _container!.Size = new Vector2(Width, y);
        var backgroundLeft = _style.Centered
            ? (_addonWidth - backgroundWidth) / 2
            : _addonWidth - _style.RightMargin - backgroundWidth;
        _localPosition = new Vector2(
            backgroundLeft - LeftInset + _style.PaddingX, _style.OverlapIntoAddon - _style.PaddingBottom - y);
        PlaceOnScreen();
    }

    // Returns false until the overlay layer has taken the node, so the panel stays hidden.
    private bool FollowAddon(AtkUnitBase* addon)
    {
        _addonOrigin = new Vector2(addon->X, addon->Y);
        return PlaceOnScreen();
    }

    // Addon-local coordinates scaled by the addon, converted into the overlay layer's own space.
    private bool PlaceOnScreen()
    {
        var layer = _container?.Node->ParentNode;
        if (layer == null)
            return false;

        var layerScale = layer->ScaleX > 0 ? layer->ScaleX : 1f;
        var position = (_addonOrigin + _localPosition * _addonScale - new Vector2(layer->ScreenX, layer->ScreenY)) / layerScale;
        var scale = new Vector2(_addonScale / layerScale);
        if (_container.Position != position)
            _container.Position = position;
        if (_container.Scale != scale)
            _container.Scale = scale;
        return true;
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

    private TextNode Text()
    {
        var node = new TextNode
        {
            Size = new Vector2(Width - LeftInset, TextHeight),
            FontSize = 14,
            TextColor = _style.TextColor,
            IsVisible = false,
        };
        if (_style.OutlineColor is { } outline)
        {
            node.TextOutlineColor = outline;
            node.AddTextFlags(TextFlags.Edge);
        }
        return node;
    }

    // The Talk box's own parchment (Talk.uld part list 2, part 0) as a nine-grid so the curled ends keep their shape
    // at any height. The skip prompt is a plain game window, so its overlay uses the game's window frame instead.
    private static SimpleNineGridNode TalkParchment() => new()
    {
        TexturePath = "ui/uld/Talk_Basic.tex",
        TextureCoordinates = Vector2.Zero,
        TextureSize = new Vector2(544f, 144f),
        TopOffset = 36,
        BottomOffset = 44,
        LeftOffset = 64,
        RightOffset = 64,
    };

    private void DisposeNodes()
    {
        if (_container != null)
            _overlays.RemoveNode(_container);
        _container = null;
        _background = null;
        Array.Clear(_icons);
        Array.Clear(_names);
        Array.Clear(_othersLines);
        _more = null;
        _readyCount = null;
        _skipHint = null;
        _startHold = null;
        _continueButton = null;
        _addon = 0;
        _shown = null;
        _containerVisible = null;
    }

    // Stays visible with the nameplates hidden: cutscenes hide them, and the skip prompt only exists there.
    private sealed class PanelNode : OverlayNode
    {
        public override OverlayLayer OverlayLayer => Layer;

        public override bool HideWithNativeUi => false;

        protected override void OnUpdate()
        {
        }
    }
}
